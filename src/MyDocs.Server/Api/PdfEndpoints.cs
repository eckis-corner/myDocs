using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Files;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Server.Infrastructure.Pdf;
using MyDocs.Server.Infrastructure.Processing;
using MyDocs.Server.Infrastructure.Search;
using MyDocs.Server.Infrastructure.Templates;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Markdown;
using MyDocs.Shared.Templates;

namespace MyDocs.Server.Api;

/// <summary>
/// PDF der Kapiteldokumente (197–200): Vorschau des Arbeitsstands mit „Entwurf“, PDF und Word zum Herunterladen, PDF
/// als eigenes Dokument, neu erzeugen mit aktueller Vorlage; Grundeinstellungen und Einstellungen der Layoutvorlagen.
/// </summary>
internal static class PdfEndpoints
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static IEndpointRouteBuilder MapPdfEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/documents/{id:guid}").RequireAuthorization();
        group.MapGet("/chapters/preview", DraftPreviewAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapPost("/chapters/preview", CreateDraftPreviewAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapGet("/chapters/preview/{token:guid}", StoredDraftPreviewAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapGet("/pdf", PdfAsync);
        group.MapGet("/docx", DocxAsync);
        group.MapPost("/pdf/refresh", RefreshAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapPost("/pdf/freeze", FreezeAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);

        app.MapGet("/api/admin/pdf", async (RenditionService renditions, CancellationToken ct) => TypedResults.Ok(await renditions.DefaultsAsync(ct)))
            .RequireAuthorization(Roles.Admin);
        app.MapPut("/api/admin/pdf", SaveDefaultsAsync).RequireAuthorization(Roles.Admin);
        app.MapPut("/api/templates/{id:guid}/pdf-settings", TemplateSettingsAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        app.MapGet("/api/templates/{id:guid}/probe", ProbeAsync).RequireAuthorization();
        return app;
    }

    /// <summary>Vorschau des Arbeitsstands (199): nur für den, der bearbeitet; mit Wasserzeichen „Entwurf“, nicht gespeichert.</summary>
    private static async Task<IResult> DraftPreviewAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, RenditionService renditions,
        HttpResponse response, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var (error, pdf, fileName) = await RenderDraftAsync(id, caller, access, db, renditions, ct);
        if (error is not null)
        {
            return error;
        }

        // Im Vorschaudialog der eigenen Seite anzeigbar, wie die Vorschau der Dokumente.
        SecurityHeadersMiddleware.AllowSameOriginFraming(response.HttpContext);
        return File(response, pdf!, "application/pdf", fileName, inline: true);
    }

    /// <summary>
    /// Entwurfs-PDF erzeugen und kurz ablegen (<see cref="DraftPreviews"/>): Fehler kommen als Problem zurück, das PDF
    /// lädt der Vorschaudialog danach über <see cref="StoredDraftPreviewAsync"/>.
    /// </summary>
    private static async Task<IResult> CreateDraftPreviewAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, RenditionService renditions,
        DraftPreviews previews, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var (error, pdf, fileName) = await RenderDraftAsync(id, caller, access, db, renditions, ct);
        return error ?? TypedResults.Ok(new DraftPreviewDto(previews.Add(id, caller.UserId, pdf!, fileName)));
    }

    /// <summary>Abgelegtes Entwurfs-PDF: im Rahmen der eigenen Seite oder mit <c>download=true</c> als Datei.</summary>
    private static async Task<IResult> StoredDraftPreviewAsync(Guid id, Guid token, bool? download, ClaimsPrincipal principal, ObjectAccess access,
        DraftPreviews previews, HttpResponse response, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (previews.Find(token, id, caller.UserId) is not { } preview)
        {
            return NotFound();
        }

        var inline = download != true;
        if (inline)
        {
            SecurityHeadersMiddleware.AllowSameOriginFraming(response.HttpContext);
        }

        return File(response, preview.Pdf, inline ? "application/pdf" : "application/octet-stream", preview.FileName, inline);
    }

    /// <summary>Arbeitsstand als PDF mit „Entwurf“; nur für den, der das Dokument im Editor gesperrt hat.</summary>
    private static async Task<(IResult? Error, byte[]? Pdf, string FileName)> RenderDraftAsync(Guid id, Caller caller, ObjectAccess access, MyDocsDbContext db,
        RenditionService renditions, CancellationToken ct)
    {
        if (await DocumentEndpoints.FindVisibleAsync(id, caller, access, db, ct) is not { IsDeleted: false } document)
        {
            return (NotFound(), null, string.Empty);
        }

        if (document.LockedBy != caller.UserId || document.LockKind != LockKinds.Editor || !DocumentEndpoints.IsLocked(document, access.Now)
            || await db.DocumentDrafts.AsNoTracking().FirstOrDefaultAsync(d => d.DocumentId == id, ct) is not { } draft)
        {
            return (ApiProblems.Of(ChapterErrors.NotLocked, StatusCodes.Status409Conflict), null, string.Empty);
        }

        var chapters = await db.DocumentChapters.AsNoTracking().Where(c => c.DocumentId == id).OrderBy(c => c.SortOrder)
            .Select(c => new ChapterDto(c.Key, c.Title, c.Level, c.Body)).ToListAsync(ct);
        var front = JsonSerializer.Deserialize<ChapterFrontDto>(draft.Front, Json) ?? new ChapterFrontDto();
        var name = await db.Users.Where(u => u.Id == caller.UserId).Select(u => u.DisplayName).FirstAsync(ct);
        var file = new ChapterFile(draft.Title, front, chapters);
        var info = new VersionInfo(draft.BaseVersion, DateOnly.FromDateTime(access.Now.UtcDateTime), name);
        var docx = await renditions.BuildAsync(id, file, info, watermark: true, currentLayout: true, ct);
        try
        {
            var pdf = await renditions.PdfAsync(docx.Docx, async stream =>
            {
                var buffer = new MemoryStream();
                await stream.CopyToAsync(buffer, ct);
                return buffer.ToArray();
            }, ct);
            var naming = await Infrastructure.Documents.FileNaming.LoadAsync(db, ct);
            return (null, pdf, naming.Draft(document, draft.Title, await Infrastructure.Documents.FileNaming.EntryAsync(db, access, caller, id, null, ct)));
        }
        catch (Exception exception) when (exception is WorkerUnavailableException or WorkerRejectedException)
        {
            return (ApiProblems.Of(TemplateErrors.WorkerUnavailable, StatusCodes.Status503ServiceUnavailable), null, string.Empty);
        }
    }

    /// <summary>„Als PDF herunterladen“ (198): das PDF der aktuellen Fassung.</summary>
    private static async Task<IResult> PdfAsync(Guid id, Guid? entry, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, BlobStore blobs, DraftStamp stamp,
        AuditLog audit, HttpResponse response, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await DocumentEndpoints.FindVisibleAsync(id, caller, access, db, ct) is not { IsDeleted: false } document
            || await ChapterEndpoints.CurrentAsync(db, id, ct) is not { } version)
        {
            return NotFound();
        }

        if (await db.BlobDerivatives.AsNoTracking().FirstOrDefaultAsync(d => d.SourceHash == version.BlobHash && d.Kind == DerivativeKinds.Pdf, ct) is not { } stored)
        {
            return ApiProblems.Of(DocumentErrors.NotFound, StatusCodes.Status404NotFound);
        }

        // Nicht freigegeben: nur mit dem Stempel „ENTWURF“ (311).
        var pdf = version.IsDraft ? await stamp.ForAsync(stored, ct) : stored;
        if (pdf is null)
        {
            return ApiProblems.Of(DocumentErrors.StampFailed, StatusCodes.Status503ServiceUnavailable);
        }

        await audit.WriteAsync(AuditActions.DocumentDownloaded, caller.UserId, await DocumentEndpoints.OwnerAsync(db, id, ct), documentId: id, title: document.Title,
            details: $"{version.Number}: PDF", ct: ct);
        var disposition = new ContentDispositionHeaderValue("attachment");
        disposition.SetHttpFileName(await DocumentEndpoints.DownloadNameAsync(document, version, caller, access, db, entry, "pdf", ct));
        response.Headers.ContentDisposition = disposition.ToString();
        response.Headers.CacheControl = "private, no-store";
        response.ContentLength = pdf.Size;
        return TypedResults.Stream(output => blobs.CopyToAsync(pdf.BlobHash, output, response.HttpContext.RequestAborted), "application/pdf");
    }

    /// <summary>„Als Word herunterladen“ (197): dasselbe DOCX, aus dem das PDF entsteht.</summary>
    private static async Task<IResult> DocxAsync(Guid id, Guid? entry, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, BlobStore blobs, RenditionService renditions,
        AuditLog audit, HttpResponse response, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await DocumentEndpoints.FindVisibleAsync(id, caller, access, db, ct) is not { IsDeleted: false } document
            || await ChapterEndpoints.CurrentAsync(db, id, ct) is not { } version || DocumentEndpoints.EditModeOf(version.FileName) != EditModes.Chapters)
        {
            return NotFound();
        }

        var file = await ChapterEndpoints.ReadAsync(blobs, version, document.Title, ct);
        var docx = await renditions.BuildAsync(id, file, await renditions.VersionInfoAsync(version, ct), watermark: version.IsDraft, document.RenderCurrentLayout, ct);
        await audit.WriteAsync(AuditActions.DocumentDownloaded, caller.UserId, await DocumentEndpoints.OwnerAsync(db, id, ct), documentId: id, title: document.Title,
            details: $"{version.Number}: Word", ct: ct);
        return File(response, docx.Docx, "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            await DocumentEndpoints.DownloadNameAsync(document, version, caller, access, db, entry, "docx", ct), inline: false);
    }

    /// <summary>„PDF mit aktueller Vorlage neu erzeugen“ (189): die gemerkte Version der Layoutvorlage gilt dann nicht mehr.</summary>
    private static async Task<IResult> RefreshAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, ProcessingSignal signal, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await DocumentEndpoints.FindVisibleAsync(id, caller, access, db, ct) is not { IsDeleted: false } document || !await DocumentEndpoints.CanEditAsync(id, caller, access, db, ct)
            || await ChapterEndpoints.CurrentAsync(db, id, ct) is not { } version || DocumentEndpoints.EditModeOf(version.FileName) != EditModes.Chapters)
        {
            return NotFound();
        }

        document.RenderCurrentLayout = true;
        if (await db.ProcessingJobs.FirstOrDefaultAsync(j => j.SourceHash == version.BlobHash, ct) is { } job)
        {
            job.State = ProcessingStates.Pending;
            job.Attempts = 0;
            job.Error = null;
            job.NextAttemptAt = access.Now;
        }

        await db.SaveChangesAsync(ct);
        signal.Notify();
        return TypedResults.Accepted((string?)null);
    }

    /// <summary>„PDF als eigenes Dokument ablegen“ (198): ein festes PDF an denselben Einträgen, das sich nie mehr ändert.</summary>
    private static async Task<IResult> FreezeAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, BlobStore blobs, ProcessingScheduler processing,
        AuditLog audit, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await DocumentEndpoints.FindVisibleAsync(id, caller, access, db, ct) is not { IsDeleted: false } document || !await DocumentEndpoints.CanEditAsync(id, caller, access, db, ct)
            || await ChapterEndpoints.CurrentAsync(db, id, ct) is not { } version)
        {
            return NotFound();
        }

        // Ein festes PDF gibt es nur von einer freigegebenen Fassung (311).
        if (version.IsDraft)
        {
            return ApiProblems.Of(DocumentErrors.NotReleased, StatusCodes.Status409Conflict);
        }

        if (await db.BlobDerivatives.AsNoTracking().FirstOrDefaultAsync(d => d.SourceHash == version.BlobHash && d.Kind == DerivativeKinds.Pdf, ct) is not { } pdf)
        {
            return ApiProblems.Of(DocumentErrors.NotFound, StatusCodes.Status404NotFound);
        }

        using var buffer = new MemoryStream();
        await blobs.CopyToAsync(pdf.BlobHash, buffer, ct);
        buffer.Position = 0;
        var (hash, size) = await blobs.StoreAsync(buffer, long.MaxValue, ct);
        var now = access.Now;
        var title = $"{document.Title} (PDF, Fassung {version.Number.ToString(CultureInfo.InvariantCulture)})";
        var copy = new Document
        {
            Id = Guid.CreateVersion7(),
            Title = title.Length > 200 ? title[..200] : title,
            Kind = document.Kind,
            DocumentDate = DateOnly.FromDateTime(now.UtcDateTime),
            CreatedAt = now,
            CreatedBy = caller.UserId,
            UpdatedAt = now,
            Source = DocumentSources.Template,
            SourceDetail = document.Title,
            InInbox = document.InInbox,
            InboxPersonId = document.InboxPersonId,
        };
        db.Documents.Add(copy);
        var links = await db.DocumentObjects.Where(l => l.DocumentId == id).Select(l => l.ObjectId).ToListAsync(ct);
        db.DocumentObjects.AddRange(links.Select(o => new DocumentObject { DocumentId = copy.Id, ObjectId = o }));
        var fileName = $"{TemplateEndpoints.SafeFileName(document.Title)}.pdf";
        db.DocumentVersions.Add(DocumentEndpoints.Version(copy.Id, 1, new DocumentEndpoints.Upload(fileName, "application/pdf", hash, size, null) { OriginalName = null }, caller.UserId, now));
        await processing.EnqueueAsync(hash, fileName, ct);
        copy.ContentText = await processing.TextAsync(hash, ct) ?? document.ContentText;
        await SearchIndex.UpdateAsync(db, copy, ct);
        audit.Add(AuditActions.DocumentCreated, caller.UserId, await DocumentEndpoints.OwnerAsync(db, id, ct), documentId: copy.Id, title: copy.Title, details: $"PDF aus Fassung {version.Number}");
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await DocumentEndpoints.ToDtoAsync(copy, caller, access, db, ct));
    }

    private static async Task<IResult> SaveDefaultsAsync(PdfDefaultsDto request, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, AuditLog audit,
        TimeProvider time, CancellationToken ct)
    {
        if (request.DefaultLayoutId is { } layoutId && !await db.Templates.AnyAsync(t => t.Id == layoutId && t.Kind == TemplateKinds.Layout && !t.IsDeleted && t.OwnerPersonId == null, ct))
        {
            return ApiProblems.Of(TemplateErrors.InvalidLayout);
        }

        var saved = request with { Settings = Clean(request.Settings) };
        await DocumentSettingsStore.WriteAsync(db, RenditionService.DefaultsKey, saved, time.GetUtcNow(), ct);
        await audit.WriteAsync(AuditActions.SettingsChanged, (await access.CallerAsync(principal, ct)).UserId, details: "PDF", ct: ct);
        return TypedResults.Ok(saved);
    }

    private static async Task<IResult> TemplateSettingsAsync(Guid id, PdfSettingsDto request, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db,
        TimeProvider time, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await TemplateAccess.Visible(db, caller).FirstOrDefaultAsync(t => t.Id == id && t.Kind == TemplateKinds.Layout, ct) is not { } template)
        {
            return ApiProblems.Of(TemplateErrors.NotFound, StatusCodes.Status404NotFound);
        }

        if (!TemplateAccess.CanEdit(template, caller))
        {
            return ApiProblems.Of(TemplateErrors.Forbidden, StatusCodes.Status403Forbidden);
        }

        var settings = Clean(request);
        var json = settings.IsEmpty ? null : JsonSerializer.Serialize(settings, Json);
        template.Customized |= template.BuiltInKey is not null && (json ?? template.PdfSettings) is not null;
        template.PdfSettings = json;
        template.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(settings);
    }

    /// <summary>Probe-PDF der Prüfung einer Layoutvorlage (223).</summary>
    private static async Task<IResult> ProbeAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, BlobStore blobs, HttpResponse response, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await TemplateAccess.Visible(db, caller).FirstOrDefaultAsync(t => t.Id == id, ct) is not { } template
            || await TemplateEndpoints.CurrentAsync(db, id, ct) is not { } version
            || LayoutCheck.Deserialize(version.Check)?.ProbeHash is not { } hash
            || await db.Blobs.AsNoTracking().FirstOrDefaultAsync(b => b.Hash == hash, ct) is not { } blob)
        {
            return ApiProblems.Of(TemplateErrors.NotFound, StatusCodes.Status404NotFound);
        }

        var disposition = new ContentDispositionHeaderValue("inline");
        disposition.SetHttpFileName($"{TemplateEndpoints.SafeFileName(template.Name)} (Probe).pdf");
        response.Headers.ContentDisposition = disposition.ToString();
        response.Headers.CacheControl = "private, no-store";
        response.ContentLength = blob.Size;
        SecurityHeadersMiddleware.AllowSameOriginFraming(response.HttpContext);
        return TypedResults.Stream(output => blobs.CopyToAsync(hash, output, response.HttpContext.RequestAborted), "application/pdf");
    }

    private static PdfSettingsDto Clean(PdfSettingsDto settings) => settings with { TocDepth = settings.TocDepth is { } depth ? Math.Clamp(depth, 0, PdfSettingsDto.MaxTocDepth) : null };

    private static Microsoft.AspNetCore.Http.HttpResults.FileContentHttpResult File(HttpResponse response, byte[] content, string contentType, string fileName, bool inline)
    {
        var disposition = new ContentDispositionHeaderValue(inline ? "inline" : "attachment");
        disposition.SetHttpFileName(fileName);
        response.Headers.ContentDisposition = disposition.ToString();
        response.Headers.CacheControl = "private, no-store";
        return TypedResults.Bytes(content, contentType);
    }

    private static IResult NotFound() => ApiProblems.Of(DocumentErrors.NotFound, StatusCodes.Status404NotFound);
}
