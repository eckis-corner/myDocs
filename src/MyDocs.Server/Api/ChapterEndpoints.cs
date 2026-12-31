using System.Security.Claims;
using System.Text;
using System.Text.Json;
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
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Markdown;
using MyDocs.Shared.Templates;

namespace MyDocs.Server.Api;

/// <summary>
/// Kapiteldokumente (191–195) und Textdateien (205). Den Editor öffnen heißt sperren wie beim Check-out (193). Der
/// Arbeitsstand liegt als Sicherung in der Datenbank (312); „Speichern“ schreibt ihn als .md in den Entwurf (310).
/// </summary>
internal static partial class ChapterEndpoints
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static IEndpointRouteBuilder MapChapterEndpoints(this IEndpointRouteBuilder app, long maxRequestBytes)
    {
        var group = app.MapGroup("/api/documents/{id:guid}").RequireAuthorization();
        group.MapPost("/editor", LockAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapPut("/editor", HeartbeatAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapGet("/chapters", GetAsync);
        group.MapPut("/chapters", SaveAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapDelete("/chapters", DiscardAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapPost("/chapters/commit", CommitAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapPost("/chapters/restore", RestoreAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapPost("/attachments", UploadImageAsync).RequireAuthorization(PersonEndpoints.MemberPolicy)
            .DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(maxRequestBytes));
        group.MapGet("/attachments/{attachmentId:guid}", ImageAsync);
        group.MapGet("/text", TextAsync);
        group.MapPut("/text", SaveTextAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapPut("/text/backup", BackupTextAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapDelete("/text/backup", DiscardTextAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        return app;
    }

    // ----- Sperre (193) -----

    private static async Task<IResult> LockAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, AuditLog audit, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await EditableAsync(id, caller, access, db, ct) is not { } document)
        {
            return NotFound();
        }

        if (await CurrentAsync(db, id, ct) is not { } version || DocumentEndpoints.EditModeOf(version.FileName) is not (EditModes.Chapters or EditModes.Text))
        {
            return ApiProblems.Of(ChapterErrors.NotChapterDocument);
        }

        if (VersionWriter.IsReleased(version))
        {
            return ApiProblems.Of(ChapterErrors.Released, StatusCodes.Status409Conflict);
        }

        var now = access.Now;
        if (DocumentEndpoints.IsLocked(document, now) && (document.LockedBy != caller.UserId || document.LockKind != LockKinds.Editor))
        {
            return ApiProblems.Of(DocumentErrors.Locked, StatusCodes.Status409Conflict);
        }

        var fresh = !DocumentEndpoints.IsLocked(document, now);
        document.LockedBy = caller.UserId;
        document.LockedAt = fresh ? now : document.LockedAt;
        document.LockExpiresAt = now + CheckoutRules.LockLifetime;
        document.LockKind = LockKinds.Editor;
        if (fresh)
        {
            audit.Add(AuditActions.DocumentCheckedOut, caller.UserId, await DocumentEndpoints.OwnerAsync(db, id, ct), documentId: id, title: document.Title, details: "Editor");
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await DocumentEndpoints.ToDtoAsync(document, caller, access, db, ct));
    }

    private static async Task<IResult> HeartbeatAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await EditableAsync(id, caller, access, db, ct) is not { } document)
        {
            return NotFound();
        }

        if (!Holds(document, caller, access.Now))
        {
            return ApiProblems.Of(ChapterErrors.NotLocked, StatusCodes.Status409Conflict);
        }

        document.LockExpiresAt = access.Now + CheckoutRules.LockLifetime;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    // ----- Kapitel -----

    /// <summary>Wer die Sperre hält, bekommt den Arbeitsstand; alle anderen die letzte Fassung zum Lesen.</summary>
    private static async Task<IResult> GetAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, BlobStore blobs, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await DocumentEndpoints.FindVisibleAsync(id, caller, access, db, ct) is not { IsDeleted: false } document)
        {
            return NotFound();
        }

        if (await CurrentAsync(db, id, ct) is not { } version || DocumentEndpoints.EditModeOf(version.FileName) != EditModes.Chapters)
        {
            return ApiProblems.Of(ChapterErrors.NotChapterDocument);
        }

        if (Holds(document, caller, access.Now))
        {
            var draft = await EnsureDraftAsync(document, version, caller, db, blobs, access.Now, ct);
            var dto = await DraftDtoAsync(document, db, ct);
            // Hinweise des Imports (204), solange niemand geändert hat
            return TypedResults.Ok(draft.ChangedSince is null ? dto with { Warnings = (await ReadAsync(blobs, version, document.Title, ct)).Warnings } : dto);
        }

        var file = await ReadAsync(blobs, version, document.Title, ct);
        return TypedResults.Ok(new ChapterDocumentDto(id, file.Title, file.Front, file.Chapters, version.Number)
        {
            Attachments = await AttachmentsAsync(db, id, ct),
            Warnings = file.Warnings,
            Status = ReleaseRules.StateOf(version.FileName, version.IsDraft),
        });
    }

    private static async Task<IResult> SaveAsync(Guid id, ChapterSaveRequest request, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db,
        BlobStore blobs, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await EditableAsync(id, caller, access, db, ct) is not { } document)
        {
            return NotFound();
        }

        if (!Holds(document, caller, access.Now))
        {
            return ApiProblems.Of(ChapterErrors.NotLocked, StatusCodes.Status409Conflict);
        }

        if (Validate(request) is { } problem)
        {
            return problem;
        }

        if (await CurrentAsync(db, id, ct) is not { } version)
        {
            return NotFound();
        }

        var draft = await EnsureDraftAsync(document, version, caller, db, blobs, access.Now, ct);
        await ReplaceAsync(db, draft, request.Title.Trim(), request.Front, request.Chapters, caller.UserId, access.Now, ct);
        document.LockExpiresAt = access.Now + CheckoutRules.LockLifetime;
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await DraftDtoAsync(document, db, ct));
    }

    /// <summary>Arbeitsstand verwerfen: zurück auf die letzte Fassung (192).</summary>
    private static async Task<IResult> DiscardAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, BlobStore blobs, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await EditableAsync(id, caller, access, db, ct) is not { } document)
        {
            return NotFound();
        }

        if (!Holds(document, caller, access.Now))
        {
            return ApiProblems.Of(ChapterErrors.NotLocked, StatusCodes.Status409Conflict);
        }

        await db.DocumentDrafts.Where(d => d.DocumentId == id).ExecuteDeleteAsync(ct);
        var version = await CurrentAsync(db, id, ct);
        await EnsureDraftAsync(document, version!, caller, db, blobs, access.Now, ct);
        return TypedResults.Ok(await DraftDtoAsync(document, db, ct));
    }

    /// <summary>
    /// Speichern (310): der Arbeitsstand überschreibt den Entwurf als .md. Eine neue Fassung entsteht nur aus einem
    /// freigegebenen Dokument (<see cref="ReleaseEndpoints"/>).
    /// </summary>
    private static async Task<IResult> CommitAsync(Guid id, ChapterCommitRequest request, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db,
        BlobStore blobs, VersionWriter writer, Infrastructure.Pdf.RenditionService renditions, AuditLog audit, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await EditableAsync(id, caller, access, db, ct) is not { } document)
        {
            return NotFound();
        }

        if (!Holds(document, caller, access.Now))
        {
            return ApiProblems.Of(ChapterErrors.NotLocked, StatusCodes.Status409Conflict);
        }

        if (await db.DocumentDrafts.FirstOrDefaultAsync(d => d.DocumentId == id, ct) is not { } draft)
        {
            return ApiProblems.Of(ChapterErrors.NoDraft);
        }

        var current = await writer.CurrentAsync(id, ct);
        if (VersionWriter.IsReleased(current))
        {
            return ApiProblems.Of(ChapterErrors.Released, StatusCodes.Status409Conflict);
        }

        var chapters = await ChaptersAsync(db, id, ct);
        var front = JsonSerializer.Deserialize<ChapterFrontDto>(draft.Front, Json) ?? new ChapterFrontDto();
        var now = access.Now;
        current.Note = CleanNote(request.Note) ?? current.Note;
        var upload = await RenderAsync(document, current.Number, draft.Title, front, chapters, current.Note, caller.UserId, now, caller, access, db, blobs, renditions, ct);
        document.RenderCurrentLayout = false;
        current = await writer.SaveAsync(current, upload, caller.UserId, now, ct);
        document.Title = draft.Title;
        document.UpdatedAt = now;
        document.LockExpiresAt = now + CheckoutRules.LockLifetime;
        document.ContentText = Shorten(ChapterMarkdown.PlainText(draft.Title, chapters));
        await SearchIndex.UpdateAsync(db, document, ct);
        db.DocumentDrafts.Remove(draft);
        audit.Add(AuditActions.DocumentSaved, caller.UserId, await DocumentEndpoints.OwnerAsync(db, id, ct), documentId: id, title: document.Title,
            details: $"{current.Number}: {current.FileName}");
        await db.SaveChangesAsync(ct);

        await EnsureDraftAsync(document, current, caller, db, blobs, now, ct);
        return TypedResults.Ok(await DraftDtoAsync(document, db, ct));
    }

    internal static string? CleanNote(string? note) =>
        string.IsNullOrWhiteSpace(note) ? null : note.Trim()[..Math.Min(note.Trim().Length, ReleaseRules.MaxNoteLength)];

    /// <summary>
    /// Die .md einer Fassung: Vorspann mit Änderungsverzeichnis (200), Mitgeltenden (196) und benutzter Layoutvorlage
    /// (189), dazu die Kapitel. Der Inhalt ist danach abgelegt, aber noch keiner Fassung zugeordnet.
    /// </summary>
    internal static async Task<DocumentEndpoints.Upload> RenderAsync(Document document, int number, string title, ChapterFrontDto front, IReadOnlyList<ChapterDto> chapters,
        string? note, Guid author, DateTimeOffset at, Caller caller, ObjectAccess access, MyDocsDbContext db, BlobStore blobs,
        Infrastructure.Pdf.RenditionService renditions, CancellationToken ct)
    {
        var id = document.Id;
        var name = await db.Users.Where(u => u.Id == author).Select(u => u.DisplayName).FirstOrDefaultAsync(ct) ?? "?";
        // Änderungsverzeichnis (200) aus allen Versionen, auch der ersten aus der Vorlage
        var earlier = await (from v in db.DocumentVersions
                             join u in db.Users on v.CreatedBy equals u.Id into users
                             from user in users.DefaultIfEmpty()
                             where v.DocumentId == id && v.Number < number
                             orderby v.Number
                             select new { v.Number, v.CreatedAt, v.Note, Name = user != null ? user.DisplayName : "?" }).ToListAsync(ct);
        front = front with
        {
            History = [.. earlier.Select(v => new ChangeLogEntryDto(v.Number, DateOnly.FromDateTime(v.CreatedAt.UtcDateTime), v.Name, v.Note)),
                new ChangeLogEntryDto(number, DateOnly.FromDateTime(at.UtcDateTime), name, note)],
        };
        // Mitgeltende Dokumente (196): Titel und Datum mit den Rechten dessen, der speichert, festgehalten.
        // Links per Nummer (234) gehen über die Kennung; wer das Dokument nicht sieht, bekommt nur die Nummer zurück, die
        // ohnehin im Text steht, und den Text des Links.
        var related = new List<RelatedDocumentDto>();
        foreach (var (target, text) in ChapterMarkdown.DocumentLinks(chapters))
        {
            var linkedId = target.Id ?? await db.Documents.Where(d => d.Number == target.Number).Select(d => d.Id).FirstOrDefaultAsync(ct);
            var linked = linkedId == id || linkedId == Guid.Empty ? null : await DocumentEndpoints.FindVisibleAsync(linkedId, caller, access, db, ct);
            if (linked is { IsDeleted: false })
            {
                if (related.All(r => r.Id != linked.Id))
                {
                    related.Add(new RelatedDocumentDto(linked.Id, linked.Title, linked.DocumentDate) { Number = DocumentNumbers.Format(linked.Number) });
                }
            }
            else if (linkedId == id)
            {
                continue;
            }
            else if (target.Number is { } linkedNumber)
            {
                related.Add(new RelatedDocumentDto(Guid.Empty, string.IsNullOrWhiteSpace(text) ? string.Empty : text, null) { Number = DocumentNumbers.Format(linkedNumber) });
            }
            else if (!string.IsNullOrWhiteSpace(text))
            {
                related.Add(new RelatedDocumentDto(linkedId, text, null));
            }
        }

        front = front with { Related = related };

        // Die Fassung merkt sich Layoutvorlage und deren Version (189).
        var (layout, layoutVersion) = await renditions.LayoutAsync(front.LayoutTemplateId, null, ct);
        front = front with { LayoutTemplateId = layout.Id, LayoutVersion = layoutVersion.Number };
        var markdown = ChapterMarkdown.Write(title, front, chapters);

        var (hash, size) = await blobs.StoreAsync(new MemoryStream(Encoding.UTF8.GetBytes(markdown)), long.MaxValue, ct);
        return new DocumentEndpoints.Upload($"{TemplateEndpoints.SafeFileName(title)}.md", "text/markdown", hash, size, null) { OriginalName = null };
    }

    /// <summary>Eine ältere Fassung zurück in den Arbeitsstand holen (192); ins Dokument kommt sie mit „Speichern“.</summary>
    private static async Task<IResult> RestoreAsync(Guid id, int version, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, BlobStore blobs, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await EditableAsync(id, caller, access, db, ct) is not { } document)
        {
            return NotFound();
        }

        if (!Holds(document, caller, access.Now))
        {
            return ApiProblems.Of(ChapterErrors.NotLocked, StatusCodes.Status409Conflict);
        }

        var old = await db.DocumentVersions.AsNoTracking().FirstOrDefaultAsync(v => v.DocumentId == id && v.Number == version, ct);
        if (old is null || DocumentEndpoints.EditModeOf(old.FileName) != EditModes.Chapters || await CurrentAsync(db, id, ct) is not { } current)
        {
            return NotFound();
        }

        var file = await ReadAsync(blobs, old, document.Title, ct);
        var draft = await EnsureDraftAsync(document, current, caller, db, blobs, access.Now, ct);
        await ReplaceAsync(db, draft, file.Title, file.Front, file.Chapters, caller.UserId, access.Now, ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await DraftDtoAsync(document, db, ct));
    }

    // ----- Bilder (194) -----

    private static async Task<IResult> UploadImageAsync(Guid id, HttpRequest request, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db,
        BlobStore blobs, IOptions<MyDocsOptions> options, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await EditableAsync(id, caller, access, db, ct) is null)
        {
            return NotFound();
        }

        var upload = await DocumentEndpoints.ReadFileAsync(request, blobs, options.Value, ct);
        if (upload.Problem is { } problem)
        {
            return problem;
        }

        using var buffer = new MemoryStream();
        if (upload.Size <= ChapterRules.MaxImageBytes)
        {
            await blobs.CopyToAsync(upload.Hash, buffer, ct);
        }

        var bytes = buffer.ToArray();
        var type = ImageInfo.ContentType(bytes);
        if (type is null || ImageInfo.Size(bytes) is not { } dimensions)
        {
            var unused = await blobs.ReleaseAsync(new Dictionary<string, int> { [upload.Hash] = 1 }, ct);
            await db.SaveChangesAsync(ct);
            foreach (var file in unused)
            {
                blobs.Delete(file);
            }

            return ApiProblems.Of(ChapterErrors.InvalidImage);
        }

        var attachment = new DocumentAttachment
        {
            Id = Guid.CreateVersion7(),
            DocumentId = id,
            BlobHash = upload.Hash,
            Name = upload.FileName,
            ContentType = type,
            Size = upload.Size,
            Width = dimensions.Width,
            Height = dimensions.Height,
            CreatedAt = access.Now,
            CreatedBy = caller.UserId,
        };
        db.DocumentAttachments.Add(attachment);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(new AttachmentDto(attachment.Id, attachment.Name, attachment.Width, attachment.Height));
    }

    /// <summary>Bild für Editor und Vorschau; wie Vorschaubilder ohne Eintrag im Protokoll.</summary>
    private static async Task<IResult> ImageAsync(Guid id, Guid attachmentId, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db,
        BlobStore blobs, HttpResponse response, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await DocumentEndpoints.FindVisibleAsync(id, caller, access, db, ct) is null
            || await db.DocumentAttachments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == attachmentId && a.DocumentId == id, ct) is not { } attachment)
        {
            return NotFound();
        }

        response.Headers.CacheControl = "private, max-age=3600";
        response.ContentLength = attachment.Size;
        return TypedResults.Stream(output => blobs.CopyToAsync(attachment.BlobHash, output, response.HttpContext.RequestAborted), attachment.ContentType);
    }

    // ----- Textdateien (205) -----

    private static async Task<IResult> TextAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, BlobStore blobs, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await DocumentEndpoints.FindVisibleAsync(id, caller, access, db, ct) is not { IsDeleted: false } document)
        {
            return NotFound();
        }

        if (await CurrentAsync(db, id, ct) is not { } version || DocumentEndpoints.EditModeOf(version.FileName) != EditModes.Text)
        {
            return ApiProblems.Of(ChapterErrors.NotChapterDocument);
        }

        var editing = Holds(document, caller, access.Now);
        var dto = new TextDocumentDto(id, document.Title, await ReadTextAsync(blobs, version, ct), version.Number, editing)
        {
            Revision = version.Revision,
            Status = ReleaseRules.StateOf(version.FileName, version.IsDraft),
        };
        if (editing && await db.DocumentDrafts.AsNoTracking().FirstOrDefaultAsync(d => d.DocumentId == id, ct) is { } backup)
        {
            dto = dto with
            {
                Backup = await db.DocumentChapters.Where(c => c.DocumentId == id).Select(c => c.Body).FirstOrDefaultAsync(ct),
                BackupAt = backup.UpdatedAt,
                BackupByName = await db.Users.Where(u => u.Id == backup.UpdatedBy).Select(u => u.DisplayName).FirstOrDefaultAsync(ct),
            };
        }

        return TypedResults.Ok(dto);
    }

    private static async Task<IResult> SaveTextAsync(Guid id, TextSaveRequest request, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db,
        BlobStore blobs, VersionWriter writer, AuditLog audit, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await EditableAsync(id, caller, access, db, ct) is not { } document)
        {
            return NotFound();
        }

        if (!Holds(document, caller, access.Now))
        {
            return ApiProblems.Of(ChapterErrors.NotLocked, StatusCodes.Status409Conflict);
        }

        if (request.Text.Length > ChapterRules.MaxTextLength)
        {
            return ApiProblems.Of(ChapterErrors.TooLong);
        }

        var current = await writer.CurrentAsync(id, ct);
        if (DocumentEndpoints.EditModeOf(current.FileName) != EditModes.Text)
        {
            return ApiProblems.Of(ChapterErrors.NotChapterDocument);
        }

        if (VersionWriter.IsReleased(current))
        {
            return ApiProblems.Of(ChapterErrors.Released, StatusCodes.Status409Conflict);
        }

        if (current.Number != request.BaseVersion || (request.BaseRevision is { } revision && revision != current.Revision))
        {
            return ApiProblems.Of(ChapterErrors.Conflict, StatusCodes.Status409Conflict);
        }

        var now = access.Now;
        document.LockExpiresAt = now + CheckoutRules.LockLifetime;
        if (await ReadTextAsync(blobs, current, ct) != request.Text)
        {
            var (hash, size) = await blobs.StoreAsync(new MemoryStream(Encoding.UTF8.GetBytes(request.Text)), long.MaxValue, ct);
            current = await writer.SaveAsync(current, new DocumentEndpoints.Upload(current.FileName, "text/plain", hash, size, null) { OriginalName = current.OriginalName }, caller.UserId, now, ct);
            document.UpdatedAt = now;
            document.ContentText = Shorten(request.Text);
            await SearchIndex.UpdateAsync(db, document, ct);
            audit.Add(AuditActions.DocumentSaved, caller.UserId, await DocumentEndpoints.OwnerAsync(db, id, ct), documentId: id, title: document.Title,
                details: $"{current.Number}: {current.FileName}");
        }

        await db.SaveChangesAsync(ct);
        await db.DocumentDrafts.Where(d => d.DocumentId == id).ExecuteDeleteAsync(ct);
        return TypedResults.Ok(new TextDocumentDto(id, document.Title, request.Text, current.Number, true)
        {
            Revision = current.Revision,
            Status = ReleaseRules.StateOf(current.FileName, current.IsDraft),
        });
    }

    /// <summary>Text im Hintergrund sichern (312): Das Dokument bleibt, wie es ist.</summary>
    private static async Task<IResult> BackupTextAsync(Guid id, TextBackupRequest request, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await EditableAsync(id, caller, access, db, ct) is not { } document)
        {
            return NotFound();
        }

        if (!Holds(document, caller, access.Now))
        {
            return ApiProblems.Of(ChapterErrors.NotLocked, StatusCodes.Status409Conflict);
        }

        if (request.Text.Length > ChapterRules.MaxTextLength)
        {
            return ApiProblems.Of(ChapterErrors.TooLong);
        }

        if (await CurrentAsync(db, id, ct) is not { } current || DocumentEndpoints.EditModeOf(current.FileName) != EditModes.Text)
        {
            return ApiProblems.Of(ChapterErrors.NotChapterDocument);
        }

        if (await db.DocumentDrafts.FirstOrDefaultAsync(d => d.DocumentId == id, ct) is not { } draft)
        {
            draft = new DocumentDraft { DocumentId = id };
            db.DocumentDrafts.Add(draft);
        }

        draft.BaseVersion = current.Number;
        draft.BaseRevision = current.Revision;
        await ReplaceAsync(db, draft, document.Title, new ChapterFrontDto(), [new ChapterDto("text", "Text", 1, request.Text)], caller.UserId, access.Now, ct);
        document.LockExpiresAt = access.Now + CheckoutRules.LockLifetime;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>Gesicherten Text verwerfen (312).</summary>
    private static async Task<IResult> DiscardTextAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await EditableAsync(id, caller, access, db, ct) is not { } document)
        {
            return NotFound();
        }

        if (!Holds(document, caller, access.Now))
        {
            return ApiProblems.Of(ChapterErrors.NotLocked, StatusCodes.Status409Conflict);
        }

        await db.DocumentDrafts.Where(d => d.DocumentId == id).ExecuteDeleteAsync(ct);
        return TypedResults.NoContent();
    }

    // ----- Hilfen -----

    internal static IResult? Validate(ChapterSaveRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > 200)
        {
            return ApiProblems.Of(ChapterErrors.TitleRequired);
        }

        if (request.Chapters.Count is 0 or > ChapterRules.MaxChapters || request.Chapters[0].Level != 1)
        {
            return ApiProblems.Of(ChapterErrors.InvalidStructure);
        }

        var keys = new HashSet<string>(StringComparer.Ordinal);
        var previous = 0;
        foreach (var chapter in request.Chapters)
        {
            if (chapter.Level < 1 || chapter.Level > SectionOutline.MaxLevel || chapter.Level > previous + 1)
            {
                return ApiProblems.Of(ChapterErrors.InvalidStructure);
            }

            if (!Kennung.IstGueltig(chapter.Key))
            {
                return ApiProblems.Of(ChapterErrors.InvalidKey);
            }

            if (!keys.Add(chapter.Key))
            {
                return ApiProblems.Of(ChapterErrors.DuplicateKey);
            }

            if (string.IsNullOrWhiteSpace(chapter.Title) || chapter.Title.Length > 200 || chapter.Title.Contains('\n', StringComparison.Ordinal))
            {
                return ApiProblems.Of(ChapterErrors.TitleRequired);
            }

            if (chapter.Body.Length > ChapterRules.MaxBodyLength)
            {
                return ApiProblems.Of(ChapterErrors.TooLong);
            }

            previous = chapter.Level;
        }

        return null;
    }

    /// <summary>Hält der Aufrufer die Editor-Sperre?</summary>
    internal static bool Holds(Document document, Caller caller, DateTimeOffset now) =>
        document.LockedBy == caller.UserId && document.LockKind == LockKinds.Editor && DocumentEndpoints.IsLocked(document, now);

    internal static async Task<Document?> EditableAsync(Guid id, Caller caller, ObjectAccess access, MyDocsDbContext db, CancellationToken ct) =>
        await DocumentEndpoints.FindVisibleAsync(id, caller, access, db, ct) is { IsDeleted: false } document
            && await DocumentEndpoints.CanEditAsync(id, caller, access, db, ct)
            ? document
            : null;

    internal static Task<DocumentVersion?> CurrentAsync(MyDocsDbContext db, Guid id, CancellationToken ct) =>
        db.DocumentVersions.AsNoTracking().Where(v => v.DocumentId == id).OrderByDescending(v => v.Number).FirstOrDefaultAsync(ct);

    internal static Task<string> ReadTextAsync(BlobStore blobs, DocumentVersion version, CancellationToken ct) => ReadTextAsync(blobs, version.BlobHash, ct);

    internal static async Task<string> ReadTextAsync(BlobStore blobs, string hash, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await blobs.CopyToAsync(hash, buffer, ct);
        var bytes = buffer.ToArray();
        // UTF-8 mit oder ohne BOM; ältere Dateien aus Windows oft in Windows-1252
        try
        {
            return new UTF8Encoding(false, true).GetString(bytes).TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(bytes);
        }
    }

    internal static async Task<ChapterFile> ReadAsync(BlobStore blobs, DocumentVersion version, string fallbackTitle, CancellationToken ct) =>
        ChapterMarkdown.Read(await ReadTextAsync(blobs, version, ct), fallbackTitle);

    /// <summary>Arbeitsstand aus der letzten Fassung, falls es noch keinen gibt.</summary>
    private static async Task<DocumentDraft> EnsureDraftAsync(Document document, DocumentVersion version, Caller caller, MyDocsDbContext db, BlobStore blobs,
        DateTimeOffset now, CancellationToken ct)
    {
        if (await db.DocumentDrafts.FirstOrDefaultAsync(d => d.DocumentId == document.Id, ct) is { } existing)
        {
            // Ohne eigene Änderungen gilt immer die Fassung, auch wenn sie inzwischen auf anderem Weg überschrieben wurde (310).
            if (existing.ChangedSince is not null || (existing.BaseVersion == version.Number && existing.BaseRevision == version.Revision))
            {
                return existing;
            }

            db.DocumentDrafts.Remove(existing);
            await db.SaveChangesAsync(ct);
        }

        var file = await ReadAsync(blobs, version, document.Title, ct);
        var chapters = new List<ChapterDto>();
        foreach (var chapter in file.Chapters)
        {
            chapters.Add(chapter with { Body = await EmbeddedImagesAsync(chapter.Body, document.Id, caller, db, blobs, now, ct) });
        }

        var draft = new DocumentDraft { DocumentId = document.Id, BaseVersion = version.Number, BaseRevision = version.Revision, UpdatedAt = now, UpdatedBy = caller.UserId };
        db.DocumentDrafts.Add(draft);
        await ReplaceAsync(db, draft, file.Title, file.Front, chapters, caller.UserId, now, ct, changed: false);
        await db.SaveChangesAsync(ct);
        return draft;
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"!\[([^\]]*)\]\(data:image/(?:png|jpeg);base64,([A-Za-z0-9+/=]+)\)")]
    private static partial System.Text.RegularExpressions.Regex DataImage();

    /// <summary>Eingebettete Bilder einer importierten .md werden Anlagen (204); zu große oder kaputte fallen weg.</summary>
    private static async Task<string> EmbeddedImagesAsync(string body, Guid documentId, Caller caller, MyDocsDbContext db, BlobStore blobs, DateTimeOffset now, CancellationToken ct)
    {
        var matches = DataImage().Matches(body);
        if (matches.Count == 0)
        {
            return body;
        }

        var result = new StringBuilder();
        var last = 0;
        foreach (System.Text.RegularExpressions.Match match in matches)
        {
            result.Append(body, last, match.Index - last);
            last = match.Index + match.Length;
            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(match.Groups[2].Value);
            }
            catch (FormatException)
            {
                continue;
            }

            if (bytes.Length > ChapterRules.MaxImageBytes || ImageInfo.ContentType(bytes) is not { } type || ImageInfo.Size(bytes) is not { } size)
            {
                continue;
            }

            var (hash, length) = await blobs.StoreAsync(new MemoryStream(bytes), long.MaxValue, ct);
            var attachment = new DocumentAttachment
            {
                Id = Guid.CreateVersion7(), DocumentId = documentId, BlobHash = hash, Name = "Bild" + (type == "image/png" ? ".png" : ".jpg"), ContentType = type,
                Size = length, Width = size.Width, Height = size.Height, CreatedAt = now, CreatedBy = caller.UserId,
            };
            db.DocumentAttachments.Add(attachment);
            result.Append(new BildVerweis(attachment.Id, BildVerweis.VolleBreite).Markdown(match.Groups[1].Value));
        }

        result.Append(body, last, body.Length - last);
        return result.ToString();
    }

    private static async Task ReplaceAsync(MyDocsDbContext db, DocumentDraft draft, string title, ChapterFrontDto front, IReadOnlyList<ChapterDto> chapters,
        Guid user, DateTimeOffset now, CancellationToken ct, bool changed = true)
    {
        draft.Title = title;
        draft.Front = JsonSerializer.Serialize(front, Json);
        draft.UpdatedAt = now;
        draft.UpdatedBy = user;
        if (changed)
        {
            draft.ChangedSince ??= now;
        }

        db.DocumentChapters.RemoveRange(await db.DocumentChapters.Where(c => c.DocumentId == draft.DocumentId).ToListAsync(ct));
        db.DocumentChapters.AddRange(chapters.Select((c, i) => new DocumentChapter
        {
            Id = Guid.CreateVersion7(),
            DocumentId = draft.DocumentId,
            SortOrder = i,
            Key = c.Key,
            Title = c.Title.Trim(),
            Level = c.Level,
            Body = c.Body,
        }));
    }

    private static async Task<List<ChapterDto>> ChaptersAsync(MyDocsDbContext db, Guid id, CancellationToken ct) =>
        await db.DocumentChapters.AsNoTracking().Where(c => c.DocumentId == id).OrderBy(c => c.SortOrder)
            .Select(c => new ChapterDto(c.Key, c.Title, c.Level, c.Body)).ToListAsync(ct);

    private static async Task<ChapterDocumentDto> DraftDtoAsync(Document document, MyDocsDbContext db, CancellationToken ct)
    {
        var draft = await db.DocumentDrafts.AsNoTracking().FirstAsync(d => d.DocumentId == document.Id, ct);
        return new ChapterDocumentDto(document.Id, draft.Title, JsonSerializer.Deserialize<ChapterFrontDto>(draft.Front, Json) ?? new ChapterFrontDto(),
            await ChaptersAsync(db, document.Id, ct), draft.BaseVersion)
        {
            Editing = true,
            ChangedSince = draft.ChangedSince,
            ChangedByName = draft.ChangedSince is null ? null : await db.Users.Where(u => u.Id == draft.UpdatedBy).Select(u => u.DisplayName).FirstOrDefaultAsync(ct),
            Status = ReleaseStates.Draft,
            Attachments = await AttachmentsAsync(db, document.Id, ct),
        };
    }

    private static async Task<List<AttachmentDto>> AttachmentsAsync(MyDocsDbContext db, Guid id, CancellationToken ct) =>
        await db.DocumentAttachments.AsNoTracking().Where(a => a.DocumentId == id).OrderBy(a => a.CreatedAt)
            .Select(a => new AttachmentDto(a.Id, a.Name, a.Width, a.Height)).ToListAsync(ct);

    internal static string Shorten(string text) => text.Length > DocumentProcessor.MaxTextLength ? text[..DocumentProcessor.MaxTextLength] : text;

    private static IResult NotFound() => ApiProblems.Of(DocumentErrors.NotFound, StatusCodes.Status404NotFound);
}

/// <summary>PNG und JPEG erkennen und vermessen (Kopfdaten), ohne Bildbibliothek.</summary>
internal static class ImageInfo
{
    public static string? ContentType(byte[] b) =>
        b.Length > 24 && b.AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }) ? "image/png"
        : b.Length > 4 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF ? "image/jpeg"
        : null;

    public static (int Width, int Height)? Size(byte[] b)
    {
        if (ContentType(b) == "image/png")
        {
            var w = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
            var h = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
            return w > 0 && h > 0 ? (w, h) : null;
        }

        for (var i = 2; i + 9 < b.Length;)
        {
            if (b[i] != 0xFF)
            {
                i++;
                continue;
            }

            var marker = b[i + 1];
            var length = (b[i + 2] << 8) | b[i + 3];
            if (marker is >= 0xC0 and <= 0xC3)
            {
                var h = (b[i + 5] << 8) | b[i + 6];
                var w = (b[i + 7] << 8) | b[i + 8];
                return w > 0 && h > 0 ? (w, h) : null;
            }

            i += 2 + length;
        }

        return null;
    }
}
