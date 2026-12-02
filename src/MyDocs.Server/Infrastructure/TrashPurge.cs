using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Files;
using MyDocs.Shared.Audit;

namespace MyDocs.Server.Infrastructure;

/// <summary>
/// Leert den Papierkorb (30): Objekte und Dokumente, die länger als 30 Tage gelöscht sind, verschwinden endgültig, mit
/// Versionen, Freigaben, Historie und Suchtext. Dokumente ohne Objekt verschwinden mit, außer sie liegen im Posteingang. Eine verschlüsselte Datei wird
/// erst entfernt, wenn keine Version mehr auf sie verweist (99). Der Eintrag im Audit-Log bleibt ohne Inhalt.
/// </summary>
public sealed partial class TrashPurge(IServiceProvider services, TimeProvider time, Documents.VersionThinning thinning, ILogger<TrashPurge> logger) : BackgroundService
{
    public static readonly TimeSpan RetentionPeriod = TimeSpan.FromDays(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var delay = TimeSpan.FromMinutes(1);
        while (await WaitAsync(delay, stoppingToken))
        {
            delay = TimeSpan.FromHours(24);
            try
            {
                await PurgeAsync(stoppingToken);
                // Ausdünnen (250) im selben Lauf, damit nie zwei Dienste zugleich Referenzen auf Dateien zählen.
                await thinning.RunAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                LogFailed(logger, exception);
            }
        }
    }

    /// <summary>Wartet; beim Herunterfahren false statt einer Ausnahme.</summary>
    private async Task<bool> WaitAsync(TimeSpan delay, CancellationToken ct)
    {
        try
        {
            await Task.Delay(delay, time, ct);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>Ein Durchlauf; liefert die Zahl endgültig gelöschter Objekte und Dokumente.</summary>
    public async Task<(int Objects, int Documents)> PurgeAsync(CancellationToken ct)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyDocsDbContext>();
        var blobs = scope.ServiceProvider.GetRequiredService<BlobStore>();
        var audit = scope.ServiceProvider.GetRequiredService<AuditLog>();
        var cutoff = time.GetUtcNow() - RetentionPeriod;

        var objects = await db.Objects.Where(o => o.IsDeleted && o.DeletedAt < cutoff).ToListAsync(ct);
        db.Objects.RemoveRange(objects);
        await db.SaveChangesAsync(ct);

        var documents = await db.Documents
            .Where(d => (d.IsDeleted && d.DeletedAt < cutoff) || (!d.InInbox && !db.DocumentObjects.Any(l => l.DocumentId == d.Id)))
            .ToListAsync(ct);
        var ids = documents.Select(d => d.Id).ToList();
        var versions = await db.DocumentVersions.Where(v => ids.Contains(v.DocumentId)).ToListAsync(ct);
        db.DocumentVersions.RemoveRange(versions);
        // Bilder aus dem Editor (194) gehen mit dem Dokument.
        var attachments = await db.DocumentAttachments.Where(a => ids.Contains(a.DocumentId)).ToListAsync(ct);
        db.DocumentAttachments.RemoveRange(attachments);
        db.Documents.RemoveRange(documents);
        var hashes = versions.Select(v => v.BlobHash).Concat(attachments.Select(a => a.BlobHash))
            .GroupBy(h => h).ToDictionary(g => g.Key, g => g.Count());
        var unused = await blobs.ReleaseAsync(hashes, ct);
        if (objects.Count + documents.Count > 0)
        {
            audit.Add(AuditActions.TrashPurged, actor: Guid.Empty, details: $"{objects.Count} Einträge, {documents.Count} Dokumente");
        }

        await db.SaveChangesAsync(ct);
        foreach (var hash in unused)
        {
            blobs.Delete(hash);
        }

        if (objects.Count + documents.Count > 0)
        {
            LogPurged(logger, objects.Count, documents.Count);
        }

        return (objects.Count, documents.Count);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Papierkorb geleert: {Objects} Einträge, {Documents} Dokumente.")]
    private static partial void LogPurged(ILogger logger, int objects, int documents);

    [LoggerMessage(Level = LogLevel.Error, Message = "Leeren des Papierkorbs fehlgeschlagen.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
