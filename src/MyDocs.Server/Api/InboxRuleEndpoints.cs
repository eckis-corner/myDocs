using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Inbox;
using MyDocs.Server.Infrastructure.Templates;
using MyDocs.Shared.Admin;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;

namespace MyDocs.Server.Api;

/// <summary>Verwaltung → Regeln (254): die Regeln für den Posteingang lesen und als Ganzes speichern (nur Administrator).</summary>
internal static class InboxRuleEndpoints
{
    public static IEndpointRouteBuilder MapInboxRuleEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/inbox-rules").RequireAuthorization(Roles.Admin);
        group.MapGet("", GetAsync);
        group.MapPut("", SaveAsync);
        group.MapPost("/apply", ApplyAsync);
        return app;
    }

    private static async Task<IResult> GetAsync(MyDocsDbContext db, CancellationToken ct) =>
        TypedResults.Ok(await WithTitlesAsync(db, await InboxRules.LoadAsync(db, ct), ct));

    private static async Task<IResult> SaveAsync(InboxRuleSettingsDto request, MyDocsDbContext db, AuditLog audit, TimeProvider time, CancellationToken ct)
    {
        var incoming = request?.Rules ?? [];
        if (incoming.Count > InboxRuleLimits.MaxRules)
        {
            return ApiProblems.Of(InboxRuleErrors.TooMany);
        }

        // Eine inzwischen deaktivierte Dokumentart darf an einer bestehenden Regel bleiben, neu wählbar sind nur aktive (253).
        var kinds = await DocumentSettingsStore.KindsAsync(db, ct);
        var previous = (await InboxRules.LoadAsync(db, ct)).Rules.ToDictionary(r => r.Id, r => r.Kind);
        var rules = new List<InboxRuleDto>();
        for (var index = 0; index < incoming.Count; index++)
        {
            var rule = Normalize(incoming[index]);
            if (await ValidateAsync(rule, kinds, previous.GetValueOrDefault(rule.Id), db, ct) is { } error)
            {
                return Problem(error, index + 1);
            }

            rules.Add(rule);
        }

        var saved = new InboxRuleSettingsDto { Rules = rules };
        audit.Add(AuditActions.SettingsChanged, details: "Regeln für den Posteingang");
        await InboxRules.SaveAsync(db, saved, time.GetUtcNow(), ct);
        return TypedResults.Ok(await WithTitlesAsync(db, saved, ct));
    }

    /// <summary>
    /// „Jetzt auf den Posteingang anwenden“ (258): für die Posteingänge, die der Administrator selbst sieht. Abgelegte
    /// Dokumente bleiben, zurückgeholte werden nicht wieder zugeordnet, und was auf den Text wartet, kommt danach von selbst dran.
    /// </summary>
    private static async Task<IResult> ApplyAsync(System.Security.Claims.ClaimsPrincipal principal, Infrastructure.Objects.ObjectAccess access, MyDocsDbContext db,
        Infrastructure.Processing.ProcessingScheduler processing, AuditLog audit, TimeProvider time, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var outcomes = new List<InboxRuleOutcome>();
        foreach (var document in await db.Documents.Where(InboxAccess.VisibleTo(caller)).Where(d => !d.IsDeleted).OrderBy(d => d.CreatedAt).ToListAsync(ct))
        {
            var hash = await db.DocumentVersions.Where(v => v.DocumentId == document.Id).OrderByDescending(v => v.Number).Select(v => v.BlobHash).FirstAsync(ct);
            outcomes.Add(await InboxRules.ApplyAsync(db, audit, document, time.GetUtcNow(), ct,
                await processing.IsRecognizedAsync(hash, ct) ? InboxRuleRun.Automatic : InboxRuleRun.Fields));
            await Infrastructure.Search.SearchIndex.UpdateAsync(db, document, ct);
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(new InboxRulesAppliedDto(outcomes.Count(o => o == InboxRuleOutcome.Assigned), outcomes.Count(o => o == InboxRuleOutcome.Changed)));
    }

    /// <summary>Getrimmt, ohne leere oder doppelte Stichwörter, ohne Anzeigewerte; neue Regeln bekommen eine Kennung.</summary>
    private static InboxRuleDto Normalize(InboxRuleDto rule) => rule.WithObjectIds() with
    {
        Id = rule.Id == Guid.Empty ? Guid.CreateVersion7() : rule.Id,
        Name = rule.Name?.Trim() ?? string.Empty,
        Source = string.IsNullOrWhiteSpace(rule.Source) ? null : rule.Source.Trim(),
        Keywords = [.. (rule.Keywords ?? []).Select(k => k?.Trim() ?? string.Empty).Where(k => k.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)],
        Title = string.IsNullOrWhiteSpace(rule.Title) ? null : rule.Title.Trim(),
        Kind = string.IsNullOrWhiteSpace(rule.Kind) ? null : rule.Kind,
        TaxCategory = string.IsNullOrWhiteSpace(rule.TaxCategory) ? null : rule.TaxCategory.Trim(),
        AutoAssign = rule.AutoAssign && rule.WithObjectIds().ObjectIds.Count > 0,
        ObjectTitles = [],
    };

    private static async Task<string?> ValidateAsync(InboxRuleDto rule, DocumentKindCatalog kinds, string? previousKind, MyDocsDbContext db, CancellationToken ct)
    {
        if (rule.Name.Length == 0 || rule.Name.Length > InboxRuleLimits.MaxNameLength)
        {
            return InboxRuleErrors.NameRequired;
        }

        if (rule.Source is not null && !InboxRules.Sources.Contains(rule.Source))
        {
            return InboxRuleErrors.InvalidSource;
        }

        if (rule.Keywords.Count > InboxRuleLimits.MaxKeywords
            || rule.Keywords.Exists(k => k.Length > InboxRuleLimits.MaxKeywordLength || InboxRules.Normalize(k).Length < InboxRuleLimits.MinKeywordLength))
        {
            return InboxRuleErrors.InvalidKeyword;
        }

        if (rule.Source is null && rule.Keywords.Count == 0)
        {
            return InboxRuleErrors.NeedsCondition;
        }

        if (rule is { Title: null, Kind: null, TaxCategory: null, ObjectIds.Count: 0, PersonId: null })
        {
            return InboxRuleErrors.NeedsAction;
        }

        if (rule.Title is { Length: > InboxRuleLimits.MaxTitleLength })
        {
            return InboxRuleErrors.InvalidTitle;
        }

        if (!kinds.CanAssign(rule.Kind, previousKind))
        {
            return InboxRuleErrors.InvalidKind;
        }

        if (!TaxCategories.IsValid(rule.TaxCategory))
        {
            return InboxRuleErrors.InvalidTaxCategory;
        }

        if (rule.ObjectIds.Count > InboxRuleLimits.MaxObjects
            || (rule.ObjectIds.Count > 0 && await db.Objects.CountAsync(o => rule.ObjectIds.Contains(o.Id) && !o.IsDeleted, ct) != rule.ObjectIds.Count))
        {
            return InboxRuleErrors.InvalidObject;
        }

        if (rule.PersonId is { } personId && !await InboxRules.IsInboxPersonAsync(db, personId, ct))
        {
            return InboxRuleErrors.InvalidPerson;
        }

        return null;
    }

    /// <summary>Ergänzt die Titel der vorgeschlagenen Einträge für die Anzeige; gelöschte bleiben ohne Titel.</summary>
    private static async Task<InboxRuleSettingsDto> WithTitlesAsync(MyDocsDbContext db, InboxRuleSettingsDto settings, CancellationToken ct)
    {
        var ids = settings.Rules.SelectMany(r => r.ObjectIds).Distinct().ToList();
        var titles = ids.Count == 0 ? [] : await db.Objects.Where(o => ids.Contains(o.Id) && !o.IsDeleted).ToDictionaryAsync(o => o.Id, o => o.Title, ct);
        return settings with
        {
            Rules = [.. settings.Rules.Select(r => r with { ObjectTitles = r.ObjectIds.Where(titles.ContainsKey).ToDictionary(id => id, id => titles[id]) })],
        };
    }

    private static Microsoft.AspNetCore.Http.HttpResults.ProblemHttpResult Problem(string code, int detail) =>
        TypedResults.Problem(title: code, detail: detail.ToString(System.Globalization.CultureInfo.InvariantCulture), statusCode: StatusCodes.Status400BadRequest);
}
