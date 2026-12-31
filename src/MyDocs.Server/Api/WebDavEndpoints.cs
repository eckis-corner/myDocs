using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Documents;
using MyDocs.Server.Infrastructure.Files;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Server.Infrastructure.Processing;
using MyDocs.Server.Infrastructure.Search;
using MyDocs.Server.Infrastructure.Settings;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;

namespace MyDocs.Server.Api;

/// <summary>
/// Bearbeiten in Office und LibreOffice über WebDAV (17, 252). „In Word bearbeiten“ erzeugt eine Adresse
/// <c>/dav/{schlüssel}/{dateiname}</c> mit zufälligem Schlüssel für genau ein Dokument und eine Person und sperrt das
/// Dokument wie ein Check-out. Office meldet sich nicht an; der Schlüssel ist die Berechtigung, die Rechte der Person
/// werden trotzdem bei jeder Anfrage geprüft. Jede Speicherung ist eine neue Version. Der Schlüssel gilt 24 Stunden ab
/// der letzten Anfrage, Aufheben der Sperre beendet ihn. Nur das Nötigste von WebDAV: OPTIONS, PROPFIND, PROPPATCH,
/// GET, HEAD, PUT, LOCK und UNLOCK; Anlegen, Löschen, Verschieben und Kopieren lehnt der Server ab.
/// </summary>
internal static partial class WebDavEndpoints
{
    public const string Prefix = "/dav";
    private static readonly XNamespace Dav = "DAV:";

    public static IEndpointRouteBuilder MapWebDavEndpoints(this IEndpointRouteBuilder app, long maxRequestBytes)
    {
        app.MapPost("/api/documents/{id:guid}/webdav", StartAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        app.MapPost("/api/templates/{id:guid}/webdav", StartTemplateAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        // Office fragt vor dem Öffnen auch Server und übergeordnete Ordner, ob sie WebDAV können.
        app.MapMethods("/", ["OPTIONS"], Options).AllowAnonymous();
        app.MapMethods(Prefix, ["OPTIONS"], Options).AllowAnonymous();
        app.Map(Prefix + "/{token}/{**name}", HandleAsync).AllowAnonymous().DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(maxRequestBytes));
        return app;
    }

    private static void Options(HttpResponse response)
    {
        response.Headers["DAV"] = "1, 2";
        response.Headers["MS-Author-Via"] = "DAV";
        response.Headers.Allow = "OPTIONS, GET, HEAD, PUT, PROPFIND, PROPPATCH, LOCK, UNLOCK";
        response.StatusCode = StatusCodes.Status200OK;
    }

    /// <summary>Für das Protokoll der Anfragen: der Schlüssel erscheint nie im Log.</summary>
    public static string MaskPath(string path) =>
        path.StartsWith(Prefix + "/", StringComparison.OrdinalIgnoreCase) && path.IndexOf('/', Prefix.Length + 1) is var slash
            ? Prefix + "/…" + (slash > 0 ? path[slash..] : string.Empty)
            : path;

    private static async Task<IResult> StartAsync(Guid id, Guid? entry, HttpRequest request, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, AuditLog audit,
        SettingsStore settings, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await CheckoutEndpoints.EditableAsync(id, caller, access, db, ct) is not { } document)
        {
            return ApiProblems.Of(DocumentErrors.NotFound, StatusCodes.Status404NotFound);
        }

        var current = await db.DocumentVersions.Where(v => v.DocumentId == id).OrderByDescending(v => v.Number).FirstAsync(ct);
        if (!WebDavApps.Supports(current.FileName))
        {
            return ApiProblems.Of(DocumentErrors.WebDavType);
        }

        if (VersionWriter.IsReleased(current))
        {
            return ApiProblems.Of(DocumentErrors.Released, StatusCodes.Status409Conflict);
        }

        var now = access.Now;
        // Eine andere Sperre (auch der Check-out derselben Person im Desktop-Client) geht vor.
        if (DocumentEndpoints.IsLocked(document, now) && (document.LockedBy != caller.UserId || document.LockKind != LockKinds.WebDav))
        {
            return ApiProblems.Of(DocumentErrors.Locked, StatusCodes.Status409Conflict);
        }

        document.LockedAt = DocumentEndpoints.IsLocked(document, now) ? document.LockedAt : now;
        document.LockedBy = caller.UserId;
        document.LockExpiresAt = now + CheckoutRules.LockLifetime;
        document.LockKind = LockKinds.WebDav;
        await db.WebDavSessions.Where(s => s.DocumentId == id && s.UserId == caller.UserId).ExecuteDeleteAsync(ct);
        var token = NewToken();
        var session = new WebDavSession
        {
            Id = Guid.CreateVersion7(),
            TokenHash = Hash(token),
            DocumentId = id,
            FileName = await DocumentEndpoints.DownloadNameAsync(document, current, caller, access, db, entry, null, ct),
            UserId = caller.UserId,
            Version = current.Number,
            Revision = current.Revision,
            CreatedAt = now,
            ExpiresAt = now + CheckoutRules.LockLifetime,
        };
        db.WebDavSessions.Add(session);
        audit.Add(AuditActions.DocumentCheckedOut, caller.UserId, await DocumentEndpoints.OwnerAsync(db, id, ct), documentId: id, title: document.Title, details: "WebDAV");
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(await LinkAsync(token, session.FileName, session, request, settings, ct));
    }

