using System.Collections.Concurrent;

namespace MyDocs.Server.Infrastructure.Pdf;

/// <summary>
/// Entwurfs-PDFs des Kapiteleditors (199) für kurze Zeit im Speicher: Der Editor lässt das PDF erzeugen (und bekommt
/// einen Fehler als Meldung), der Vorschaudialog lädt es danach über eine normale Adresse. So zeigt jeder Browser das
/// PDF wie die übrige Vorschau; eine Blob-URL zeigt Safari unter der CSP der App nicht an. Je Dokument und Person gilt
/// nur der letzte Entwurf.
/// </summary>
public sealed class DraftPreviews(TimeProvider time)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<Guid, Entry> entries = new();

    public Guid Add(Guid documentId, Guid userId, byte[] pdf, string fileName)
    {
        var now = time.GetUtcNow();
        foreach (var (token, entry) in entries)
        {
            if (entry.Expires <= now || (entry.DocumentId == documentId && entry.UserId == userId))
            {
                entries.TryRemove(token, out _);
            }
        }

        var id = Guid.NewGuid();
        entries[id] = new Entry(documentId, userId, pdf, fileName, now + Lifetime);
        return id;
    }

    /// <summary>Nur für die Person und das Dokument, für die der Entwurf erzeugt wurde, und nur bis zum Ablauf.</summary>
    public (byte[] Pdf, string FileName)? Find(Guid token, Guid documentId, Guid userId) =>
        entries.TryGetValue(token, out var entry) && entry.DocumentId == documentId && entry.UserId == userId && entry.Expires > time.GetUtcNow()
            ? (entry.Pdf, entry.FileName)
            : null;

    private sealed record Entry(Guid DocumentId, Guid UserId, byte[] Pdf, string FileName, DateTimeOffset Expires);
}
