using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Documents;
using MyDocs.Server.Infrastructure.Files;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Server.Infrastructure.Pdf;
using MyDocs.Server.Infrastructure.Processing;
using MyDocs.Server.Infrastructure.Search;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Markdown;
using MyDocs.Shared.Templates;

namespace MyDocs.Server.Api;

/// <summary>
/// Statuswechsel (310): freigeben, Freigabe zurücknehmen, neue Fassung anlegen und wieder verwerfen. Alles darf, wer das
/// Dokument bearbeiten darf; solange jemand daran arbeitet (Sperre), geht nichts davon. Wer es selbst im Editor offen
/// hat, darf dort freigeben und verwerfen.
/// </summary>
internal static class ReleaseEndpoints
{
    public static IEndpointRouteBuilder MapReleaseEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/documents/{id:guid}").RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapPost("/release", ReleaseAsync);
        group.MapPost("/release/withdraw", WithdrawAsync);
        group.MapPost("/draft", NewDraftAsync);
        group.MapPost("/draft/discard", DiscardAsync);
        return app;
    }

    private static async Task<IResult> ReleaseAsync(Guid id, ReleaseRequest request, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, BlobStore blobs,
        VersionWriter writer, RenditionService renditions, AuditLog audit, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var (problem, document, current) = await FindAsync(id, caller, access, db, writer, ct);
        if (problem is not null)
        {
            return problem;
        }

        if (!current!.IsDraft)
        {
            return ApiProblems.Of(DocumentErrors.Released, StatusCodes.Status409Conflict);
        }

        var note = ChapterEndpoints.CleanNote(request.Note);
        if (note != current.Note && await OwnChaptersAsync(current, document!, blobs, ct) is { } file)
        {
            // Das Änderungsverzeichnis steht in der .md (200), also kommt die Notiz auch dorthin. Autor und Datum der Fassung bleiben.
            var upload = await ChapterEndpoints.RenderAsync(document!, current.Number, file.Title, file.Front, file.Chapters, note, current.CreatedBy, current.CreatedAt,
                caller, access, db, blobs, renditions, ct);
            await writer.SaveAsync(current, upload, current.CreatedBy, current.CreatedAt, ct);
        }

        current.Note = note;
        current.IsDraft = false;
        current.ReleasedAt = access.Now;
        current.ReleasedBy = caller.UserId;
        document!.UpdatedAt = access.Now;
        Unlock(document);
        await SearchIndex.UpdateAsync(db, document, ct);
        audit.Add(AuditActions.DocumentReleased, caller.UserId, await DocumentEndpoints.OwnerAsync(db, id, ct), documentId: id, title: document.Title,
            details: $"{current.Number}: {current.FileName}");
        await db.SaveChangesAsync(ct);
        // Eine Sicherung ohne eigene Änderungen braucht niemand mehr; ungespeicherter Text bleibt für die nächste Fassung.
        await db.DocumentDrafts.Where(d => d.DocumentId == id && d.ChangedSince == null).ExecuteDeleteAsync(ct);
        return TypedResults.Ok(await DocumentEndpoints.ToDtoAsync(document, caller, access, db, ct));
    }

    /// <summary>Freigabe zurücknehmen: geht nur an der aktuellen Fassung, also solange es keine neue gibt.</summary>
    private static async Task<IResult> WithdrawAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, VersionWriter writer, AuditLog audit,
        CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var (problem, document, current) = await FindAsync(id, caller, access, db, writer, ct);
        if (problem is not null)
        {
            return problem;
        }

        if (current!.IsDraft)
        {
            return ApiProblems.Of(DocumentErrors.NotReleased, StatusCodes.Status409Conflict);
        }

        current.IsDraft = true;
        current.ReleasedAt = null;
        current.ReleasedBy = null;
        document!.UpdatedAt = access.Now;
        audit.Add(AuditActions.DocumentReleaseWithdrawn, caller.UserId, await DocumentEndpoints.OwnerAsync(db, id, ct), documentId: id, title: document.Title,
            details: $"{current.Number}: {current.FileName}");
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await DocumentEndpoints.ToDtoAsync(document, caller, access, db, ct));
    }

    private static async Task<IResult> NewDraftAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, BlobStore blobs, VersionWriter writer,
        RenditionService renditions, AuditLog audit, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var (problem, document, current) = await FindAsync(id, caller, access, db, writer, ct);
        if (problem is not null)
        {
            return problem;
        }

        if (current!.IsDraft)
        {
            return ApiProblems.Of(DocumentErrors.NotReleased, StatusCodes.Status409Conflict);
        }

        var now = access.Now;
        DocumentVersion draft;
        if (await OwnChaptersAsync(current, document!, blobs, ct) is { } file)
        {
            // Eigener Inhalt, weil Nummer und Änderungsverzeichnis in der .md stehen.
            var upload = await ChapterEndpoints.RenderAsync(document!, current.Number + 1, file.Title, file.Front, file.Chapters, null, caller.UserId, now,
                caller, access, db, blobs, renditions, ct);
            draft = await writer.SaveAsync(current, upload, caller.UserId, now, ct);
            document!.RenderCurrentLayout = false;
        }
        else
        {
            draft = await writer.CopyAsync(current, caller.UserId, now, ct);
        }

        document!.UpdatedAt = now;
        await SearchIndex.UpdateAsync(db, document, ct);
        audit.Add(AuditActions.DocumentDraftCreated, caller.UserId, await DocumentEndpoints.OwnerAsync(db, id, ct), documentId: id, title: document.Title,
            details: $"{draft.Number}: {draft.FileName}");
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await DocumentEndpoints.ToDtoAsync(document, caller, access, db, ct));
    }

    private static async Task<IResult> DiscardAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, BlobStore blobs, VersionWriter writer,
        ProcessingScheduler processing, AuditLog audit, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var (problem, document, current) = await FindAsync(id, caller, access, db, writer, ct);
        if (problem is not null)
        {
            return problem;
        }

        if (!current!.IsDraft)
        {
            return ApiProblems.Of(DocumentErrors.Released, StatusCodes.Status409Conflict);
        }

        if (await db.DocumentVersions.Where(v => v.DocumentId == id && v.Number < current.Number).OrderByDescending(v => v.Number).FirstOrDefaultAsync(ct) is not { } previous)
        {
            return ApiProblems.Of(DocumentErrors.OnlyVersion, StatusCodes.Status409Conflict);
        }

        document!.ContentText = await processing.TextAsync(previous.BlobHash, ct);
        if (DocumentEndpoints.EditModeOf(previous.FileName) == EditModes.Chapters)
        {
            // Der Titel steht in der .md. Er geht nur zurück, wenn ihn der Entwurf geändert hat und nicht jemand am Dokument.
            var before = await ChapterEndpoints.ReadAsync(blobs, previous, document.Title, ct);
            document.ContentText ??= ChapterEndpoints.Shorten(ChapterMarkdown.PlainText(before.Title, before.Chapters));
            if (await OwnChaptersAsync(current, document, blobs, ct) is { } discarded && discarded.Title == document.Title)
            {
                document.Title = before.Title;
            }
        }

        db.DocumentVersions.Remove(current);
        await writer.ReleaseBlobAsync(current.BlobHash, ct);
        document.UpdatedAt = access.Now;
        Unlock(document);
        db.DocumentDrafts.RemoveRange(await db.DocumentDrafts.Where(d => d.DocumentId == id).ToListAsync(ct));
        db.WebDavSessions.RemoveRange(await db.WebDavSessions.Where(s => s.DocumentId == id).ToListAsync(ct));
        await SearchIndex.UpdateAsync(db, document, ct);
        audit.Add(AuditActions.DocumentDraftDiscarded, caller.UserId, await DocumentEndpoints.OwnerAsync(db, id, ct), documentId: id, title: document.Title,
            details: $"{current.Number}: {current.FileName}");
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await DocumentEndpoints.ToDtoAsync(document, caller, access, db, ct));
    }

    /// <summary>Dokument und aktuelle Fassung, wenn der Aufrufer den Status wechseln darf und niemand daran arbeitet.</summary>
    private static async Task<(IResult? Problem, Document? Document, DocumentVersion? Current)> FindAsync(Guid id, Caller caller, ObjectAccess access, MyDocsDbContext db,
        VersionWriter writer, CancellationToken ct)
    {
        if (await DocumentEndpoints.FindVisibleAsync(id, caller, access, db, ct) is not { IsDeleted: false } document)
        {
            return (ApiProblems.Of(DocumentErrors.NotFound, StatusCodes.Status404NotFound), null, null);
        }

        if (!await DocumentEndpoints.CanEditAsync(id, caller, access, db, ct))
        {
            return (ApiProblems.Of(DocumentErrors.Forbidden, StatusCodes.Status403Forbidden), null, null);
        }

        var current = await writer.CurrentAsync(id, ct);
        if (!ReleaseRules.Applies(current.FileName))
        {
            return (ApiProblems.Of(DocumentErrors.NoRelease), null, null);
        }

        if (DocumentEndpoints.IsLocked(document, access.Now) && !ChapterEndpoints.Holds(document, caller, access.Now))
        {
            return (ApiProblems.Of(DocumentErrors.Locked, StatusCodes.Status409Conflict), null, null);
        }

        return (null, document, current);
    }

    /// <summary>
    /// Die Kapitel, wenn myDocs die .md selbst geschrieben hat. Eine Datei von außen bleibt beim Statuswechsel Byte für
    /// Byte, wie sie kam: Neu geschrieben verlöre sie, was der Editor nicht kennt (204).
    /// </summary>
    private static async Task<ChapterFile?> OwnChaptersAsync(DocumentVersion version, Document document, BlobStore blobs, CancellationToken ct) =>
        DocumentEndpoints.EditModeOf(version.FileName) == EditModes.Chapters && await ChapterEndpoints.ReadAsync(blobs, version, document.Title, ct) is { OwnFrontMatter: true } file
            ? file
            : null;

    private static void Unlock(Document document)
    {
        document.LockedBy = null;
        document.LockedAt = null;
        document.LockExpiresAt = null;
        document.LockKind = null;
    }
}
