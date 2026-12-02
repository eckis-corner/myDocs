using System.Text;
using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Templates;
using MyDocs.Shared.Admin;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;

namespace MyDocs.Server.Infrastructure.Inbox;

/// <summary>
/// Regeln für den Posteingang (254), vom Administrator gepflegt. Sie greifen, solange ein Dokument im Posteingang liegt:
/// beim Eingang und noch einmal, wenn der Text erkannt ist. In der Reihenfolge der Liste setzt die erste passende Regel,
/// die etwas vorgibt, Titel, Dokumentart und Posteingang; Einträge schlagen alle passenden Regeln vor (beim Anzeigen,
/// wie die Vorschläge aus 175), die Steuerkategorie die erste passende als Steuervorschlag (255, mit dem Suchtext).
/// Zugeordnet wird weiter von Hand.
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
    /// Wendet die Regeln auf ein Dokument im Posteingang an und vermerkt es im Protokoll. Den Suchtext hält der Aufrufer
    /// aktuell; gespeichert wird mit seinem nächsten <c>SaveChanges</c>. Liefert, ob sich etwas geändert hat.
    /// </summary>
    public static async Task<bool> ApplyAsync(MyDocsDbContext db, AuditLog audit, Document document, DateTimeOffset now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.InInbox || document.IsDeleted)
        {
            return false;
        }

        var rules = (await LoadAsync(db, ct)).Rules.Where(r => r.Enabled).ToList();
        if (rules.Count == 0)
        {
            return false;
        }

        var names = await FileNamesAsync(db, document.Id, ct);
        var matching = rules.Where(r => Matches(r, document, names)).ToList();
        var applied = new List<string>();
        // Platzhalter wie {JJJJ} (256) mit dem heutigen Datum am Ort des Servers.
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, TimeZoneInfo.Local).DateTime);
        if (matching.FirstOrDefault(r => r.Title is not null) is { } titled && InboxRuleTitles.Fill(titled.Title!, today) is var title && document.Title != title)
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
        if (document.InboxPersonId is null && matching.FirstOrDefault(r => r.PersonId is not null) is { } routed
            && await IsInboxPersonAsync(db, routed.PersonId!.Value, ct))
        {
            document.InboxPersonId = routed.PersonId;
            applied.Add(routed.Name);
        }

        if (applied.Count == 0)
        {
            return false;
        }

        document.UpdatedAt = now > document.UpdatedAt ? now : document.UpdatedAt;
        audit.Add(AuditActions.InboxRuleApplied, owner: document.InboxPersonId, documentId: document.Id, title: document.Title,
            details: string.Join(", ", applied.Distinct(StringComparer.Ordinal)));
        return true;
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
        var names = await db.DocumentVersions.Where(v => v.DocumentId == documentId).Select(v => v.FileName).ToListAsync(ct);
        names.AddRange(db.ChangeTracker.Entries<DocumentVersion>().Where(e => e.State == EntityState.Added && e.Entity.DocumentId == documentId).Select(e => e.Entity.FileName));
        return names;
    }
}
