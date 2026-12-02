using System.Globalization;
using System.Resources;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Documents;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Server.Infrastructure.Search;
using MyDocs.Server.Infrastructure.Templates;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;

namespace MyDocs.Server.Api;

/// <summary>
/// Dokumentarten (253): alle Angemeldeten lesen die Liste; Admins ändern Name, Frist und ob aktiv, legen eigene Arten an,
/// löschen unbenutzte eigene und setzen eingebaute zurück. Gilt für die ganze Installation.
/// </summary>
internal static class DocumentKindEndpoints
{
    private static readonly ResourceManager Texts = new(typeof(MyDocs.UI.Resources.SharedResource));
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de");
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

    public static IEndpointRouteBuilder MapDocumentKindEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/document-kinds", ListAsync).RequireAuthorization();

        var admin = app.MapGroup("/api/admin/document-kinds").RequireAuthorization(Roles.Admin);
        admin.MapGet("", AdminListAsync);
        admin.MapPost("", CreateAsync);
        admin.MapPut("/{key}", UpdateAsync);
        admin.MapPost("/{key}/impact", ImpactAsync);
        admin.MapPost("/{key}/reset", ResetAsync);
        admin.MapDelete("/{key}", DeleteAsync);
        return app;
    }

    private static async Task<IResult> ListAsync(MyDocsDbContext db, CancellationToken ct)
    {
        var kinds = await DocumentSettingsStore.KindsAsync(db, ct);
        var used = (await DocumentCountsAsync(db, ct)).Keys.ToHashSet(StringComparer.Ordinal);
        return TypedResults.Ok(kinds.All.Select(k => k with { Documents = used.Contains(k.Key) ? 1 : 0 }).ToList());
    }

    private static async Task<IResult> AdminListAsync(MyDocsDbContext db, CancellationToken ct) =>
        TypedResults.Ok(await AdminDtosAsync(db, await DocumentSettingsStore.KindsAsync(db, ct), ct));

    private static async Task<IResult> CreateAsync(DocumentKindRequest request, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, AuditLog audit,
        TimeProvider time, CancellationToken ct)
    {
        var settings = await DocumentSettingsStore.KindSettingsAsync(db, ct);
        var catalog = new DocumentKindCatalog(settings);
        if (Check(request, null, catalog, nameRequired: true) is { } problem)
        {
            return problem;
        }

        var setting = new DocumentKindSetting(DocumentKinds.NewCustomKey(), request.Name!.Trim(), request.Active, request.Basis, Years(request));
        settings.Kinds.Add(setting);
        await DocumentSettingsStore.SaveKindsAsync(db, settings, time.GetUtcNow(), ct);
        await audit.WriteAsync(AuditActions.DocumentKindChanged, (await access.CallerAsync(principal, ct)).UserId, title: setting.Name,
            details: $"angelegt, {Describe(setting.Basis, setting.Years)}{(setting.Active ? string.Empty : ", deaktiviert")}", ct: ct);
        return TypedResults.Ok(await AdminDtoAsync(db, setting.Key, ct));
    }

    private static async Task<IResult> UpdateAsync(string key, DocumentKindRequest request, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db,
        AuditLog audit, TimeProvider time, CancellationToken ct)
    {
        var settings = await DocumentSettingsStore.KindSettingsAsync(db, ct);
        var catalog = new DocumentKindCatalog(settings);
        if (catalog.Find(key) is not { } before)
        {
            return ApiProblems.Of(DocumentKindErrors.NotFound, StatusCodes.Status404NotFound);
        }

        if (Check(request, key, catalog, nameRequired: !before.BuiltIn) is { } problem)
        {
            return problem;
        }

        var name = string.IsNullOrWhiteSpace(request.Name) ? null : request.Name.Trim();
        // Bei eingebauten: Gleicht der Name der Übersetzung, bleibt es bei der Übersetzung (dann gilt sie auf Englisch weiter).
        if (before.BuiltIn && name is not null && string.Equals(name, Texts.GetString($"DocumentKind_{key}", German), StringComparison.Ordinal))
        {
            name = null;
        }

        settings.Kinds.RemoveAll(k => k.Key == key);
        var setting = new DocumentKindSetting(key, name, request.Active, request.Basis, Years(request));
        if (!before.BuiltIn || !IsStandard(setting))
        {
            settings.Kinds.Add(setting);
        }

        await SaveAsync(db, settings, before, principal, access, audit, time, ct);
        return TypedResults.Ok(await AdminDtoAsync(db, key, ct));
    }

    /// <summary>Wie viele Dokumente eine neue Frist sofort fällig macht (Hinweis vor dem Speichern, 253).</summary>
    private static async Task<IResult> ImpactAsync(string key, DocumentKindRequest request, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var catalog = await DocumentSettingsStore.KindsAsync(db, ct);
        if (catalog.Find(key) is null)
        {
            return ApiProblems.Of(DocumentKindErrors.NotFound, StatusCodes.Status404NotFound);
        }

        if (!DocumentKindCatalog.IsValidRetention(request.Basis, request.Years))
        {
            return ApiProblems.Of(DocumentKindErrors.InvalidRetention);
        }

        var rule = request.Basis is { } basis ? new RetentionRule(key, Years(request), basis) : null;
        return TypedResults.Ok(new DocumentKindImpactDto(await DueNowAsync(db, key, catalog, rule, access.Today, ct)));
    }

    /// <summary>Eingebaute Art auf Grundbestand: Name, Frist, aktiv.</summary>
    private static async Task<IResult> ResetAsync(string key, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, AuditLog audit,
        TimeProvider time, CancellationToken ct)
    {
        var settings = await DocumentSettingsStore.KindSettingsAsync(db, ct);
        if (new DocumentKindCatalog(settings).Find(key) is not { } before)
        {
            return ApiProblems.Of(DocumentKindErrors.NotFound, StatusCodes.Status404NotFound);
        }

        if (!before.BuiltIn)
        {
            return ApiProblems.Of(DocumentKindErrors.NotFound, StatusCodes.Status404NotFound);
        }

        settings.Kinds.RemoveAll(k => k.Key == key);
        await SaveAsync(db, settings, before, principal, access, audit, time, ct);
        return TypedResults.Ok(await AdminDtoAsync(db, key, ct));
    }

    /// <summary>Nur eigene Arten, die kein Dokument (auch keins im Papierkorb) und keine Vorlage verwendet.</summary>
    private static async Task<IResult> DeleteAsync(string key, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, AuditLog audit,
        TimeProvider time, CancellationToken ct)
    {
        var settings = await DocumentSettingsStore.KindSettingsAsync(db, ct);
        if (new DocumentKindCatalog(settings).Find(key) is not { } kind)
        {
            return ApiProblems.Of(DocumentKindErrors.NotFound, StatusCodes.Status404NotFound);
        }

        if (kind.BuiltIn)
        {
            return ApiProblems.Of(DocumentKindErrors.BuiltIn);
        }

        if (await db.Documents.AnyAsync(d => d.Kind == key, ct) || await db.Templates.AnyAsync(t => !t.IsDeleted && t.DocumentKind == key, ct))
        {
            return ApiProblems.Of(DocumentKindErrors.InUse);
        }

        settings.Kinds.RemoveAll(k => k.Key == key);
        await DocumentSettingsStore.SaveKindsAsync(db, settings, time.GetUtcNow(), ct);
        await audit.WriteAsync(AuditActions.DocumentKindChanged, (await access.CallerAsync(principal, ct)).UserId, title: kind.Name, details: "gelöscht", ct: ct);
        return TypedResults.NoContent();
    }

    // ----- Hilfen -----

    private static async Task SaveAsync(MyDocsDbContext db, DocumentKindSettingsDto settings, DocumentKindDto before, ClaimsPrincipal principal, ObjectAccess access,
        AuditLog audit, TimeProvider time, CancellationToken ct)
    {
        await DocumentSettingsStore.SaveKindsAsync(db, settings, time.GetUtcNow(), ct);
        var catalog = new DocumentKindCatalog(settings);
        var after = catalog.Find(before.Key)!;
        if (after.Name != before.Name)
        {
            // Der Name steht im Suchtext (183): alle Dokumente dieser Art neu.
            await SearchIndex.UpdateKindAsync(db, before.Key, catalog, ct);
            await db.SaveChangesAsync(ct);
        }

        if (Changes(before, after) is { Length: > 0 } details)
        {
            await audit.WriteAsync(AuditActions.DocumentKindChanged, (await access.CallerAsync(principal, ct)).UserId, title: NameOf(before, German), details: details, ct: ct);
        }
    }

    private static IResult? Check(DocumentKindRequest request, string? key, DocumentKindCatalog catalog, bool nameRequired)
    {
        var name = request.Name?.Trim();
        if ((nameRequired && string.IsNullOrEmpty(name)) || name?.Length > DocumentKinds.MaxNameLength)
        {
            return ApiProblems.Of(DocumentKindErrors.NameRequired);
        }

        if (!string.IsNullOrEmpty(name) && catalog.All.Where(k => k.Key != key)
                .Any(k => string.Equals(NameOf(k, German), name, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(NameOf(k, English), name, StringComparison.OrdinalIgnoreCase)))
        {
            return ApiProblems.Of(DocumentKindErrors.NameTaken);
        }

        return DocumentKindCatalog.IsValidRetention(request.Basis, request.Years) ? null : ApiProblems.Of(DocumentKindErrors.InvalidRetention);
    }

    private static int Years(DocumentKindRequest request) => request.Basis is null or RetentionBasis.Forever ? 0 : request.Years;

    private static bool IsStandard(DocumentKindSetting setting)
    {
        var standard = DocumentKindCatalog.Standard(setting.Key);
        return setting.Name is null && setting.Active && setting.Basis == standard.Basis && setting.Years == standard.Years;
    }

    /// <summary>Was eine neue Regel sofort fällig macht, das vorher nicht fällig war; ohne Dokumente mit Frist von Hand.</summary>
    internal static async Task<int> DueNowAsync(MyDocsDbContext db, string key, DocumentKindCatalog catalog, RetentionRule? rule, DateOnly today, CancellationToken ct)
    {
        var documents = await db.Documents.Where(d => d.Kind == key && !d.IsDeleted && !d.InInbox && d.RetainUntil == null).ToListAsync(ct);
        var linked = await CleanupEndpoints.LinkedAsync(db, [.. documents.Select(d => d.Id)], ct);
        return documents.Count(document =>
        {
            var items = linked.GetValueOrDefault(document.Id) ?? [];
            var types = items.Where(o => !o.IsDeleted).Select(o => o.TypeKey).ToList();
            return Retention.IsDue(Retention.ByRule(document, items, RetentionRules.Adjust(rule, types)), today)
                && !Retention.IsDue(Retention.Until(document, items, catalog), today);
        });
    }

    private static async Task<Dictionary<string, int>> DocumentCountsAsync(MyDocsDbContext db, CancellationToken ct) =>
        await db.Documents.Where(d => d.Kind != null && !d.IsDeleted).GroupBy(d => d.Kind!).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, StringComparer.Ordinal, ct);

    private static async Task<List<DocumentKindDto>> AdminDtosAsync(MyDocsDbContext db, DocumentKindCatalog catalog, CancellationToken ct)
    {
        var documents = await DocumentCountsAsync(db, ct);
        var templates = await db.Templates.Where(t => !t.IsDeleted && t.DocumentKind != null).GroupBy(t => t.DocumentKind!)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, StringComparer.Ordinal, ct);
        return [.. catalog.All.Select(k => k with { Documents = documents.GetValueOrDefault(k.Key), Templates = templates.GetValueOrDefault(k.Key) })];
    }

    private static async Task<DocumentKindDto> AdminDtoAsync(MyDocsDbContext db, string key, CancellationToken ct) =>
        (await AdminDtosAsync(db, await DocumentSettingsStore.KindsAsync(db, ct), ct)).Single(k => k.Key == key);

    private static string NameOf(DocumentKindDto kind, CultureInfo culture) => kind.Name ?? Texts.GetString($"DocumentKind_{kind.Key}", culture) ?? kind.Key;

    /// <summary>Für das Protokoll, auf Deutsch wie die übrigen Details: „Name: A → B; Frist: … → …; deaktiviert“.</summary>
    private static string Changes(DocumentKindDto before, DocumentKindDto after)
    {
        var changes = new List<string>();
        if (NameOf(before, German) != NameOf(after, German))
        {
            changes.Add($"Name: {NameOf(before, German)} → {NameOf(after, German)}");
        }

        if (before.Basis != after.Basis || before.Years != after.Years)
        {
            changes.Add($"Frist: {Describe(before.Basis, before.Years)} → {Describe(after.Basis, after.Years)}");
        }

        if (before.Active != after.Active)
        {
            changes.Add(after.Active ? "aktiviert" : "deaktiviert");
        }

        return string.Join("; ", changes);
    }

    private static string Describe(RetentionBasis? basis, int years) => basis switch
    {
        null => Texts.GetString("DocumentKindNoRetention", German) ?? "-",
        RetentionBasis.ObjectEnd when years == 0 => Texts.GetString("RetentionBasis_ObjectEndOnly", German) ?? "-",
        { } b => string.Format(German, Texts.GetString($"RetentionBasis_{b}", German) ?? "{0}", years),
    };
}
