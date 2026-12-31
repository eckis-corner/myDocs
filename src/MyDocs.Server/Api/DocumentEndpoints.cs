using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Documents;
using MyDocs.Server.Infrastructure.Files;
using MyDocs.Server.Infrastructure.Inbox;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Server.Infrastructure.Processing;
using MyDocs.Server.Infrastructure.Search;
using MyDocs.Server.Infrastructure.Templates;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;

namespace MyDocs.Server.Api;

/// <summary>
/// Dokumente an Objekten (M1.5). Rechte erbt ein Dokument von seinen Objekten: Wer eines sieht, sieht das Dokument;
/// wer eines bearbeiten darf, lädt Versionen hoch und ändert die Angaben (33).
/// </summary>
internal static class DocumentEndpoints
{
    public static IEndpointRouteBuilder MapDocumentEndpoints(this IEndpointRouteBuilder app, long maxRequestBytes)
    {
        app.MapGet("/api/objects/{id:guid}/documents", ListAsync).RequireAuthorization();
        app.MapPost("/api/objects/{id:guid}/documents", UploadAsync).RequireAuthorization()
            .DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(maxRequestBytes));

        var group = app.MapGroup("/api/documents").RequireAuthorization();
        group.MapGet("/{id:guid}", GetAsync);
        group.MapPut("/{id:guid}", UpdateAsync);
        group.MapPost("/{id:guid}/versions", AddVersionAsync).DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(maxRequestBytes));
        group.MapGet("/{id:guid}/content", ContentAsync);
        group.MapGet("/{id:guid}/preview", PreviewAsync);
        group.MapGet("/{id:guid}/thumbnail", ThumbnailAsync);
        group.MapPut("/{id:guid}/objects", LinkAsync);
        group.MapPut("/{id:guid}/tax-suggestion", TaxSuggestionAsync);
        group.MapPost("/{id:guid}/analyze", AnalyzeAsync);
        group.MapDelete("/{id:guid}", DeleteAsync);
        group.MapPost("/{id:guid}/restore", RestoreAsync);
        group.MapGet("/shelf", ShelfAsync);
        group.MapPut("/{id:guid}/archive", ArchiveAsync);
        return app;
    }

    private static async Task<IResult> ListAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await VisibleObjects(access, caller).FirstOrDefaultAsync(o => o.Id == id, ct) is not { } item)
        {
            return NotFound();
        }

        await access.RecordForeignAccessAsync(caller, [item], "documents", ct);

        var ids = await db.DocumentObjects.Where(l => l.ObjectId == id).Select(l => l.DocumentId).ToListAsync(ct);
        var documents = await db.Documents.Where(d => ids.Contains(d.Id) && !d.IsDeleted).OrderByDescending(d => d.DocumentDate ?? DateOnly.MinValue).ThenBy(d => d.Title).ToListAsync(ct);
        var result = new List<DocumentDto>();
        var naming = await FileNaming.LoadAsync(db, ct);
        foreach (var document in documents)
        {
            result.Add(await ToDtoAsync(document, caller, access, db, ct, id, naming));
        }

        return TypedResults.Ok(result);
    }

    private static async Task<IResult> GetAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        return await FindVisibleAsync(id, caller, access, db, ct) is { } document ? TypedResults.Ok(await ToDtoAsync(document, caller, access, db, ct)) : NotFound();
    }

    private static async Task<IResult> UploadAsync(Guid id, bool? check, HttpRequest request, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db,
        BlobStore blobs, ProcessingScheduler queue, AuditLog audit, IOptions<MyDocsOptions> options, TimeProvider time, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await access.Visible(caller).FirstOrDefaultAsync(o => o.Id == id, ct) is not { } item)
        {
            return NotFound();
        }

        if (!await access.CanEditAsync(caller, item, ct))
        {
            return Forbidden();
        }

        var upload = await ReadFileAsync(request, blobs, options.Value, ct);
        if (upload.Problem is { } problem)
        {
            return problem;
        }

        if (check == true && await Duplicates.ProblemAsync(db, access, caller, blobs, upload, ct) is { } duplicate)
        {
            return duplicate;
        }

        var now = time.GetUtcNow();
        var document = new Document
        {
            Id = Guid.CreateVersion7(),
            Title = TitleFrom(upload.FileName),
            CreatedAt = now,
            CreatedBy = caller.UserId,
            UpdatedAt = now,
        };
        db.Documents.Add(document);
        db.DocumentObjects.Add(new DocumentObject { DocumentId = document.Id, ObjectId = item.Id });
        db.DocumentVersions.Add(Version(document.Id, 1, upload, caller.UserId, now));
        await queue.EnqueueAsync(upload.Hash, upload.FileName, ct);
        document.ContentText = await queue.TextAsync(upload.Hash, ct);
        await SearchIndex.UpdateAsync(db, document, ct);
        audit.Add(AuditActions.DocumentUploaded, caller.UserId, item.OwnerPersonId, item.Id, document.Id, document.Title, upload.FileName);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await ToDtoAsync(document, caller, access, db, ct, id));
    }

    private static async Task<IResult> AddVersionAsync(Guid id, HttpRequest request, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db,
        BlobStore blobs, VersionWriter writer, ProcessingScheduler queue, AuditLog audit, IOptions<MyDocsOptions> options, TimeProvider time, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await FindVisibleAsync(id, caller, access, db, ct) is not { IsDeleted: false } document)
        {
            return NotFound();
        }

        if (!await CanEditAsync(document.Id, caller, access, db, ct))
        {
            return Forbidden();
        }

        // Wer ausgecheckt hat, lädt über den Check-out hoch; alle anderen warten, bis er eincheckt (17).
        if (IsLocked(document, time.GetUtcNow()))
        {
            return ApiProblems.Of(DocumentErrors.Locked, StatusCodes.Status409Conflict);
        }

        var upload = await ReadFileAsync(request, blobs, options.Value, ct);
        if (upload.Problem is { } problem)
        {
            return problem;
        }

        // Ein Entwurf wird ersetzt; aus einem freigegebenen Dokument wird eine neue Fassung (310).
        var now = time.GetUtcNow();
        var current = await writer.CurrentAsync(id, ct);
        var saved = await writer.SaveAsync(current, upload, caller.UserId, now, ct);
        // Der Text gehört zur aktuellen Version; ist der neue Inhalt noch nicht verarbeitet, gilt bis dahin keiner.
        document.ContentText = await queue.TextAsync(upload.Hash, ct);
        document.UpdatedAt = now;
        await SearchIndex.UpdateAsync(db, document, ct);
        audit.Add(ReferenceEquals(saved, current) ? AuditActions.DocumentSaved : AuditActions.DocumentVersionAdded, caller.UserId, await OwnerAsync(db, id, ct), documentId: id,
            title: document.Title, details: $"{saved.Number}: {upload.FileName}");
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await ToDtoAsync(document, caller, access, db, ct));
    }

    private static async Task<IResult> ContentAsync(Guid id, int? version, bool? download, bool? offline, Guid? entry, ClaimsPrincipal principal, ObjectAccess access,
        MyDocsDbContext db, BlobStore blobs, AuditLog audit, HttpResponse response, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        // Offline-Kopie im Desktop-Client (251): im Protokoll als solche erkennbar.
        if (await OpenAsync(id, version, caller, access, db, audit, offline == true ? "offline" : "download", entry, ct) is not ({ } file, var name))
        {
            return NotFound();
        }

        // Nur ausgewählte Typen zeigt der Browser direkt; alles andere ist ein Download ohne Vorschau.
        var inline = download != true && Previews.InlineTypes.Contains(file.ContentType);
        return Stream(response, blobs, file.BlobHash, file.Size, inline ? file.ContentType : "application/octet-stream", name, inline);
    }

    /// <summary>
    /// Vorschau im Browser (101, 24): das PDF aus dem Worker (Office-Dateien, Scans mit Textebene), sonst das Original,
    /// wenn der Browser es gefahrlos zeigen kann.
    /// </summary>
    private static async Task<IResult> PreviewAsync(Guid id, int? version, ClaimsPrincipal principal, ObjectAccess access,
        MyDocsDbContext db, BlobStore blobs, Infrastructure.Pdf.DraftStamp stamp, AuditLog audit, HttpResponse response, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await OpenAsync(id, version, caller, access, db, audit, "preview", null, ct) is not ({ } file, var name))
        {
            return NotFound();
        }

        var pdf = await db.BlobDerivatives.AsNoTracking().FirstOrDefaultAsync(d => d.SourceHash == file.BlobHash && d.Kind == DerivativeKinds.Pdf, ct);
        if (pdf is not null)
        {
            // Nicht freigegeben: nur mit dem Stempel „ENTWURF“ (311).
            var shown = file.IsDraft ? await stamp.ForAsync(pdf, ct) : pdf;
            if (shown is null)
            {
                return ApiProblems.Of(DocumentErrors.StampFailed, StatusCodes.Status503ServiceUnavailable);
            }

            return Stream(response, blobs, shown.BlobHash, shown.Size, "application/pdf", Path.ChangeExtension(name, ".pdf"), inline: true);
        }

        return Previews.InlineTypes.Contains(file.ContentType)
            ? Stream(response, blobs, file.BlobHash, file.Size, file.ContentType, name, inline: true)
            : NotFound();
    }

    /// <summary>Vorschaubild der ersten Seite (PNG); wie Listen ohne Eintrag im Protokoll.</summary>
    private static async Task<IResult> ThumbnailAsync(Guid id, int? version, ClaimsPrincipal principal, ObjectAccess access,
        MyDocsDbContext db, BlobStore blobs, HttpResponse response, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await FindVisibleAsync(id, caller, access, db, ct) is null || await FindVersionAsync(db, id, version, ct) is not { } file)
        {
            return NotFound();
        }

        var thumbnail = await db.BlobDerivatives.AsNoTracking().FirstOrDefaultAsync(d => d.SourceHash == file.BlobHash && d.Kind == DerivativeKinds.Thumbnail, ct);
        return thumbnail is null ? NotFound() : Stream(response, blobs, thumbnail.BlobHash, thumbnail.Size, "image/png", "thumbnail.png", inline: true);
    }

    /// <summary>Öffnen einer Version (Download oder Vorschau): Rechte, Protokoll des Eigentümers und Admin-Einsicht (31, 106).</summary>
    /// <param name="entry">Eintrag, an dem geöffnet wird; er steht im Dateinamen (299).</param>
    private static async Task<(DocumentVersion? File, string Name)> OpenAsync(Guid id, int? version, Caller caller, ObjectAccess access, MyDocsDbContext db, AuditLog audit,
        string context, Guid? entry, CancellationToken ct)
    {
        if (await FindVisibleAsync(id, caller, access, db, ct) is not { } document || await FindVersionAsync(db, id, version, ct) is not { } file)
        {
            return (null, string.Empty);
        }

        var linked = VisibleObjects(access, caller).Where(o => db.DocumentObjects.Any(l => l.DocumentId == id && l.ObjectId == o.Id));
        await access.RecordForeignAccessAsync(caller, await linked.ToListAsync(ct), context, ct);
        await audit.WriteAsync(AuditActions.DocumentDownloaded, caller.UserId, await OwnerAsync(db, id, ct), documentId: id, title: document.Title,
            details: $"{file.Number}: {file.FileName}{context switch { "preview" => " (Vorschau)", "offline" => " (offline)", _ => string.Empty }}", ct: ct);
        return (file, await DownloadNameAsync(document, file, caller, access, db, entry, null, ct));
    }

    /// <summary>Dateiname beim Herunterladen, Öffnen und Bearbeiten (299).</summary>
    internal static async Task<string> DownloadNameAsync(Document document, DocumentVersion version, Caller caller, ObjectAccess access, MyDocsDbContext db,
        Guid? entry, string? extension, CancellationToken ct)
    {
        var latest = await db.DocumentVersions.Where(v => v.DocumentId == document.Id).MaxAsync(v => v.Number, ct);
        return (await FileNaming.LoadAsync(db, ct)).Download(document, version, latest, await FileNaming.EntryAsync(db, access, caller, document.Id, entry, ct), extension);
    }

    private static Task<DocumentVersion?> FindVersionAsync(MyDocsDbContext db, Guid id, int? version, CancellationToken ct)
    {
        var query = db.DocumentVersions.AsNoTracking().Where(v => v.DocumentId == id);
        return version is { } number
            ? query.FirstOrDefaultAsync(v => v.Number == number, ct)
            : query.OrderByDescending(v => v.Number).FirstOrDefaultAsync(ct);
    }

    private static Microsoft.AspNetCore.Http.HttpResults.PushStreamHttpResult Stream(HttpResponse response, BlobStore blobs, string hash, long size, string contentType, string fileName, bool inline)
    {
        var disposition = new ContentDispositionHeaderValue(inline ? "inline" : "attachment");
        disposition.SetHttpFileName(fileName);
        response.Headers.ContentDisposition = disposition.ToString();
        response.Headers.CacheControl = "private, no-store";
        response.ContentLength = size;
        if (inline)
        {
            SecurityHeadersMiddleware.AllowSameOriginFraming(response.HttpContext);
        }

        return TypedResults.Stream(output => blobs.CopyToAsync(hash, output, response.HttpContext.RequestAborted), contentType);
    }

    private static async Task<IResult> UpdateAsync(Guid id, DocumentUpdateRequest request, ClaimsPrincipal principal, ObjectAccess access,
        MyDocsDbContext db, TimeProvider time, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await FindVisibleAsync(id, caller, access, db, ct) is not { IsDeleted: false } document)
        {
            return NotFound();
        }

        if (!await CanEditAsync(id, caller, access, db, ct))
        {
            return Forbidden();
        }

        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Length > 200)
        {
            return ApiProblems.Of(DocumentErrors.TitleRequired);
        }

        // Deaktivierte Arten nicht neu vergeben; die bisherige darf bleiben (253).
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

        document.Title = request.Title.Trim();
        document.Kind = request.Kind;
        document.TaxYear = request.TaxYear;
        document.TaxCategory = request.TaxCategory;
        document.DocumentDate = request.DocumentDate;
        document.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim()[..Math.Min(request.Note.Trim().Length, 2000)];
        document.UpdatedAt = time.GetUtcNow();
        await SearchIndex.UpdateAsync(db, document, ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await ToDtoAsync(document, caller, access, db, ct));
    }

    /// <summary>Vorschlag „steuerlich relevant?“ (207) übernehmen oder ablehnen; abgelehnt kommt er nicht wieder.</summary>
    private static async Task<IResult> TaxSuggestionAsync(Guid id, TaxSuggestionDecision request, ClaimsPrincipal principal, ObjectAccess access,
        MyDocsDbContext db, TimeProvider time, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await FindVisibleAsync(id, caller, access, db, ct) is not { IsDeleted: false } document || Infrastructure.Documents.TaxSuggestions.Visible(document) is not { } suggestion)
        {
            return NotFound();
        }

        if (!await CanEditAsync(id, caller, access, db, ct))
        {
            return Forbidden();
        }

        if (request.Accept)
        {
            document.TaxYear = suggestion.Year;
            document.TaxCategory = suggestion.Category;
        }
        else
        {
            document.TaxSuggestionDismissed = true;
        }

        document.UpdatedAt = time.GetUtcNow();
        await SearchIndex.UpdateAsync(db, document, ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await ToDtoAsync(document, caller, access, db, ct));
    }

    /// <summary>
    /// Neue Zuordnung (21, 228): weitere Einträge, lösen, verschieben. Objekte, die der Aufrufer nicht sieht, bleiben
    /// unverändert zugeordnet; hinzufügen und entfernen darf er nur bei Objekten, die er bearbeiten kann. Hinzufügen
    /// geht nur zu Einträgen außerhalb des Papierkorbs, lösen auch von einem gelöschten. Jede Änderung kommt ins
    /// Protokoll des Eigentümers (229).
    /// </summary>
    private static async Task<IResult> LinkAsync(Guid id, DocumentObjectsRequest request, ClaimsPrincipal principal, ObjectAccess access,
        MyDocsDbContext db, AuditLog audit, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await FindVisibleAsync(id, caller, access, db, ct) is not { IsDeleted: false } document)
        {
            return NotFound();
        }

        var current = await db.DocumentObjects.Where(l => l.DocumentId == id).ToListAsync(ct);
        var currentIds = current.Select(l => l.ObjectId).ToList();
        var visibleIds = await VisibleObjects(access, caller).Where(o => currentIds.Contains(o.Id)).Select(o => o.Id).ToListAsync(ct);
        var wanted = request.ObjectIds.Distinct().ToHashSet();
        wanted.UnionWith(currentIds.Except(visibleIds));
        if (wanted.Count == 0)
        {
            return ApiProblems.Of(DocumentErrors.NeedsObject);
        }

        var added = new List<DocObject>();
        foreach (var objectId in wanted.Except(currentIds))
        {
            if (await access.Visible(caller).FirstOrDefaultAsync(o => o.Id == objectId, ct) is not { } item || !await access.CanEditAsync(caller, item, ct))
            {
                return Forbidden();
            }

            added.Add(item);
        }

        var removed = new List<DocObject>();
        foreach (var objectId in currentIds.Except(wanted))
        {
            if (await VisibleObjects(access, caller).FirstOrDefaultAsync(o => o.Id == objectId, ct) is not { } item || !await access.CanEditAsync(caller, item, ct))
            {
                return Forbidden();
            }

            removed.Add(item);
        }

        // Zugeordnet heißt: nicht mehr im Posteingang.
        document.InInbox = false;
        document.InboxPersonId = null;
        // Von Hand umgehängt: steht nicht mehr unter „Automatisch zugeordnet“ (258).
        document.AutoAssignedAt = removed.Count > 0 ? null : document.AutoAssignedAt;
        db.DocumentObjects.RemoveRange(current.Where(l => !wanted.Contains(l.ObjectId)));
        db.DocumentObjects.AddRange(added.Select(o => new DocumentObject { DocumentId = id, ObjectId = o.Id }));
        foreach (var item in removed)
        {
            audit.Add(AuditActions.DocumentUnassigned, caller.UserId, item.OwnerPersonId, item.Id, id, document.Title, item.Title);
        }

        foreach (var item in added)
        {
            audit.Add(AuditActions.DocumentAssigned, caller.UserId, item.OwnerPersonId, item.Id, id, document.Title, item.Title);
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await ToDtoAsync(document, caller, access, db, ct));
    }

    /// <summary>
    /// Erneute Analyse (258): wendet die Posteingangsregeln noch einmal an, im Posteingang und bei abgelegten Dokumenten.
    /// Fehlt der Text, wird er erst erkannt; die Regeln greifen dann danach.
    /// </summary>
    private static async Task<IResult> AnalyzeAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, ProcessingScheduler processing,
        AuditLog audit, TimeProvider time, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await FindVisibleAsync(id, caller, access, db, ct) is not { IsDeleted: false } document)
        {
            return NotFound();
        }

        if (!await CanEditAsync(id, caller, access, db, ct))
        {
            return Forbidden();
        }

        document.AutoAssignBlocked = false;
        if (string.IsNullOrWhiteSpace(document.ContentText))
        {
            var current = await db.DocumentVersions.Where(v => v.DocumentId == id).OrderByDescending(v => v.Number).FirstAsync(ct);
            document.AnalysisPending = await processing.RecognizeAgainAsync(current.BlobHash, current.FileName, ct);
            if (document.AnalysisPending)
            {
                await db.SaveChangesAsync(ct);
                return TypedResults.Ok(new DocumentAnalysisDto(DocumentAnalysisOutcomes.Waiting));
            }
        }

        var outcome = await InboxRules.ApplyAsync(db, audit, document, time.GetUtcNow(), ct, InboxRuleRun.Manual);
        await SearchIndex.UpdateAsync(db, document, ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(new DocumentAnalysisDto(outcome switch
        {
            InboxRuleOutcome.Assigned => DocumentAnalysisOutcomes.Assigned,
            InboxRuleOutcome.Changed => DocumentAnalysisOutcomes.Changed,
            _ => DocumentAnalysisOutcomes.Unchanged,
        }));
    }

    private static async Task<IResult> DeleteAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, AuditLog audit,
        Infrastructure.Documents.DocumentReminders reminders, TimeProvider time, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await FindVisibleAsync(id, caller, access, db, ct) is not { IsDeleted: false } document)
        {
            return NotFound();
        }

        if (!await CanEditAsync(id, caller, access, db, ct))
        {
            return Forbidden();
        }

        document.IsDeleted = true;
        document.DeletedAt = time.GetUtcNow();
        // Die Wiedervorlage ruht im Papierkorb (268); nach dem Wiederherstellen legt der Dienst sie wieder vor.
        await reminders.DiscardAsync(id, caller.UserId, ct);
        audit.Add(AuditActions.DocumentDeleted, caller.UserId, await OwnerAsync(db, id, ct), documentId: id, title: document.Title);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> RestoreAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, AuditLog audit, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await FindVisibleAsync(id, caller, access, db, ct) is not { IsDeleted: true } document)
        {
            return NotFound();
        }

        if (!await CanEditAsync(id, caller, access, db, ct))
        {
            return Forbidden();
        }

        document.IsDeleted = false;
        document.DeletedAt = null;
        audit.Add(AuditActions.DocumentRestored, caller.UserId, await OwnerAsync(db, id, ct), documentId: id, title: document.Title);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await ToDtoAsync(document, caller, access, db, ct));
    }

    /// <summary>Ins Archiv legen oder zurückholen (259). Dokumente im Posteingang gehören erst zu einem Eintrag.</summary>
    private static async Task<IResult> ArchiveAsync(Guid id, DocumentArchiveRequest request, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db,
        AuditLog audit, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await FindVisibleAsync(id, caller, access, db, ct) is not { IsDeleted: false } document)
        {
            return NotFound();
        }

        if (!await CanEditAsync(id, caller, access, db, ct))
        {
            return Forbidden();
        }

        if (document.InInbox)
        {
            return ApiProblems.Of(DocumentErrors.NeedsObject);
        }

        if (request.Archived != (document.ArchivedAt is not null))
        {
            document.ArchivedAt = request.Archived ? access.Now : null;
            audit.Add(request.Archived ? AuditActions.DocumentArchived : AuditActions.DocumentUnarchived, caller.UserId, await OwnerAsync(db, id, ct), documentId: id, title: document.Title);
            await db.SaveChangesAsync(ct);
        }

        // Wer zurückholt, soll erfahren, dass das Dokument über seine Einträge weiter im Archiv liegt.
        return !request.Archived && await db.Documents.Where(d => d.Id == id).AnyAsync(Infrastructure.Documents.DocumentArchive.IsArchived(db), ct)
            ? ApiProblems.Of(DocumentErrors.ArchivedByEntry)
            : TypedResults.Ok(await ToDtoAsync(document, caller, access, db, ct));
    }

    /// <summary>Archiv oder Papierkorb (259), eingegrenzt wie die Liste, aus der man wechselt.</summary>
    private static async Task<IResult> ShelfAsync(string view, string? q, int? area, int? taxYear, string? kind, string? taxCategory, Guid? objectId,
        ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var trash = view == ListViews.Trash;
        var filter = new ShelfFilter(q, area, taxYear, kind, taxCategory, objectId);
        return TypedResults.Ok(await Infrastructure.Documents.DocumentArchive.ShelfAsync(db, access, caller, trash, filter, ct));
    }

    /// <param name="FileName">Name der Datei; er entscheidet über die Endung, den Rest bestimmt das Format (299).</param>
    internal sealed record Upload(string FileName, string ContentType, string Hash, long Size, IResult? Problem)
    {
        /// <summary>Name vom Hochladen; bei Bearbeitetem der der bisherigen Version, null bei in myDocs Erzeugtem.</summary>
        public string? OriginalName { get; init; } = FileName;
    }

    /// <summary>Liest die erste Datei aus dem Multipart-Body und verschlüsselt sie beim Lesen (kein Klartext auf der Platte).</summary>
    internal static async Task<Upload> ReadFileAsync(HttpRequest request, BlobStore blobs, MyDocsOptions options, CancellationToken ct)
    {
        var none = new Upload(string.Empty, string.Empty, string.Empty, 0, ApiProblems.Of(DocumentErrors.NoFile));
        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var type) || HeaderUtilities.RemoveQuotes(type.Boundary).Value is not { Length: > 0 } boundary)
        {
            return none;
        }

        var reader = new MultipartReader(boundary, request.Body);
        while (await NextSectionAsync(reader, ct) is { } section)
        {
            if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var disposition) || !disposition.IsFileDisposition())
            {
                continue;
            }

            var fileName = CleanFileName(HeaderUtilities.RemoveQuotes(disposition.FileNameStar.HasValue ? disposition.FileNameStar : disposition.FileName).Value);
            var contentType = string.IsNullOrWhiteSpace(section.ContentType) ? "application/octet-stream" : section.ContentType.Split(';')[0].Trim().ToLowerInvariant();
            try
            {
                var (hash, size) = await blobs.StoreAsync(section.Body, options.MaxFileSizeMegabytes * 1024L * 1024L, ct);
                return new Upload(fileName, contentType, hash, size, null);
            }
            catch (FileTooLargeException)
            {
                return none with { Problem = ApiProblems.Of(DocumentErrors.TooLarge, StatusCodes.Status413PayloadTooLarge) };
            }
        }

        return none;
    }

    /// <summary>Nächster Abschnitt; ein leerer oder abgebrochener Multipart-Body heißt: keine (weitere) Datei.</summary>
    internal static async Task<MultipartSection?> NextSectionAsync(MultipartReader reader, CancellationToken ct)
    {
        try
        {
            return await reader.ReadNextSectionAsync(ct);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException)
        {
            return null;
        }
    }

    private static string CleanFileName(string? name)
    {
        var file = Path.GetFileName(name ?? string.Empty).Trim();
        file = new string([.. file.Where(c => !char.IsControl(c) && c is not ('"' or '\\' or '/'))]);
        return string.IsNullOrWhiteSpace(file) ? "Dokument" : file[..Math.Min(file.Length, 255)];
    }

    internal static string TitleFrom(string fileName)
    {
        var title = Path.GetFileNameWithoutExtension(fileName).Replace('_', ' ').Trim();
        return string.IsNullOrWhiteSpace(title) ? fileName : title[..Math.Min(title.Length, 200)];
    }

    internal static DocumentVersion Version(Guid documentId, int number, Upload upload, Guid user, DateTimeOffset at) => new()
    {
        Id = Guid.CreateVersion7(),
        DocumentId = documentId,
        Number = number,
        BlobHash = upload.Hash,
        FileName = upload.FileName,
        OriginalName = upload.OriginalName,
        ContentType = upload.ContentType,
        Size = upload.Size,
        CreatedAt = at,
        CreatedBy = user,
        // Neues und Hochgeladenes beginnt als Entwurf (310).
        IsDraft = ReleaseRules.Applies(upload.FileName),
    };

    /// <summary>Sichtbare Objekte einschließlich Papierkorb: Dokumente bleiben über ein gelöschtes Objekt erreichbar.</summary>
    private static IQueryable<DocObject> VisibleObjects(ObjectAccess access, Caller caller) =>
        access.Visible(caller).Concat(access.Visible(caller, deleted: true));

    /// <summary>Sichtbar über einen seiner Einträge oder im eigenen Posteingang (142).</summary>
    internal static async Task<Document?> FindVisibleAsync(Guid id, Caller caller, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var visible = VisibleObjects(access, caller).Select(o => o.Id);
        var linked = await db.Documents.FirstOrDefaultAsync(d => d.Id == id && db.DocumentObjects.Any(l => l.DocumentId == d.Id && visible.Contains(l.ObjectId)), ct);
        return linked ?? await db.Documents.Where(InboxAccess.VisibleTo(caller)).FirstOrDefaultAsync(d => d.Id == id, ct);
    }

    internal static async Task<bool> CanEditAsync(Guid documentId, Caller caller, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        if (await db.Documents.AsNoTracking().FirstOrDefaultAsync(d => d.Id == documentId && d.InInbox, ct) is { } inbox)
        {
            return InboxAccess.CanSee(caller, inbox);
        }

        var objectIds = db.DocumentObjects.Where(l => l.DocumentId == documentId).Select(l => l.ObjectId);
        foreach (var item in await access.Visible(caller).Where(o => objectIds.Contains(o.Id)).ToListAsync(ct))
        {
            if (await access.CanEditAsync(caller, item, ct))
            {
                return true;
            }
        }

        return false;
    }

    internal static async Task<DocumentDto> ToDtoAsync(Document document, Caller caller, ObjectAccess access, MyDocsDbContext db, CancellationToken ct,
        Guid? entryId = null, FileNaming? naming = null)
    {
        var rows = await (from v in db.DocumentVersions
                          join u in db.Users on v.CreatedBy equals u.Id into users
                          from user in users.DefaultIfEmpty()
                          join r in db.Users on v.ReleasedBy equals (Guid?)r.Id into releasers
                          from releaser in releasers.DefaultIfEmpty()
                          where v.DocumentId == document.Id
                          orderby v.Number descending
                          select new { Version = v, ReleasedByName = releaser != null ? releaser.DisplayName : null, v.Number, v.FileName, v.ContentType, v.Size, v.CreatedAt, v.BlobHash, v.Note, Name = user != null ? user.DisplayName : "?" }).ToListAsync(ct);
        var hashes = rows.Select(r => r.BlobHash).Distinct().ToList();
        var states = await db.ProcessingJobs.Where(j => hashes.Contains(j.SourceHash)).ToDictionaryAsync(j => j.SourceHash, j => j.State, ct);
        var derived = (await db.BlobDerivatives.Where(d => hashes.Contains(d.SourceHash)).Select(d => new { d.SourceHash, d.Kind }).ToListAsync(ct))
            .Select(d => (d.SourceHash, d.Kind)).ToHashSet();
        naming ??= await FileNaming.LoadAsync(db, ct);
        var entry = await FileNaming.EntryAsync(db, access, caller, document.Id, entryId, ct);
        var versions = rows.Select(r => new DocumentVersionDto(r.Number, r.FileName, r.ContentType, r.Size, r.CreatedAt, r.Name)
        {
            Processing = states.GetValueOrDefault(r.BlobHash, ProcessingStates.Done),
            PreviewType = derived.Contains((r.BlobHash, DerivativeKinds.Pdf)) ? "application/pdf" : Previews.InlineTypes.Contains(r.ContentType) ? r.ContentType : null,
            HasThumbnail = derived.Contains((r.BlobHash, DerivativeKinds.Thumbnail)),
            Note = r.Note,
            OriginalName = r.Version.OriginalName,
            Status = ReleaseRules.StateOf(r.FileName, r.Version.IsDraft),
            Revision = r.Version.Revision,
            ReleasedAt = r.Version.ReleasedAt,
            ReleasedByName = r.ReleasedByName,
            DownloadName = naming.Download(document, r.Version, rows[0].Number, entry),
        }).ToList();
        var visible = VisibleObjects(access, caller).Select(o => o.Id);
        var objects = await db.DocumentObjects.Where(l => l.DocumentId == document.Id && visible.Contains(l.ObjectId)).Select(l => l.ObjectId).ToListAsync(ct);
        var linked = await db.Objects.Where(o => db.DocumentObjects.Any(l => l.DocumentId == document.Id && l.ObjectId == o.Id)).ToListAsync(ct);
        var retainUntil = Infrastructure.Documents.Retention.Until(document, linked, await DocumentSettingsStore.KindsAsync(db, ct));
        var lockedBy = IsLocked(document, access.Now) ? await db.Users.Where(u => u.Id == document.LockedBy).Select(u => u.DisplayName).FirstOrDefaultAsync(ct) ?? "?" : null;
        return new DocumentDto(document.Id, document.Title, document.DocumentDate, document.Note, versions, objects,
            !document.IsDeleted && await CanEditAsync(document.Id, caller, access, db, ct), document.UpdatedAt, document.DeletedAt)
        {
            Number = DocumentNumbers.Format(document.Number),
            Kind = document.Kind,
            HasMacros = document.HasMacros,
            LockedByName = lockedBy,
            LockedAt = lockedBy is null ? null : document.LockedAt,
            LockedByMe = lockedBy is not null && document.LockedBy == caller.UserId,
            LockKind = lockedBy is null ? null : document.LockKind ?? LockKinds.Checkout,
            EditMode = EditModeOf(rows.Count > 0 ? rows[0].FileName : null),
            ToMyLife = document.ToMyLife,
            Archived = Infrastructure.Documents.DocumentArchive.IsArchived(document, linked),
            ArchivedManually = document.ArchivedAt is not null,
            RetainUntil = retainUntil,
            RetentionManual = document.RetainUntil is not null,
            TaxYear = document.TaxYear,
            TaxCategory = document.TaxCategory,
            TaxSuggestion = Infrastructure.Documents.TaxSuggestions.Visible(document),
            Reminder = await ReminderEndpoints.ToDtoAsync(document, db, ct),
            Objects = [.. linked.Where(o => objects.Contains(o.Id)).OrderBy(o => o.Title, StringComparer.CurrentCultureIgnoreCase)
                .Select(o => new DocumentObjectRefDto(o.Id, o.Title, o.TypeKey))],
        };
    }

    /// <summary>Wie ein Dokument bearbeitet wird (185): nach der Endung der aktuellen Version.</summary>
    internal static string? EditModeOf(string? fileName) => fileName is null ? null : MyDocs.Shared.Templates.FileFormats.ExtensionOf(fileName) switch
    {
        "md" => MyDocs.Shared.Templates.EditModes.Chapters,
        "txt" => MyDocs.Shared.Templates.EditModes.Text,
        _ => MyDocs.Shared.Templates.EditModes.Checkout,
    };

    /// <summary>Gesperrt durch einen Check-out, dessen Frist noch läuft (156).</summary>
    internal static bool IsLocked(Document document, DateTimeOffset now) => document.LockedBy is not null && document.LockExpiresAt > now;

    /// <summary>Eigentümer eines privaten Objekts, zu dem das Dokument gehört; er sieht die Einträge im Protokoll.</summary>
    internal static Task<Guid?> OwnerAsync(MyDocsDbContext db, Guid documentId, CancellationToken ct) =>
        (from l in db.DocumentObjects
         join o in db.Objects on l.ObjectId equals o.Id
         where l.DocumentId == documentId && o.OwnerPersonId != null
         select o.OwnerPersonId).FirstOrDefaultAsync(ct);

    private static IResult NotFound() => ApiProblems.Of(DocumentErrors.NotFound, StatusCodes.Status404NotFound);

    private static IResult Forbidden() => ApiProblems.Of(DocumentErrors.Forbidden, StatusCodes.Status403Forbidden);
}