    private static string NewToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static async Task<WebDavLinkDto> LinkAsync(string token, string fileName, WebDavSession session, HttpRequest request, SettingsStore settings, CancellationToken ct)
    {
        var origin = (await settings.GetAsync(ct)).PublicUrl is { Length: > 0 } publicUrl ? publicUrl.TrimEnd('/') : $"{request.Scheme}://{request.Host}{request.PathBase}";
        return new WebDavLinkDto($"{origin}{Prefix}/{token}/{Uri.EscapeDataString(fileName)}", fileName, session.ExpiresAt);
    }

    private static async Task HandleAsync(string token, string? name, HttpContext context, MyDocsDbContext db, UserManager<AppUser> users, ObjectAccess access,
        BlobStore blobs, VersionWriter writer, ProcessingScheduler processing, IDocumentWorker worker, AuditLog audit, IOptions<MyDocsOptions> options, TimeProvider time)
    {
        var ct = context.RequestAborted;
        var request = context.Request;
        var response = context.Response;
        // Fehler als WebDAV-Antwort, nicht als Seite der App.
        if (context.Features.Get<IStatusCodePagesFeature>() is { } pages)
        {
            pages.Enabled = false;
        }

        response.Headers["DAV"] = "1, 2";
        response.Headers["MS-Author-Via"] = "DAV";
        var now = time.GetUtcNow();
        var hash = Hash(token);
        var session = await db.WebDavSessions.SingleOrDefaultAsync(s => s.TokenHash == hash && s.ExpiresAt > now, ct);
        if (session is null)
        {
            response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        // Rechte wie im Browser: Konto aktiv, Mitglied, Dokument noch bearbeitbar.
        var user = await users.FindByIdAsync(session.UserId.ToString());
        if (user is null || await users.IsLockedOutAsync(user) || !await users.IsInRoleAsync(user, HouseholdRoles.Member))
        {
            response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        var personId = await db.Persons.Where(p => p.UserId == user.Id).Select(p => (Guid?)p.Id).FirstOrDefaultAsync(ct);
        var caller = new Caller(user.Id, personId, IsMember: true);
        if (session.TemplateId is { } templateId)
        {
            await HandleTemplateAsync(templateId, session, token, (name ?? string.Empty).Trim('/'), caller, context, db, blobs, worker, audit, options.Value, now);
            return;
        }

        if (await db.Documents.SingleOrDefaultAsync(d => d.Id == session.DocumentId, ct) is not { IsDeleted: false } document)
        {
            response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        if (!await DocumentEndpoints.CanEditAsync(document.Id, caller, access, db, ct))
        {
            response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        session.ExpiresAt = now + CheckoutRules.LockLifetime;
        var current = await db.DocumentVersions.Where(v => v.DocumentId == document.Id).OrderByDescending(v => v.Number).FirstAsync(ct);
        var fileName = (name ?? string.Empty).Trim('/');
        var isFolder = fileName.Length == 0;
        var sessionName = session.FileName ?? current.FileName;
        if (!isFolder && !string.Equals(fileName, sessionName, StringComparison.OrdinalIgnoreCase))
        {
            // Office fragt auch nach Hilfsdateien (desktop.ini, ~$…); die gibt es hier nicht.
            await db.SaveChangesAsync(ct);
            response.StatusCode = HttpMethods.IsPut(request.Method) || request.Method == "MKCOL" ? StatusCodes.Status403Forbidden : StatusCodes.Status404NotFound;
            return;
        }

        var lockedByOther = DocumentEndpoints.IsLocked(document, now) && document.LockedBy != user.Id;
        switch (request.Method.ToUpperInvariant())
        {
            case "OPTIONS":
                response.Headers.Allow = "OPTIONS, GET, HEAD, PUT, PROPFIND, PROPPATCH, LOCK, UNLOCK";
                response.StatusCode = StatusCodes.Status200OK;
                break;
            case "GET" or "HEAD" when !isFolder:
                response.StatusCode = StatusCodes.Status200OK;
                response.ContentType = current.ContentType;
                response.ContentLength = current.Size;
                response.Headers.ETag = ETag(current);
                response.Headers.LastModified = current.CreatedAt.ToString("R", CultureInfo.InvariantCulture);
                if (HttpMethods.IsGet(request.Method))
                {
                    await db.SaveChangesAsync(ct);
                    await blobs.CopyToAsync(current.BlobHash, response.Body, ct);
                    return;
                }

                break;
            case "PROPFIND":
                await WriteXmlAsync(response, StatusCodes.Status207MultiStatus, PropFind(request, token, document, current, isFolder, user.Id, session));
                break;
            case "PROPPATCH":
                await WriteXmlAsync(response, StatusCodes.Status207MultiStatus, await PropPatchAsync(request, ct));
                break;
            case "LOCK" when !isFolder:
                // Freigegeben (310): Office öffnet dann nur zum Lesen.
                if (lockedByOther || VersionWriter.IsReleased(current))
                {
                    response.StatusCode = StatusCodes.Status423Locked;
                    break;
                }

                document.LockedAt = DocumentEndpoints.IsLocked(document, now) ? document.LockedAt : now;
                document.LockedBy = user.Id;
                document.LockExpiresAt = now + CheckoutRules.LockLifetime;
                document.LockKind = LockKinds.WebDav;
                response.Headers["Lock-Token"] = $"<opaquelocktoken:{session.Id}>";
                await WriteXmlAsync(response, StatusCodes.Status200OK, new XElement(Dav + "prop", LockDiscovery(session)));
                break;
            case "UNLOCK" when !isFolder:
                if (document.LockedBy == user.Id && document.LockKind == LockKinds.WebDav)
                {
                    document.LockedBy = null;
                    document.LockedAt = null;
                    document.LockExpiresAt = null;
                    document.LockKind = null;
                    audit.Add(AuditActions.DocumentCheckedIn, user.Id, await DocumentEndpoints.OwnerAsync(db, document.Id, ct), documentId: document.Id, title: document.Title,
                        details: "WebDAV");
                }

                response.StatusCode = StatusCodes.Status204NoContent;
                break;
            case "PUT" when !isFolder:
                if (lockedByOther)
                {
                    response.StatusCode = StatusCodes.Status423Locked;
                    break;
                }

                await SaveAsync(context, session, document, current, user.Id, db, blobs, writer, processing, audit, options.Value, now, ct);
                return;
            default:
                // Anlegen, Löschen, Verschieben, Kopieren und alles andere: nicht über WebDAV.
                response.StatusCode = StatusCodes.Status403Forbidden;
                break;
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Eine Speicherung aus Office überschreibt den Entwurf wie beim Check-out (156, 310). Ist das Dokument inzwischen
    /// freigegeben oder hat jemand anderes gespeichert, entsteht ein Konfliktdokument (158), und weitere Speicherungen gehen dorthin.
    /// </summary>
    private static async Task SaveAsync(HttpContext context, WebDavSession session, Document document, DocumentVersion current, Guid userId, MyDocsDbContext db,
        BlobStore blobs, VersionWriter writer, ProcessingScheduler processing, AuditLog audit, MyDocsOptions options, DateTimeOffset now, CancellationToken ct)
    {
        string hash;
        long size;
        try
        {
            (hash, size) = await blobs.StoreAsync(context.Request.Body, options.MaxFileSizeMegabytes * 1024L * 1024L, ct);
        }
        catch (FileTooLargeException)
        {
            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            await db.SaveChangesAsync(ct);
            return;
        }

        var upload = new DocumentEndpoints.Upload(current.FileName, current.ContentType, hash, size, null) { OriginalName = current.OriginalName };
        if (size == 0 || hash == current.BlobHash)
        {
            // Leere Datei (manche Programme legen erst an) oder unverändert: keine neue Version.
            var unused = await blobs.ReleaseAsync(new Dictionary<string, int> { [hash] = 1 }, ct);
            await db.SaveChangesAsync(ct);
            foreach (var orphan in unused)
            {
                blobs.Delete(orphan);
            }

            context.Response.StatusCode = StatusCodes.Status204NoContent;
            return;
        }

        var owner = await DocumentEndpoints.OwnerAsync(db, document.Id, ct);
        if (current.Number == session.Version && current.Revision == session.Revision && !VersionWriter.IsReleased(current))
        {
            var saved = await writer.SaveAsync(current, upload, userId, now, ct);
            document.ContentText = await processing.TextAsync(hash, ct);
            document.UpdatedAt = now;
            document.LockedAt = DocumentEndpoints.IsLocked(document, now) ? document.LockedAt : now;
            document.LockedBy = userId;
            document.LockExpiresAt = now + CheckoutRules.LockLifetime;
            document.LockKind = LockKinds.WebDav;
            await SearchIndex.UpdateAsync(db, document, ct);
            session.Version = saved.Number;
            session.Revision = saved.Revision;
            audit.Add(AuditActions.DocumentSaved, userId, owner, documentId: document.Id, title: document.Title,
                details: $"{saved.Number}: {upload.FileName} (WebDAV)");
        }
        else
        {
            var conflict = await CheckoutEndpoints.CreateConflictAsync(document, current.Number, lockedByOther: false, upload, userId, now, db, processing, ct);
            conflict.LockKind = LockKinds.WebDav;
            session.DocumentId = conflict.Id;
            session.Version = 1;
            session.Revision = 0;
            audit.Add(AuditActions.DocumentUploaded, userId, owner, documentId: conflict.Id, title: conflict.Title, details: $"Konflikt: {upload.FileName} (WebDAV)");
        }

        await db.SaveChangesAsync(ct);
        context.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    private static XElement PropFind(HttpRequest request, string token, Document document, DocumentVersion current, bool isFolder, Guid userId, WebDavSession session)
    {
        var folder = $"{request.PathBase}{Prefix}/{token}/";
        var file = new XElement(Dav + "response",
            new XElement(Dav + "href", folder + Uri.EscapeDataString(session.FileName ?? current.FileName)),
            new XElement(Dav + "propstat",
                new XElement(Dav + "prop",
                    new XElement(Dav + "displayname", session.FileName ?? current.FileName),
                    new XElement(Dav + "resourcetype"),
                    new XElement(Dav + "getcontentlength", current.Size.ToString(CultureInfo.InvariantCulture)),
                    new XElement(Dav + "getcontenttype", current.ContentType),
                    new XElement(Dav + "getetag", ETag(current)),
                    new XElement(Dav + "getlastmodified", current.CreatedAt.ToString("R", CultureInfo.InvariantCulture)),
                    new XElement(Dav + "creationdate", document.CreatedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)),
                    SupportedLock(),
                    document.LockedBy == userId && document.LockKind == LockKinds.WebDav ? LockDiscovery(session) : new XElement(Dav + "lockdiscovery")),
                new XElement(Dav + "status", "HTTP/1.1 200 OK")));
        if (!isFolder)
        {
            return new XElement(Dav + "multistatus", new XAttribute(XNamespace.Xmlns + "D", Dav), file);
        }

        var collection = new XElement(Dav + "response",
            new XElement(Dav + "href", folder),
            new XElement(Dav + "propstat",
                new XElement(Dav + "prop",
                    new XElement(Dav + "displayname", document.Title),
                    new XElement(Dav + "resourcetype", new XElement(Dav + "collection")),
                    new XElement(Dav + "getlastmodified", document.UpdatedAt.ToString("R", CultureInfo.InvariantCulture))),
                new XElement(Dav + "status", "HTTP/1.1 200 OK")));
        var depthZero = request.Headers["Depth"].ToString() == "0";
        return new XElement(Dav + "multistatus", new XAttribute(XNamespace.Xmlns + "D", Dav), collection, depthZero ? null : file);
    }

    /// <summary>Office setzt Eigenschaften wie Zeitstempel; sie werden bestätigt, aber nicht gespeichert.</summary>
    private static async Task<XElement> PropPatchAsync(HttpRequest request, CancellationToken ct)
    {
        var names = new List<XName>();
        try
        {
            var body = await XDocument.LoadAsync(request.Body, LoadOptions.None, ct);
            names.AddRange(body.Descendants(Dav + "prop").SelectMany(p => p.Elements()).Select(e => e.Name));
        }
        catch (System.Xml.XmlException)
        {
            // Ohne lesbaren Inhalt: nichts zu bestätigen.
        }

        return new XElement(Dav + "multistatus", new XAttribute(XNamespace.Xmlns + "D", Dav),
            new XElement(Dav + "response",
                new XElement(Dav + "href", request.PathBase + request.Path),
                new XElement(Dav + "propstat",
                    new XElement(Dav + "prop", names.Select(n => new XElement(n))),
                    new XElement(Dav + "status", "HTTP/1.1 200 OK"))));
    }

    private static XElement SupportedLock() =>
        new(Dav + "supportedlock",
            new XElement(Dav + "lockentry",
                new XElement(Dav + "lockscope", new XElement(Dav + "exclusive")),
                new XElement(Dav + "locktype", new XElement(Dav + "write"))));

    private static XElement LockDiscovery(WebDavSession session) =>
        new(Dav + "lockdiscovery",
            new XElement(Dav + "activelock",
                new XElement(Dav + "locktype", new XElement(Dav + "write")),
                new XElement(Dav + "lockscope", new XElement(Dav + "exclusive")),
                new XElement(Dav + "depth", "0"),
                new XElement(Dav + "timeout", "Second-3600"),
                new XElement(Dav + "locktoken", new XElement(Dav + "href", $"opaquelocktoken:{session.Id}"))));

    private static async Task WriteXmlAsync(HttpResponse response, int status, XElement body)
    {
        response.StatusCode = status;
        response.ContentType = "application/xml; charset=utf-8";
        await response.WriteAsync(new XDeclaration("1.0", "utf-8", null) + body.ToString(SaveOptions.DisableFormatting), Encoding.UTF8);
    }

    private static string ETag(DocumentVersion version) => $"\"{version.DocumentId:N}-{version.Number}-{version.Revision}\"";

    private static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
