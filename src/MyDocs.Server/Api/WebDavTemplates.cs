using System.Globalization;
using System.Security.Claims;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Files;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Server.Infrastructure.Processing;
using MyDocs.Server.Infrastructure.Settings;
using MyDocs.Server.Infrastructure.Templates;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Templates;

namespace MyDocs.Server.Api;

/// <summary>
/// Vorlagen in Office und LibreOffice bearbeiten (264), über dieselben Adressen wie Dokumente (252). Vorlagen haben keine
/// Sperre: Jede Speicherung ist eine neue Version, eine frühere lässt sich wiederherstellen.
/// </summary>
internal static partial class WebDavEndpoints
{
    private static async Task<IResult> StartTemplateAsync(Guid id, HttpRequest request, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db,
        SettingsStore settings, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await TemplateAccess.Visible(db, caller).FirstOrDefaultAsync(t => t.Id == id, ct) is not { } template
            || await TemplateEndpoints.CurrentAsync(db, id, ct) is not { } current)
        {
            return ApiProblems.Of(TemplateErrors.NotFound, StatusCodes.Status404NotFound);
        }

        if (!TemplateAccess.CanEdit(template, caller))
        {
            return ApiProblems.Of(TemplateErrors.Forbidden, StatusCodes.Status403Forbidden);
        }

        if (!WebDavApps.Supports(current.FileName))
        {
            return ApiProblems.Of(TemplateErrors.NotEditable);
        }

        var now = access.Now;
        await db.WebDavSessions.Where(s => s.TemplateId == id && s.UserId == caller.UserId).ExecuteDeleteAsync(ct);
        var token = NewToken();
        var session = new WebDavSession
        {
            Id = Guid.CreateVersion7(),
            TokenHash = Hash(token),
            TemplateId = id,
            UserId = caller.UserId,
            Version = current.Number,
            CreatedAt = now,
            ExpiresAt = now + CheckoutRules.LockLifetime,
        };
        db.WebDavSessions.Add(session);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await LinkAsync(token, current.FileName, session, request, settings, ct));
    }

    private static async Task HandleTemplateAsync(Guid id, WebDavSession session, string token, string fileName, Caller caller, HttpContext context, MyDocsDbContext db,
        BlobStore blobs, IDocumentWorker worker, AuditLog audit, MyDocsOptions options, DateTimeOffset now)
    {
        var ct = context.RequestAborted;
        var request = context.Request;
        var response = context.Response;
        if (await TemplateAccess.Visible(db, caller).FirstOrDefaultAsync(t => t.Id == id, ct) is not { } template
            || await TemplateEndpoints.CurrentAsync(db, id, ct) is not { } current)
        {
            response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        session.ExpiresAt = now + CheckoutRules.LockLifetime;
        var isFolder = fileName.Length == 0;
        if (!isFolder && !string.Equals(fileName, current.FileName, StringComparison.OrdinalIgnoreCase))
        {
            await db.SaveChangesAsync(ct);
            response.StatusCode = HttpMethods.IsPut(request.Method) || request.Method == "MKCOL" ? StatusCodes.Status403Forbidden : StatusCodes.Status404NotFound;
            return;
        }

        // Für die Antworten gilt die Vorlage wie ein Dokument mit einer Version.
        var file = new DocumentVersion
        {
            DocumentId = template.Id, Number = current.Number, FileName = current.FileName, Size = current.Size, CreatedAt = current.CreatedAt,
            ContentType = FileFormats.Find(template.Format)?.ContentType ?? "application/octet-stream",
        };
        switch (request.Method.ToUpperInvariant())
        {
            case "OPTIONS":
                response.Headers.Allow = "OPTIONS, GET, HEAD, PUT, PROPFIND, PROPPATCH, LOCK, UNLOCK";
                response.StatusCode = StatusCodes.Status200OK;
                break;
            case "GET" or "HEAD" when !isFolder:
                response.StatusCode = StatusCodes.Status200OK;
                response.ContentType = file.ContentType;
                response.ContentLength = file.Size;
                response.Headers.ETag = ETag(file);
                response.Headers.LastModified = file.CreatedAt.ToString("R", CultureInfo.InvariantCulture);
                if (HttpMethods.IsGet(request.Method))
                {
                    await db.SaveChangesAsync(ct);
                    await blobs.CopyToAsync(current.BlobHash, response.Body, ct);
                    return;
                }

                break;
            case "PROPFIND":
                var document = new Document { Id = template.Id, Title = template.Name, CreatedAt = template.CreatedAt, UpdatedAt = template.UpdatedAt };
                await WriteXmlAsync(response, StatusCodes.Status207MultiStatus, PropFind(request, token, document, file, isFolder, caller.UserId, session));
                break;
            case "PROPPATCH":
                await WriteXmlAsync(response, StatusCodes.Status207MultiStatus, await PropPatchAsync(request, ct));
                break;
            case "LOCK" when !isFolder:
                response.Headers["Lock-Token"] = $"<opaquelocktoken:{session.Id}>";
                await WriteXmlAsync(response, StatusCodes.Status200OK, new XElement(Dav + "prop", LockDiscovery(session)));
                break;
            case "UNLOCK" when !isFolder:
                response.StatusCode = StatusCodes.Status204NoContent;
                break;
            case "PUT" when !isFolder:
                response.StatusCode = TemplateAccess.CanEdit(template, caller)
                    ? await SaveTemplateAsync(request, session, template, current, file.ContentType, caller, db, blobs, worker, audit, options, now, ct)
                    : StatusCodes.Status403Forbidden;
                break;
            default:
                response.StatusCode = StatusCodes.Status403Forbidden;
                break;
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task<int> SaveTemplateAsync(HttpRequest request, WebDavSession session, DocTemplate template, DocTemplateVersion current, string contentType, Caller caller,
        MyDocsDbContext db, BlobStore blobs, IDocumentWorker worker, AuditLog audit, MyDocsOptions options, DateTimeOffset now, CancellationToken ct)
    {
        string hash;
        long size;
        try
        {
            (hash, size) = await blobs.StoreAsync(request.Body, options.MaxFileSizeMegabytes * 1024L * 1024L, ct);
        }
        catch (FileTooLargeException)
        {
            return StatusCodes.Status413PayloadTooLarge;
        }

        var upload = new DocumentEndpoints.Upload(current.FileName, contentType, hash, size, null);
        if (size == 0 || hash == current.BlobHash)
        {
            await TemplateEndpoints.DiscardAsync(db, blobs, hash, ct);
            return StatusCodes.Status204NoContent;
        }

        // Dieselben Regeln wie beim Hochladen, vor allem keine Makros (189).
        var (_, problem) = await TemplateEndpoints.CheckUploadAsync(upload, template.Kind, template.Format, await DocumentSettingsStore.FormatsAsync(db, ct), blobs, ct);
        if (problem is not null)
        {
            await TemplateEndpoints.DiscardAsync(db, blobs, hash, ct);
            return StatusCodes.Status403Forbidden;
        }

        session.Version = (await TemplateEndpoints.AppendAsync(template, upload, caller.UserId, db, blobs, worker, audit, now, ct)).Number;
        return StatusCodes.Status204NoContent;
    }
}
