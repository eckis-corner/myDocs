using System.Text;
using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Templates;
using MyDocs.Shared.Admin;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;

namespace MyDocs.Server.Infrastructure.Inbox;

/// <summary>Anlass, aus dem die Regeln greifen (258).</summary>
public enum InboxRuleRun
{
    /// <summary>Beim Eingang, der Text fehlt noch: nur Angaben setzen, nicht zuordnen.</summary>
    Fields,

    /// <summary>Der Text ist erkannt: Angaben setzen und, wenn eine Regel das tut, zuordnen.</summary>
    Automatic,

    /// <summary>Erneute Analyse, von jemandem verlangt: auch für abgelegte und zurückgeholte Dokumente.</summary>
    Manual,
}

public enum InboxRuleOutcome
{
    Unchanged,
    Changed,

    /// <summary>Automatisch an mindestens einen weiteren Eintrag gehängt.</summary>
    Assigned,
}

/// <summary>
/// Regeln für den Posteingang (254), vom Administrator gepflegt. Sie greifen, solange ein Dokument im Posteingang liegt:
/// beim Eingang und noch einmal, wenn der Text erkannt ist. In der Reihenfolge der Liste setzt die erste passende Regel,
/// die etwas vorgibt, Titel, Dokumentart und Posteingang; Einträge schlagen alle passenden Regeln vor (beim Anzeigen,
/// wie die Vorschläge aus 175), die Steuerkategorie die erste passende als Steuervorschlag (255, mit dem Suchtext).
/// Zugeordnet wird von Hand, außer eine Regel ordnet automatisch zu (258).
/// </summary>
public static class InboxRules
{
    internal const string SettingsKey = "inbox:rules";

    /// <summary>Kanäle, nach denen eine Regel unterscheiden kann.</summary>
    public static IReadOnlyList<string> Sources { get; } =
        [DocumentSources.Upload, DocumentSources.Desktop, DocumentSources.Camera, DocumentSources.Scan, DocumentSources.Mail];

    /// <summary>Die gespeicherten Regeln; ein einzelner Eintrag aus dem älteren Format steht danach in <c>ObjectIds</c>.</summary>
    public static async Task<InboxRuleSettingsDto> LoadAsync(MyDocsDbContext db, CancellationToken ct) =>
        await DocumentSettingsStore.ReadAsync<InboxRuleSettingsDto>(db, SettingsKey, ct) is { } settings
            ? settings with { Rules = [.. settings.Rules.Select(r => r.WithObjectIds())] }
            : new InboxRuleSettingsDto();

    public static Task SaveAsync(MyDocsDbContext db, InboxRuleSettingsDto value, DateTimeOffset now, CancellationToken ct) =>
        DocumentSettingsStore.WriteAsync(db, SettingsKey, value, now, ct);

