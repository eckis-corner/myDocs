using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Api;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Files;
using MyDocs.Server.Infrastructure.Search;
using MyDocs.Server.Infrastructure.Settings;
using MyDocs.Shared.Admin;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;

namespace MyDocs.Server.Infrastructure.Documents;

/// <summary>
/// Ausdünnen alter Versionen (27, 250), einmal täglich mit dem Papierkorb, nur wenn der Administrator es eingeschaltet hat.
/// Jünger als „alles behalten“ bleibt jede Version, bis „je Tag“ die letzte Version jedes Tages, danach die letzte jedes
/// Monats. Immer bleiben die erste und die aktuelle Version, freigegebene Fassungen (310) sowie Versionen mit Änderungsnotiz. Ganz ausgenommen sind
/// Dokumente mit dauerhafter Aufbewahrung, ausgecheckte Dokumente, Dokumente im Papierkorb und Markdown-Dokumente aus dem
/// Editor, deren Fassungen das Änderungsverzeichnis bilden. Eine verschlüsselte Datei verschwindet erst, wenn keine Version
/// mehr auf sie verweist.
/// </summary>
public sealed partial class VersionThinning(IServiceProvider services, SettingsStore settings, TimeProvider time, ILogger<VersionThinning> logger)
{
    /// <summary>Nummern der Versionen, die nach der Regel wegfallen, aufsteigend.</summary>
    public static List<int> Plan(IReadOnlyCollection<DocumentVersion> versions, DateTimeOffset now, VersionThinningDto rule)
    {
        ArgumentNullException.ThrowIfNull(versions);
        ArgumentNullException.ThrowIfNull(rule);
        if (versions.Count < 3)
        {
            return [];
        }

        var first = versions.Min(v => v.Number);
        var latest = versions.Max(v => v.Number);
        var keepAll = TimeSpan.FromDays(rule.KeepAllDays);
        var daily = TimeSpan.FromDays(rule.DailyUntilDays);
        var drop = new List<int>();
        // Je Tag bzw. Monat bleibt die neueste Version; die übrigen fallen weg, außer sie sind geschützt.
        foreach (var bucket in versions.Where(v => now - v.CreatedAt > keepAll).GroupBy(v => Bucket(v.CreatedAt, now - v.CreatedAt > daily)))
        {
            drop.AddRange(bucket.OrderByDescending(v => v.Number).Skip(1)
                .Where(v => v.Number != first && v.Number != latest && string.IsNullOrWhiteSpace(v.Note) && v.ReleasedAt is null)
                .Select(v => v.Number));
        }

        drop.Sort();
        return drop;
    }

    private static string Bucket(DateTimeOffset at, bool monthly) =>
        monthly ? $"m{at.UtcDateTime:yyyy-MM}" : $"d{at.UtcDateTime:yyyy-MM-dd}";

    /// <summary>Der tägliche Lauf: nichts, solange das Ausdünnen aus ist.</summary>
    public async Task<VersionThinningPreviewDto> RunAsync(CancellationToken ct)
    {
        var rule = (await settings.GetAsync(ct)).Thinning;
        return rule.Enabled && AdminSettingsValidation.IsValid(rule) ? await ThinAsync(rule, apply: true, ct) : new VersionThinningPreviewDto(0, 0, 0);
    }

    /// <summary>Wendet die Regel an oder zählt nur (Vorschau in den Einstellungen).</summary>
    public async Task<VersionThinningPreviewDto> ThinAsync(VersionThinningDto rule, bool apply, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(rule);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyDocsDbContext>();
        var now = time.GetUtcNow();
        var candidates = await db.DocumentVersions.GroupBy(v => v.DocumentId).Where(g => g.Count() > 2).Select(g => g.Key).ToListAsync(ct);
        var documents = await db.Documents
            .Where(d => candidates.Contains(d.Id) && !d.IsDeleted && !(d.LockedBy != null && d.LockExpiresAt > now))
            .ToListAsync(ct);
        var ids = documents.Select(d => d.Id).ToList();
        var versions = (await db.DocumentVersions.Where(v => ids.Contains(v.DocumentId)).ToListAsync(ct)).ToLookup(v => v.DocumentId);
        var linked = (await (from l in db.DocumentObjects
                             join o in db.Objects on l.ObjectId equals o.Id
                             where ids.Contains(l.DocumentId)
                             select new { l.DocumentId, Object = o }).ToListAsync(ct)).ToLookup(x => x.DocumentId, x => x.Object);

        var kinds = await Templates.DocumentSettingsStore.KindsAsync(db, ct);
        var removed = new List<DocumentVersion>();
        var affected = new List<(Document Document, List<int> Numbers)>();
        foreach (var document in documents)
        {
            var own = versions[document.Id].ToList();
            if (own.Any(v => v.FileName.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
                || Retention.Until(document, [.. linked[document.Id]], kinds) == RetentionRules.Forever)
            {
                continue;
            }

            var numbers = Plan(own, now, rule);
            if (numbers.Count > 0)
            {
                removed.AddRange(own.Where(v => numbers.Contains(v.Number)));
                affected.Add((document, numbers));
            }
        }

        var result = new VersionThinningPreviewDto(affected.Count, removed.Count, removed.Sum(v => v.Size));
        if (!apply || removed.Count == 0)
        {
            return result;
        }

        var blobs = scope.ServiceProvider.GetRequiredService<BlobStore>();
        var audit = scope.ServiceProvider.GetRequiredService<AuditLog>();
        db.DocumentVersions.RemoveRange(removed);
        var unused = await blobs.ReleaseAsync(removed.GroupBy(v => v.BlobHash).ToDictionary(g => g.Key, g => g.Count()), ct);
        foreach (var (document, numbers) in affected)
        {
            audit.Add(AuditActions.DocumentVersionsThinned, actor: Guid.Empty, owner: await DocumentEndpoints.OwnerAsync(db, document.Id, ct),
                documentId: document.Id, title: document.Title, details: string.Join(", ", numbers));
        }

        await db.SaveChangesAsync(ct);
        // Der Suchtext enthält die Dateinamen aller Versionen.
        foreach (var (document, _) in affected)
        {
            await SearchIndex.UpdateAsync(db, document, ct);
        }

        await db.SaveChangesAsync(ct);
        foreach (var hash in unused)
        {
            blobs.Delete(hash);
        }

        LogThinned(logger, result.Versions, result.Documents);
        return result;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Versionen ausgedünnt: {Versions} Versionen aus {Documents} Dokumenten.")]
    private static partial void LogThinned(ILogger logger, int versions, int documents);
}
