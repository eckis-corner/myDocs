using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Api;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Files;
using MyDocs.Server.Infrastructure.Processing;
using MyDocs.Shared.Documents;

namespace MyDocs.Server.Infrastructure.Documents;

/// <summary>
/// Schreibt Inhalte in die Fassungen eines Dokuments (310): Ein Entwurf wird überschrieben, sonst entsteht eine neue
/// Fassung. Alle Wege laufen hier durch: Editor, Hochladen, Check-out und WebDAV. Gespeichert wird mit dem nächsten
/// <c>SaveChanges</c> des Aufrufers; danach verschwinden Dateien, auf die nichts mehr verweist.
/// </summary>
public sealed class VersionWriter
{
    private readonly MyDocsDbContext _db;
    private readonly BlobStore _blobs;
    private readonly ProcessingScheduler _processing;
    private readonly List<string> _unused = [];

    public VersionWriter(MyDocsDbContext db, BlobStore blobs, ProcessingScheduler processing)
    {
        ArgumentNullException.ThrowIfNull(db);
        _db = db;
        _blobs = blobs;
        _processing = processing;
        db.SavedChanges += (_, _) =>
        {
            foreach (var file in _unused)
            {
                _blobs.Delete(file);
            }

            _unused.Clear();
        };
    }

    /// <summary>Aktuelle Fassung, vom Kontext verfolgt.</summary>
    public Task<DocumentVersion> CurrentAsync(Guid documentId, CancellationToken ct) =>
        _db.DocumentVersions.Where(v => v.DocumentId == documentId).OrderByDescending(v => v.Number).FirstAsync(ct);

    /// <summary>
    /// Freigegeben und damit nicht zu ändern? Dateien ohne Freigabe (Scans, PDFs) zählen nicht dazu: Dort ist jede
    /// Speicherung weiter eine eigene Version.
    /// </summary>
    public static bool IsReleased(DocumentVersion version) => version is { IsDraft: false } && ReleaseRules.Applies(version.FileName);

    /// <summary>
    /// Nimmt den schon abgelegten Inhalt auf. Ein Entwurf behält seine Nummer; Dateien einer Art ohne Freigabe (etwa der
    /// Scan eines unterschriebenen Briefs) überschreiben ihn nie, sondern kommen als eigene Fassung dazu.
    /// </summary>
    internal async Task<DocumentVersion> SaveAsync(DocumentVersion current, DocumentEndpoints.Upload upload, Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        if (!current.IsDraft || !ReleaseRules.Applies(upload.FileName))
        {
            var added = DocumentEndpoints.Version(current.DocumentId, current.Number + 1, upload, userId, now);
            _db.DocumentVersions.Add(added);
            await _processing.EnqueueAsync(upload.Hash, upload.FileName, ct);
            return added;
        }

        var before = current.BlobHash;
        current.BlobHash = upload.Hash;
        current.FileName = upload.FileName;
        current.OriginalName = upload.OriginalName;
        current.ContentType = upload.ContentType;
        current.Size = upload.Size;
        current.CreatedAt = now;
        current.CreatedBy = userId;
        current.Revision++;
        await ReleaseBlobAsync(before, ct);
        await _processing.EnqueueAsync(upload.Hash, upload.FileName, ct);
        return current;
    }

    /// <summary>Gibt einen Verweis auf einen Inhalt zurück; die Datei geht nach dem Speichern, wenn es der letzte war.</summary>
    public async Task ReleaseBlobAsync(string hash, CancellationToken ct) =>
        _unused.AddRange(await _blobs.ReleaseAsync(new Dictionary<string, int> { [hash] = 1 }, ct));

    /// <summary>Neue Fassung mit demselben Inhalt wie die freigegebene.</summary>
    public async Task<DocumentVersion> CopyAsync(DocumentVersion released, Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(released);
        (await _db.Blobs.FirstAsync(b => b.Hash == released.BlobHash, ct)).RefCount++;
        var copy = DocumentEndpoints.Version(released.DocumentId, released.Number + 1,
            new DocumentEndpoints.Upload(released.FileName, released.ContentType, released.BlobHash, released.Size, null) { OriginalName = released.OriginalName }, userId, now);
        _db.DocumentVersions.Add(copy);
        return copy;
    }
}
