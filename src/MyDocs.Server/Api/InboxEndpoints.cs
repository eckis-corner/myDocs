using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Files;
using MyDocs.Server.Infrastructure.Inbox;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Server.Infrastructure.Processing;
using MyDocs.Server.Infrastructure.Search;
using MyDocs.Server.Infrastructure.Templates;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Tasks;

namespace MyDocs.Server.Api;

/// <summary>
/// Posteingang (20, 142–145): Was über Kamera, Scanner, Mail oder ohne Eintrag hereinkommt, wartet hier, bis es
/// zugeordnet ist. Zuordnen setzt Titel, Dokumentart und Datum, hängt das Dokument an einen oder mehrere Einträge und
/// legt auf Wunsch einen Vorgang an.
/// </summary>
internal static class InboxEndpoints
{
    public static IEndpointRouteBuilder MapInboxEndpoints(this IEndpointRouteBuilder app, long maxRequestBytes)
    {
        var group = app.MapGroup("/api/inbox").RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapGet("", ListAsync);
        group.MapPost("", UploadAsync).DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(maxRequestBytes));
        group.MapPost("/camera", CameraAsync).DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(maxRequestBytes));
        group.MapPost("/{id:guid}/assign", AssignAsync);
        group.MapPut("/{id:guid}/owner", OwnerAsync);
        group.MapGet("/auto-assigned", AutoAssignedAsync);
        group.MapPost("/{id:guid}/return", ReturnAsync);
        return app;
    }

    private static async Task<IResult> ListAsync(bool? discarded, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var deleted = discarded == true;
        var documents = await db.Documents.Where(InboxAccess.VisibleTo(caller)).Where(d => d.IsDeleted == deleted)
            .OrderBy(d => d.CreatedAt).ToListAsync(ct);
        var result = new List<InboxItemDto>();
        // Vorschläge (175) nur aus Einträgen, die die Person sieht und die noch laufen.
        var candidates = deleted ? [] : (await access.Visible(caller).ToListAsync(ct)).Where(Infrastructure.Tasks.ReviewPlan.IsActive).ToList();
        // Dazu die Einträge aus den Regeln (254), vor den übrigen; auch sie nur, wenn die Person sie sieht.
        var rules = deleted ? [] : (await InboxRules.LoadAsync(db, ct)).Rules.Where(r => r is { Enabled: true, ObjectIds.Count: > 0 }).ToList();
        var ids = documents.Select(d => d.Id).ToList();
        var versions = rules.Count == 0 ? [] : await db.DocumentVersions.Where(v => ids.Contains(v.DocumentId)).Where(v => v.OriginalName != null).Select(v => new { v.DocumentId, FileName = v.OriginalName! }).ToListAsync(ct);
        var fileNames = versions.ToLookup(v => v.DocumentId, v => v.FileName);
        foreach (var document in documents)
        {
            var suggestions = RuleSuggestions(rules, document, fileNames[document.Id], candidates);
            suggestions.AddRange(Infrastructure.Inbox.Suggestions.For(document.ContentText, candidates).Where(s => suggestions.TrueForAll(r => r.ObjectId != s.ObjectId)));
            result.Add(await ToItemAsync(document, caller, access, db, ct) with
            {
                Suggestions = suggestions,
                DateSuggestions = deleted ? [] : DateSuggestions.For(document.ContentText, access.Today),
                Duplicates = deleted ? [] : await DuplicatesAsync(document, caller, access, db, ct),
            });
        }

        return TypedResults.Ok(result);
    }

    /// <summary>„Schon vorhanden“ (300): auch was über Scanner, Mail oder Eingangsordner kam, wo niemand gefragt werden kann.</summary>
    private static async Task<IReadOnlyList<DuplicateDto>> DuplicatesAsync(Document document, Caller caller, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var versions = await db.DocumentVersions.Where(v => v.DocumentId == document.Id).OrderByDescending(v => v.Number).Select(v => new { v.BlobHash, v.OriginalName }).ToListAsync(ct);
        return await Infrastructure.Documents.Duplicates.FindAsync(db, access, caller, [.. versions.Select(v => v.BlobHash).Distinct()], versions.FirstOrDefault()?.OriginalName, document.Id, ct);
    }

    private static List<InboxSuggestionDto> RuleSuggestions(List<MyDocs.Shared.Admin.InboxRuleDto> rules, Document document, IEnumerable<string> fileNames, List<DocObject> candidates)
    {
        if (rules.Count == 0)
        {
            return [];
        }

        var visible = candidates.ToDictionary(c => c.Id);
        return [.. InboxRules.SuggestedObjects(rules, document, fileNames)
            .Where(s => visible.ContainsKey(s.ObjectId))
            .Select(s => new InboxSuggestionDto(s.ObjectId, visible[s.ObjectId].Title, visible[s.ObjectId].TypeKey, []) { Rule = s.Rule })];
    }

    /// <summary>Hochladen ohne Eintrag: in den eigenen Posteingang oder in den des Haushalts.</summary>
    private static async Task<IResult> UploadAsync(bool? household, string? source, bool? check, HttpRequest request, ClaimsPrincipal principal, ObjectAccess access,
        MyDocsDbContext db, BlobStore blobs, ProcessingScheduler processing, AuditLog audit, IOptions<MyDocsOptions> options, TimeProvider time, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (caller.PersonId is null && household != true)
        {
            return ApiProblems.Of(DocumentErrors.Forbidden, StatusCodes.Status403Forbidden);
        }

        var upload = await DocumentEndpoints.ReadFileAsync(request, blobs, options.Value, ct);
        if (upload.Problem is { } problem)
        {
            return problem;
        }

        if (check == true && await Infrastructure.Documents.Duplicates.ProblemAsync(db, access, caller, blobs, upload, ct) is { } duplicate)
        {
            return duplicate;
        }

        // Der Eingangsordner des Desktop-Clients meldet sich als eigener Kanal (19).
        var channel = source == DocumentSources.Desktop ? DocumentSources.Desktop : DocumentSources.Upload;
        var document = await InboxIntake.AddAsync(db, processing, audit, upload.Hash, upload.Size, upload.FileName, upload.ContentType,
            household == true ? null : caller.PersonId, channel, null, caller.UserId, time.GetUtcNow(), ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await ToItemAsync(document, caller, access, db, ct));
    }

    /// <summary>
    /// Kamera (23, 146): die Seiten als JPEG in der gewählten Reihenfolge; daraus wird ein PDF, das der Worker wie jeden
    /// Scan dreht, gerade richtet und erkennt. Zusammen höchstens so groß wie eine Datei.
    /// </summary>
    private static async Task<IResult> CameraAsync(bool? household, HttpRequest request, ClaimsPrincipal principal, ObjectAccess access,
        MyDocsDbContext db, BlobStore blobs, ProcessingScheduler processing, AuditLog audit, IOptions<MyDocsOptions> options, TimeProvider time, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (caller.PersonId is null && household != true)
        {
            return ApiProblems.Of(DocumentErrors.Forbidden, StatusCodes.Status403Forbidden);
        }

        var maxBytes = options.Value.MaxFileSizeMegabytes * 1024L * 1024L;
        if (!Microsoft.Net.Http.Headers.MediaTypeHeaderValue.TryParse(request.ContentType, out var type)
            || Microsoft.Net.Http.Headers.HeaderUtilities.RemoveQuotes(type.Boundary).Value is not { Length: > 0 } boundary)
        {
            return ApiProblems.Of(DocumentErrors.NoFile);
        }

        var pages = new List<byte[]>();
        long total = 0;
        var reader = new Microsoft.AspNetCore.WebUtilities.MultipartReader(boundary, request.Body);
        try
        {
            while (await reader.ReadNextSectionAsync(ct) is { } section)
            {
                if (pages.Count >= CameraLimits.MaxPages)
                {
                    return ApiProblems.Of(DocumentErrors.TooManyPages);
                }

                using var buffer = new MemoryStream();
                await section.Body.CopyToAsync(buffer, ct);
                total += buffer.Length;
                if (total > maxBytes)
                {
                    return ApiProblems.Of(DocumentErrors.TooLarge, StatusCodes.Status413PayloadTooLarge);
                }

                pages.Add(buffer.ToArray());
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException)
        {
            // Abgebrochener oder leerer Multipart-Body.
            return ApiProblems.Of(DocumentErrors.NoFile);
        }

        if (pages.Count == 0)
        {
            return ApiProblems.Of(DocumentErrors.NoFile);
        }

        byte[] pdf;
        try
        {
            pdf = JpegPdf.Build(pages);
        }
        catch (InvalidJpegException)
        {
            return ApiProblems.Of(DocumentErrors.InvalidImage);
        }

        var now = time.GetUtcNow();
        var local = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.Local);
        var fileName = $"Kamera {local.ToString("yyyy-MM-dd HH.mm", System.Globalization.CultureInfo.InvariantCulture)}.pdf";
        var (hash, size) = await blobs.StoreAsync(new MemoryStream(pdf), long.MaxValue, ct);
        var document = await InboxIntake.AddAsync(db, processing, audit, hash, size, fileName, "application/pdf",
            household == true ? null : caller.PersonId, DocumentSources.Camera, null, caller.UserId, now, ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await ToItemAsync(document, caller, access, db, ct));
    }

    private static async Task<IResult> AssignAsync(Guid id, InboxAssignRequest request, ClaimsPrincipal principal, ObjectAccess access,
        Infrastructure.Documents.DocumentReminders reminders, MyDocsDbContext db, AuditLog audit, TimeProvider time, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await db.Documents.Where(InboxAccess.VisibleTo(caller)).FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted, ct) is not { } document)
        {
            return ApiProblems.Of(DocumentErrors.NotFound, StatusCodes.Status404NotFound);
        }

        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > 200)
        {
            return ApiProblems.Of(DocumentErrors.TitleRequired);
        }

        if (!(await DocumentSettingsStore.KindsAsync(db, ct)).CanAssign(request.Kind, document.Kind))
        {
            return ApiProblems.Of(DocumentErrors.InvalidKind);
        }

        if (!TaxYears.IsValid(request.TaxYear, access.Today) || (request.TaxCategory is not null && request.TaxYear is null))
        {
            return ApiProblems.Of(DocumentErrors.InvalidTaxYear);
        }

        if (!TaxCategories.IsValid(request.TaxCategory))
        {
            return ApiProblems.Of(DocumentErrors.InvalidTaxCategory);
        }

        var wanted = request.ObjectIds.Distinct().ToList();
        if (wanted.Count == 0)
        {
            return ApiProblems.Of(DocumentErrors.NeedsObject);
        }

        var objects = await access.Visible(caller).Where(o => wanted.Contains(o.Id)).ToListAsync(ct);
        if (objects.Count != wanted.Count)
        {
            return ApiProblems.Of(DocumentErrors.Forbidden, StatusCodes.Status403Forbidden);
        }

        foreach (var item in objects)
        {
            if (!await access.CanEditAsync(caller, item, ct))
            {
                return ApiProblems.Of(DocumentErrors.Forbidden, StatusCodes.Status403Forbidden);
            }
        }

        var wantsTask = request.TaskTitle is not null || request.TaskDueOn is not null;
        if (wantsTask && (string.IsNullOrWhiteSpace(request.TaskTitle) || request.TaskTitle.Trim().Length > 200))
        {
            return ApiProblems.Of(DocumentErrors.TaskTitleRequired);
        }

        // Wiedervorlage (266): Nach dem Zuordnen gelten die Rechte der Einträge, auch für die Wahl der Person.
        if (request.Reminder is { } reminder
            && await reminders.SetAsync(document, reminder, (await reminders.AudienceAsync(ct)).Of(objects), caller.UserId, ct) is { } reminderError)
        {
            return ApiProblems.Of(reminderError);
        }

        var now = time.GetUtcNow();
        document.Title = request.Title.Trim();
        document.Kind = request.Kind;
        document.DocumentDate = request.DocumentDate;
        // Lag ein Vorschlag vor und bleibt das Steuerjahr leer, gilt er als abgelehnt (207): Er stand vorausgefüllt da.
        document.TaxSuggestionDismissed |= request.TaxYear is null && Infrastructure.Documents.TaxSuggestions.Visible(document) is not null;
        document.TaxYear = request.TaxYear;
        document.TaxCategory = request.TaxCategory;
        document.InInbox = false;
        document.InboxPersonId = null;
        document.UpdatedAt = now;
        db.DocumentObjects.AddRange(objects.Select(o => new DocumentObject { DocumentId = id, ObjectId = o.Id }));
        await SearchIndex.UpdateAsync(db, document, ct);

        if (wantsTask)
        {
            var task = new WorkTask
            {
                Id = Guid.CreateVersion7(),
                Kind = TaskKinds.Task,
                Title = request.TaskTitle!.Trim(),
                ResponsiblePersonId = caller.PersonId,
                DueOn = request.TaskDueOn,
                CreatedAt = now,
                CreatedBy = caller.UserId,
            };
            db.Tasks.Add(task);
            db.TaskObjects.AddRange(objects.Select(o => new TaskObject { TaskId = task.Id, ObjectId = o.Id }));
        }

        foreach (var item in objects)
        {
            audit.Add(AuditActions.DocumentAssigned, caller.UserId, item.OwnerPersonId, item.Id, id, document.Title, item.Title);
        }

        await db.SaveChangesAsync(ct);
        // Ist der Posteingang jetzt leer, schließt die Wiedervorlage den Vorgang „Posteingang abarbeiten“ beim nächsten Lauf.
        return TypedResults.Ok(await DocumentEndpoints.ToDtoAsync(document, caller, access, db, ct));
    }

    /// <summary>Was Regeln in den letzten 30 Tagen automatisch zugeordnet haben (258), soweit die Person es sieht.</summary>
    private static async Task<IResult> AutoAssignedAsync(ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct) with { AdminView = false };
        var since = access.Now.AddDays(-30);
        var visible = access.Visible(caller);
        var documents = await db.Documents.Where(d => d.AutoAssignedAt >= since && !d.IsDeleted && !d.InInbox
                && db.DocumentObjects.Any(l => l.DocumentId == d.Id && visible.Any(o => o.Id == l.ObjectId)))
            .OrderByDescending(d => d.AutoAssignedAt).ToListAsync(ct);
        var ids = documents.Select(d => d.Id).ToList();
        var objects = (await (from l in db.DocumentObjects
                              join o in visible on l.ObjectId equals o.Id
                              where ids.Contains(l.DocumentId)
                              orderby o.Title
                              select new { l.DocumentId, o.Id, o.Title, o.TypeKey }).ToListAsync(ct)).ToLookup(o => o.DocumentId);
        return TypedResults.Ok(documents.Select(d => new AutoAssignedDto(d.Id, d.Title, DocumentNumbers.Format(d.Number), d.AutoAssignedAt!.Value, d.AutoAssignedRule ?? string.Empty,
            [.. objects[d.Id].Select(o => new DocumentObjectRefDto(o.Id, o.Title, o.TypeKey))])).ToList());
    }

    /// <summary>
    /// Zurück in den Posteingang (258), aus dem das Dokument kam: löst alle Einträge, deshalb muss die Person jeden ändern
    /// dürfen. Automatisch zugeordnet wird es erst wieder nach einer erneuten Analyse von Hand.
    /// </summary>
    private static async Task<IResult> ReturnAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, AuditLog audit, TimeProvider time, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await DocumentEndpoints.FindVisibleAsync(id, caller, access, db, ct) is not { IsDeleted: false, InInbox: false, AutoAssignedAt: not null } document)
        {
            return ApiProblems.Of(DocumentErrors.NotFound, StatusCodes.Status404NotFound);
        }

        var links = await db.DocumentObjects.Where(l => l.DocumentId == id).ToListAsync(ct);
        var objectIds = links.Select(l => l.ObjectId).ToList();
        var objects = await db.Objects.Where(o => objectIds.Contains(o.Id)).ToListAsync(ct);
        foreach (var item in objects)
        {
            if (!await access.CanEditAsync(caller, item, ct))
            {
                return ApiProblems.Of(DocumentErrors.Forbidden, StatusCodes.Status403Forbidden);
            }
        }

        foreach (var item in objects)
        {
            audit.Add(AuditActions.DocumentUnassigned, caller.UserId, item.OwnerPersonId, item.Id, id, document.Title, item.Title);
        }

        db.DocumentObjects.RemoveRange(links);
        document.InInbox = true;
        // Hat die Person keinen Posteingang mehr, geht das Dokument an die, die es zurückholt, nie an den Haushalt.
        document.InboxPersonId = document.AutoAssignedFrom is { } from && !await InboxRules.IsInboxPersonAsync(db, from, ct) ? caller.PersonId : document.AutoAssignedFrom;
        (document.AutoAssignedAt, document.AutoAssignedRule, document.AutoAssignedFrom, document.AutoAssignBlocked) = (null, null, null, true);
        // Die Steuerangaben stehen beim Zuordnen wieder als Vorschlag da.
        (document.TaxYear, document.TaxCategory) = (null, null);
        document.UpdatedAt = time.GetUtcNow();
        await SearchIndex.UpdateAsync(db, document, ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await ToItemAsync(document, caller, access, db, ct));
    }

    /// <summary>Privat → Haushalt durch die Person; Haushalt → privat übernimmt jedes Mitglied für sich.</summary>
    private static async Task<IResult> OwnerAsync(Guid id, InboxOwnerRequest request, ClaimsPrincipal principal, ObjectAccess access,
        MyDocsDbContext db, TimeProvider time, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await db.Documents.Where(InboxAccess.VisibleTo(caller)).FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted, ct) is not { } document)
        {
            return ApiProblems.Of(DocumentErrors.NotFound, StatusCodes.Status404NotFound);
        }

        if (!request.Household && caller.PersonId is null)
        {
            return ApiProblems.Of(DocumentErrors.Forbidden, StatusCodes.Status403Forbidden);
        }

        document.InboxPersonId = request.Household ? null : caller.PersonId;
        document.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await ToItemAsync(document, caller, access, db, ct));
    }

    internal static async Task<InboxItemDto> ToItemAsync(Document document, Caller caller, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var dto = await DocumentEndpoints.ToDtoAsync(document, caller, access, db, ct);
        return new InboxItemDto(document.Id, document.Title, document.Kind, document.DocumentDate, document.Source, document.SourceDetail,
            document.InboxPersonId is null, document.CreatedAt, dto.Current, document.DeletedAt)
        {
            Number = dto.Number,
            HasMacros = document.HasMacros,
            TaxSuggestion = dto.TaxSuggestion,
            Reminder = dto.Reminder,
        };
    }
}