    /// <summary>
    /// Wendet die Regeln auf ein Dokument an und vermerkt es im Protokoll. Abgelegte Dokumente ändert nur die erneute
    /// Analyse (<see cref="InboxRuleRun.Manual"/>). Den Suchtext hält der Aufrufer aktuell; gespeichert wird mit seinem
    /// nächsten <c>SaveChanges</c>.
    /// </summary>
    public static async Task<InboxRuleOutcome> ApplyAsync(MyDocsDbContext db, AuditLog audit, Document document, DateTimeOffset now, CancellationToken ct,
        InboxRuleRun run = InboxRuleRun.Fields)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.IsDeleted || (!document.InInbox && run != InboxRuleRun.Manual))
        {
            return InboxRuleOutcome.Unchanged;
        }

        var rules = (await LoadAsync(db, ct)).Rules.Where(r => r.Enabled).ToList();
        var names = rules.Count == 0 ? [] : await FileNamesAsync(db, document.Id, ct);
        var matching = rules.Where(r => Matches(r, document, names)).ToList();
        if (matching.Count == 0)
        {
            return InboxRuleOutcome.Unchanged;
        }

        var applied = new List<string>();
        // Platzhalter wie {JJJJ} (256) mit dem Eingangsdatum am Ort des Servers (258).
        var received = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(document.CreatedAt, TimeZoneInfo.Local).DateTime);
        if (matching.FirstOrDefault(r => r.Title is not null) is { } titled && InboxRuleTitles.Fill(titled.Title!, received) is var title && document.Title != title)
        {
            document.Title = title;
            applied.Add(titled.Name);
        }

        // Nur aktive Dokumentarten (253); eine deaktivierte oder gelöschte Art an einer Regel bleibt wirkungslos.
        var kinds = await DocumentSettingsStore.KindsAsync(db, ct);
        if (matching.FirstOrDefault(r => r.Kind is not null && kinds.CanAssign(r.Kind)) is { } kinded && document.Kind != kinded.Kind)
        {
            document.Kind = kinded.Kind;
            applied.Add(kinded.Name);
        }

        // Nur aus dem Haushalt in einen privaten Posteingang: Ein privates Dokument darf keine Regel anderen zeigen.
        if (document is { InInbox: true, InboxPersonId: null } && matching.FirstOrDefault(r => r.PersonId is not null) is { } routed
            && await IsInboxPersonAsync(db, routed.PersonId!.Value, ct))
        {
            document.InboxPersonId = routed.PersonId;
            applied.Add(routed.Name);
        }

        var owner = document.InInbox ? document.InboxPersonId : await Api.DocumentEndpoints.OwnerAsync(db, document.Id, ct);
        var outcome = document.InInbox
            ? await AssignAsync(db, audit, document, matching, names, applied, run, now, ct)
            : await AnalyzeFiledAsync(db, audit, document, matching, names, applied, now, ct);
        if (applied.Count > 0)
        {
            document.UpdatedAt = now > document.UpdatedAt ? now : document.UpdatedAt;
            audit.Add(AuditActions.InboxRuleApplied, owner: owner, documentId: document.Id, title: document.Title, details: JoinNames(applied));
        }

        return outcome == InboxRuleOutcome.Unchanged && applied.Count > 0 ? InboxRuleOutcome.Changed : outcome;
    }

    /// <summary>
    /// Automatisch zuordnen (258): nur durch Regeln, die das ausdrücklich tun, an alle ihre Einträge zusammen. Darf das
    /// Dokument nicht an jeden davon, wartet es im Posteingang. In myDocs geschriebene Dokumente ordnet nur die erneute Analyse zu.
    /// </summary>
    private static async Task<InboxRuleOutcome> AssignAsync(MyDocsDbContext db, AuditLog audit, Document document, List<InboxRuleDto> matching, List<string> names,
        List<string> applied, InboxRuleRun run, DateTimeOffset now, CancellationToken ct)
    {
        if (run == InboxRuleRun.Fields || (run == InboxRuleRun.Automatic && (document.AutoAssignBlocked || !Sources.Contains(document.Source))))
        {
            return InboxRuleOutcome.Unchanged;
        }

        var objects = await AutoObjectsAsync(db, matching, ct);
        var viewers = document.InboxPersonId is { } person ? await ViewersAsync(db, person, null, ct) : null;
        foreach (var item in objects)
        {
            if (!MaySee(viewers, await ViewersAsync(db, item.OwnerPersonId, item.Id, ct)))
            {
                return InboxRuleOutcome.Unchanged;
            }
        }

        if (objects.Count == 0)
        {
            return InboxRuleOutcome.Unchanged;
        }

        FillDateAndTax(document, matching, names, now);
        var rules = matching.Where(IsAuto).Select(r => r.Name).ToList();
        document.AutoAssignedAt = now;
        document.AutoAssignedRule = JoinNames(rules);
        document.AutoAssignedFrom = document.InboxPersonId;
        document.InInbox = false;
        document.InboxPersonId = null;
        Link(db, audit, document, objects);
        applied.AddRange(rules);
        return InboxRuleOutcome.Assigned;
    }

    /// <summary>Erneute Analyse eines abgelegten Dokuments (258): Einträge kommen nur hinzu, und nie solche, die mehr Personen sehen.</summary>
    private static async Task<InboxRuleOutcome> AnalyzeFiledAsync(MyDocsDbContext db, AuditLog audit, Document document, List<InboxRuleDto> matching, List<string> names,
        List<string> applied, DateTimeOffset now, CancellationToken ct)
    {
        if (FillDateAndTax(document, matching, names, now) is { } changedBy)
        {
            applied.Add(changedBy);
        }

        var linked = await db.Objects.Where(o => db.DocumentObjects.Any(l => l.DocumentId == document.Id && l.ObjectId == o.Id)).ToListAsync(ct);
        HashSet<Guid>? viewers = [];
        foreach (var item in linked)
        {
            if (await ViewersAsync(db, item.OwnerPersonId, item.Id, ct) is not { } some)
            {
                viewers = null;
                break;
            }

            viewers.UnionWith(some);
        }

        var added = new List<DocObject>();
        foreach (var item in (await AutoObjectsAsync(db, matching, ct)).Where(o => linked.TrueForAll(l => l.Id != o.Id)))
        {
            if (MaySee(viewers, await ViewersAsync(db, item.OwnerPersonId, item.Id, ct)))
            {
                added.Add(item);
            }
        }

        if (added.Count == 0)
        {
            return InboxRuleOutcome.Unchanged;
        }

        Link(db, audit, document, added);
        applied.AddRange(matching.Where(r => IsAuto(r) && added.Exists(o => r.ObjectIds.Contains(o.Id))).Select(r => r.Name));
        return InboxRuleOutcome.Assigned;
    }

    private static bool IsAuto(InboxRuleDto rule) => rule is { AutoAssign: true, ObjectIds.Count: > 0 };

    /// <summary>Einträge der automatischen Regeln, die noch laufen; wie bei den Vorschlägen (175).</summary>
    private static async Task<List<DocObject>> AutoObjectsAsync(MyDocsDbContext db, List<InboxRuleDto> matching, CancellationToken ct)
    {
        var ids = matching.Where(IsAuto).SelectMany(r => r.ObjectIds).Distinct().ToList();
        return ids.Count == 0 ? [] : [.. (await db.Objects.Where(o => ids.Contains(o.Id) && !o.IsDeleted).ToListAsync(ct)).Where(Tasks.ReviewPlan.IsActive)];
    }

    private static void Link(MyDocsDbContext db, AuditLog audit, Document document, List<DocObject> objects)
    {
        db.DocumentObjects.AddRange(objects.Select(o => new DocumentObject { DocumentId = document.Id, ObjectId = o.Id }));
        foreach (var item in objects)
        {
            audit.Add(AuditActions.DocumentAssigned, owner: item.OwnerPersonId, objectId: item.Id, documentId: document.Id, title: document.Title, details: item.Title);
        }
    }

    /// <summary>
    /// Dokumentdatum, wenn es fehlt und im Text genau eines steht; Steuerjahr und -kategorie nur aus einer Regel (258).
    /// Ein vorhandenes Datum oder Steuerjahr bleibt, ebenso ein abgelehnter Vorschlag. Liefert eine Regel, wenn sich etwas ändert.
    /// </summary>
    private static string? FillDateAndTax(Document document, List<InboxRuleDto> matching, List<string> names, DateTimeOffset now)
    {
        string? changedBy = null;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        if (document.DocumentDate is null && DateSuggestions.For(document.ContentText, today) is [var date])
        {
            document.DocumentDate = date;
            changedBy = matching[0].Name;
        }

        if (matching.FirstOrDefault(r => r.TaxCategory is { } c && TaxCategories.All.Contains(c)) is not { TaxCategory: { } category } rule
            || document is { TaxYear: null, TaxSuggestionDismissed: true } || (document.TaxYear is not null && document.TaxCategory == category))
        {
            return changedBy;
        }

        document.TaxYear ??= Documents.TaxSuggestions.ForRule(rule.Name, category, document.Title, names, document.ContentText,
            document.DocumentDate ?? DateOnly.FromDateTime(document.CreatedAt.UtcDateTime), today)?.Year;
        if (document.TaxYear is null)
        {
            return changedBy;
        }

        document.TaxCategory = category;
        return rule.Name;
    }

    /// <summary>Konten, die einen Eintrag (oder den Posteingang einer Person) sehen; null heißt: alle im Haushalt.</summary>
    private static async Task<HashSet<Guid>?> ViewersAsync(MyDocsDbContext db, Guid? ownerPersonId, Guid? objectId, CancellationToken ct)
    {
        if (ownerPersonId is null)
        {
            return null;
        }

        var viewers = await db.ObjectShares.Where(s => s.ObjectId == objectId).Select(s => s.UserId).ToListAsync(ct);
        if (await db.Persons.Where(p => p.Id == ownerPersonId).Select(p => p.UserId).FirstOrDefaultAsync(ct) is { } user)
        {
            viewers.Add(user);
        }

        return [.. viewers];
    }

    /// <summary>Privatgrenze (258): Am Eintrag darf das Dokument niemand sehen, der es bisher nicht sieht, und jemand muss es sehen.</summary>
    private static bool MaySee(HashSet<Guid>? document, HashSet<Guid>? item) =>
        document is null ? item is null or { Count: > 0 } : item is { Count: > 0 } && item.IsSubsetOf(document);

    private static string JoinNames(IEnumerable<string> names)
    {
        var text = string.Join(", ", names.Distinct(StringComparer.Ordinal));
        return text.Length > 300 ? text[..299] + "…" : text;
    }

    /// <summary>Einträge, die passende Regeln vorschlagen, in der Reihenfolge der Regeln und ohne doppelte.</summary>
    public static IReadOnlyList<(Guid ObjectId, string Rule)> SuggestedObjects(IReadOnlyList<InboxRuleDto> rules, Document document, IEnumerable<string> fileNames)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var names = fileNames.ToList();
        return [.. rules.Where(r => r is { Enabled: true, ObjectIds.Count: > 0 } && Matches(r, document, names))
            .SelectMany(r => r.ObjectIds.Select(id => (id, r.Name))).DistinctBy(s => s.id)];
    }

    /// <summary>
    /// Die erste passende aktive Regel mit Steuerkategorie (255), solange das Dokument im Posteingang liegt; sie ersetzt
    /// beim Steuervorschlag (207) die Stichwörter. Berechnet mit dem Suchtext, damit der Vorschlag stets dazu passt.
    /// </summary>
    public static InboxRuleDto? TaxRule(IReadOnlyList<InboxRuleDto> rules, Document document, IEnumerable<string> fileNames)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(document);
        if (!document.InInbox || document.IsDeleted)
        {
            return null;
        }

        var names = fileNames.ToList();
        return rules.FirstOrDefault(r => r is { Enabled: true, TaxCategory: { } category } && TaxCategories.All.Contains(category) && Matches(r, document, names));
    }

    /// <summary>Kanal stimmt (oder ist egal) und die Stichwörter stehen in Titel, Herkunft, Dateinamen oder Text.</summary>
    public static bool Matches(InboxRuleDto rule, Document document, IEnumerable<string> fileNames)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(document);
        if (rule.Source is { } source && !string.Equals(source, document.Source, StringComparison.Ordinal))
        {
            return false;
        }

        var keywords = rule.Keywords.Select(Normalize).Where(k => k.Length > 0).ToList();
        if (keywords.Count == 0)
        {
            return rule.Source is not null;
        }

        var haystack = Normalize(string.Join('\n', new[] { document.Title, document.SourceDetail ?? string.Empty }.Concat(fileNames).Append(document.ContentText ?? string.Empty)));
        return rule.AllKeywords
            ? keywords.TrueForAll(k => haystack.Contains(k, StringComparison.Ordinal))
            : keywords.Exists(k => haystack.Contains(k, StringComparison.Ordinal));
    }

    /// <summary>Kleinschreibung, Bindestriche und weiche Trennzeichen als Leerzeichen, Leerraum zusammengefasst.</summary>
    internal static string Normalize(string text)
    {
        var result = new StringBuilder(text.Length);
        var space = false;
        foreach (var c in text)
        {
            if (char.IsWhiteSpace(c) || c is '-' or '­' or '–')
            {
                space = result.Length > 0;
                continue;
            }

            if (space)
            {
                result.Append(' ');
                space = false;
            }

            result.Append(char.ToLowerInvariant(c));
        }

        return result.ToString();
    }

    /// <summary>Hat die Person einen Posteingang? Mitglied mit aktivem Konto (Gäste haben keinen, 142).</summary>
    public static async Task<bool> IsInboxPersonAsync(MyDocsDbContext db, Guid personId, CancellationToken ct)
    {
        var user = await db.Persons.Where(p => p.Id == personId && !p.IsDeleted).Select(p => p.UserId).FirstOrDefaultAsync(ct);
        if (user is null)
        {
            return false;
        }

        var member = await db.Roles.Where(r => r.Name == MyDocs.Shared.Household.HouseholdRoles.Member).Select(r => r.Id).FirstOrDefaultAsync(ct);
        return await db.UserRoles.AnyAsync(r => r.UserId == user && r.RoleId == member, ct);
    }

    private static async Task<List<string>> FileNamesAsync(MyDocsDbContext db, Guid documentId, CancellationToken ct)
    {
        var names = await db.DocumentVersions.Where(v => v.DocumentId == documentId && v.OriginalName != null).Select(v => v.OriginalName!).ToListAsync(ct);
        names.AddRange(db.ChangeTracker.Entries<DocumentVersion>().Where(e => e.State == EntityState.Added && e.Entity.DocumentId == documentId).Select(e => e.Entity.OriginalName).OfType<string>());
        return names;
    }
}
