using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Files;
using MyDocs.Server.Infrastructure.Processing;

namespace MyDocs.Server.Infrastructure.Pdf;

/// <summary>
/// Stempel „ENTWURF“ auf dem PDF eines nicht freigegebenen Dokuments (311). Er entsteht beim ersten Ansehen und bleibt als
/// Ableitung des Inhalts liegen: Die freigegebene und die neue Fassung können denselben Inhalt haben, der Stempel hängt
/// aber an der Fassung. Geht er nicht, gibt es kein PDF; ungestempelt verlässt ein Entwurf myDocs nicht.
/// </summary>
public sealed class DraftStamp(MyDocsDbContext db, BlobStore blobs, IDocumentWorker worker, TimeProvider time)
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    /// <summary>Das gestempelte PDF; null, wenn der Worker es gerade nicht erzeugen kann.</summary>
    public async Task<BlobDerivative?> ForAsync(BlobDerivative pdf, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        // Vorschau und Download können zugleich kommen; gestempelt wird nur einmal.
        await Gate.WaitAsync(ct);
        try
        {
            if (await db.BlobDerivatives.AsNoTracking().FirstOrDefaultAsync(d => d.SourceHash == pdf.SourceHash && d.Kind == DerivativeKinds.DraftPdf, ct) is { } existing)
            {
                return existing;
            }

            var (hash, size) = await worker.StampAsync(new WorkerInput((output, token) => blobs.CopyToAsync(pdf.BlobHash, output, token), pdf.Size),
                stream => blobs.StoreAsync(stream, long.MaxValue, ct), ct);
            var stamped = new BlobDerivative
            {
                SourceHash = pdf.SourceHash, Kind = DerivativeKinds.DraftPdf, BlobHash = hash, ContentType = "application/pdf", Size = size, CreatedAt = time.GetUtcNow(),
            };
            db.BlobDerivatives.Add(stamped);
            await db.SaveChangesAsync(ct);
            return stamped;
        }
        catch (Exception exception) when (exception is WorkerUnavailableException or WorkerRejectedException)
        {
            return null;
        }
        finally
        {
            Gate.Release();
        }
    }
}
