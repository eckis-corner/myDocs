using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Api;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Files;
using MyDocs.Server.Infrastructure.Inbox;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Shared.Documents;

namespace MyDocs.Server.Infrastructure.Documents;

/// <summary>
/// Schon einmal hochgeladen (300)? Gleicher Inhalt ist sicher dasselbe, gleicher Name vom Hochladen nur ein Hinweis.
/// Gemeldet wird nur, was die Person selbst sieht; dass jemand anderes dieselbe Datei hat, erfährt sie nicht.
/// </summary>
internal static class Duplicates
{
    private const int Max = 5;

    public static async Task<List<DuplicateDto>> FindAsync(MyDocsDbContext db, ObjectAccess access, Caller caller, IReadOnlyCollection<string> hashes,
        string? originalName, Guid? except, CancellationToken ct)
    {
        // Ohne die Admin-Einsicht: Ein Treffer dort käme sonst ohne Eintrag im Protokoll zustande.
        caller = caller with { AdminView = false };
        var visible = access.Visible(caller);
        var documents = db.Documents.Where(d => !d.IsDeleted && d.Id != except);
        var seen = documents.Where(d => db.DocumentObjects.Any(l => l.DocumentId == d.Id && visible.Any(o => o.Id == l.ObjectId))).Select(d => d.Id)
            .Union(documents.Where(InboxAccess.VisibleTo(caller)).Select(d => d.Id));
        var pattern = string.IsNullOrWhiteSpace(originalName) ? null
            : originalName.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);
        var versions = await db.DocumentVersions
            .Where(v => seen.Contains(v.DocumentId) && (hashes.Contains(v.BlobHash) || (pattern != null && v.OriginalName != null && EF.Functions.ILike(v.OriginalName, pattern, "\\"))))
            .Select(v => new { v.DocumentId, v.OriginalName, Same = hashes.Contains(v.BlobHash), v.CreatedAt }).ToListAsync(ct);
        var matches = versions.GroupBy(v => v.DocumentId)
            .Select(g => g.OrderByDescending(v => v.Same).ThenByDescending(v => v.CreatedAt).First())
            .OrderByDescending(v => v.Same).ThenByDescending(v => v.CreatedAt).Take(Max).ToList();

        var result = new List<DuplicateDto>();
        foreach (var match in matches)
        {
            var document = await db.Documents.AsNoTracking().FirstAsync(d => d.Id == match.DocumentId, ct);
            var entry = await FileNaming.EntryAsync(db, access, caller, document.Id, null, ct);
            result.Add(new DuplicateDto(document.Id, DocumentNumbers.Format(document.Number), document.Title, match.OriginalName, match.CreatedAt, match.Same,
                entry is null ? null : new DocumentObjectRefDto(entry.Id, entry.Title, entry.TypeKey),
                !DocumentEndpoints.IsLocked(document, access.Now) && await DocumentEndpoints.CanEditAsync(document.Id, caller, access, db, ct)));
        }

        return result;
    }

    /// <summary>
    /// Prüft eine gerade gelesene Datei vor dem Anlegen. Ist sie vermutlich schon da, gibt es die Datei wieder frei und
    /// antwortet mit den Treffern; die Person entscheidet und lädt dann ohne Prüfung noch einmal hoch.
    /// </summary>
    public static async Task<IResult?> ProblemAsync(MyDocsDbContext db, ObjectAccess access, Caller caller, BlobStore blobs, DocumentEndpoints.Upload upload, CancellationToken ct)
    {
        var found = await FindAsync(db, access, caller, [upload.Hash], upload.FileName, null, ct);
        if (found.Count == 0)
        {
            return null;
        }

        var unused = await blobs.ReleaseAsync(new Dictionary<string, int> { [upload.Hash] = 1 }, ct);
        await db.SaveChangesAsync(ct);
        foreach (var orphan in unused)
        {
            blobs.Delete(orphan);
        }

        return TypedResults.Problem(title: DocumentErrors.Duplicate, statusCode: StatusCodes.Status409Conflict,
            extensions: new Dictionary<string, object?> { ["duplicates"] = found });
    }
}
