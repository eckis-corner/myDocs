using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Api;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Objects;

namespace MyDocs.Server.Infrastructure.Documents;

/// <summary>
/// Archiv (259): Dokumente, die nicht mehr aktuell sind. Von Hand hineingelegt, oder von selbst, solange alle ihre Einträge
/// in einem Zustand aus <see cref="LifecycleStates.ArchivesDocuments"/> sind. Läuft einer wieder, ist das Dokument wieder aktuell.
/// </summary>
internal static class DocumentArchive
{
    private static readonly List<string> EndedStates = [.. LifecycleStates.ArchivesDocuments];

    /// <param name="linked">Alle Einträge des Dokuments, auch solche, die der Aufrufer nicht sieht.</param>
    public static bool IsArchived(Document document, IEnumerable<DocObject> linked)
    {
        var live = linked.Where(o => !o.IsDeleted).ToList();
        return document.ArchivedAt is not null || (live.Count > 0 && live.All(o => o.LifecycleState is { } state && LifecycleStates.ArchivesDocuments.Contains(state)));
    }

    /// <summary>Dasselbe als Abfrage.</summary>
    public static Expression<Func<Document, bool>> IsArchived(MyDocsDbContext db) => d =>
        d.ArchivedAt != null
        || (db.DocumentObjects.Any(l => l.DocumentId == d.Id && db.Objects.Any(o => o.Id == l.ObjectId && !o.IsDeleted))
            && !db.DocumentObjects.Any(l => l.DocumentId == d.Id
                && db.Objects.Any(o => o.Id == l.ObjectId && !o.IsDeleted && (o.LifecycleState == null || !EndedStates.Contains(o.LifecycleState)))));

    /// <summary>Dokumente im Archiv oder Papierkorb, die der Aufrufer sehen darf (26).</summary>
    public static async Task<List<ShelfDocumentDto>> ShelfAsync(MyDocsDbContext db, ObjectAccess access, Caller caller, bool trash, ShelfFilter filter, CancellationToken ct)
    {
        var visible = access.Visible(caller);
        if (filter.ObjectId is { } objectId)
        {
            visible = visible.Where(o => o.Id == objectId);
        }

        if (filter.Area is { } area)
        {
            var types = MyDocsCatalog.TypesIn(area).Select(t => t.Key).ToList();
            visible = visible.Where(o => types.Contains(o.TypeKey));
        }

        var visibleIds = visible.Select(o => o.Id);
        // Verworfenes aus dem Posteingang gehört zu keinem Eintrag; sichtbar wie dort (142).
        var inbox = trash && caller.IsMember && filter.ObjectId is null && filter.Area is null;
        var person = caller.PersonId;
        var query = db.Documents.Where(d => d.IsDeleted == trash
            && (db.DocumentObjects.Any(l => l.DocumentId == d.Id && visibleIds.Contains(l.ObjectId))
                || (inbox && d.InInbox && (d.InboxPersonId == null || (person != null && d.InboxPersonId == person)))));
        if (!trash)
        {
            query = query.Where(IsArchived(db));
        }

        if (filter.TaxYear is { } year)
        {
            // Wie auf der Seite „Steuern“: eigenes Steuerjahr, sonst das des Eintrags.
            var entries = (await access.Visible(caller).Where(o => TaxEndpoints.EntryTypes.Contains(o.TypeKey)).ToListAsync(ct))
                .Where(o => TaxEndpoints.YearOf(o) == year).Select(o => o.Id).ToList();
            query = query.Where(d => d.TaxYear == year || (d.TaxYear == null && db.DocumentObjects.Any(l => l.DocumentId == d.Id && entries.Contains(l.ObjectId))));
        }

        if (filter.TaxCategory is { } category)
        {
            query = query.Where(d => d.TaxYear != null && (d.TaxCategory ?? TaxCategories.Other) == category);
        }

        if (filter.Kind is { } kind)
        {
            query = query.Where(d => d.Kind == kind);
        }

        if (filter.Query?.Trim() is { Length: > 0 } text)
        {
            text = text[..Math.Min(text.Length, 200)];
            long? number = DocumentNumbers.TryParse(text, out var parsed) ? parsed : null;
            var pattern = "%" + text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal) + "%";
            query = query.Where(d => (number != null && d.Number == number) || EF.Functions.ILike(d.Title, pattern)
                || (d.SearchText != null && EF.Functions.ILike(d.SearchText, pattern)) || (d.ContentText != null && EF.Functions.ILike(d.ContentText, pattern)));
        }

        // Ohne den erkannten Text; der kann je Dokument sehr lang sein.
        var documents = await query.OrderByDescending(d => d.DeletedAt).ThenByDescending(d => d.DocumentDate).ThenBy(d => d.Title)
            .Select(d => new { d.Id, d.Number, d.Title, d.Kind, d.DocumentDate, d.InInbox, d.ArchivedAt, d.DeletedAt }).ToListAsync(ct);
        var ids = documents.Select(d => d.Id).ToList();
        var links = await db.DocumentObjects.Where(l => ids.Contains(l.DocumentId)).ToListAsync(ct);
        var linkedIds = links.Select(l => l.ObjectId).Distinct().ToList();
        var objects = await access.Visible(caller).Where(o => linkedIds.Contains(o.Id)).ToDictionaryAsync(o => o.Id, ct);
        await access.RecordForeignAccessAsync(caller, objects.Values, trash ? "trash" : "archive", ct);
        var editable = new HashSet<Guid>();
        foreach (var item in objects.Values)
        {
            if (await access.CanEditAsync(caller, item, ct))
            {
                editable.Add(item.Id);
            }
        }

        var versions = (await db.DocumentVersions.Where(v => ids.Contains(v.DocumentId))
                .Select(v => new { v.DocumentId, v.Number, v.FileName, v.ContentType, v.BlobHash, v.IsDraft }).ToListAsync(ct))
            .GroupBy(v => v.DocumentId).ToDictionary(g => g.Key, g => g.MaxBy(v => v.Number)!);
        var hashes = versions.Values.Select(v => v.BlobHash).Distinct().ToList();
        var pdfs = (await db.BlobDerivatives.Where(d => hashes.Contains(d.SourceHash) && d.Kind == DerivativeKinds.Pdf).Select(d => d.SourceHash).ToListAsync(ct)).ToHashSet();
        var byDocument = links.Where(l => objects.ContainsKey(l.ObjectId)).ToLookup(l => l.DocumentId, l => objects[l.ObjectId]);
        return [.. documents.Where(d => versions.ContainsKey(d.Id)).Select(d =>
        {
            var version = versions[d.Id];
            return new ShelfDocumentDto(d.Id, DocumentNumbers.Format(d.Number), d.Title, d.Kind, d.DocumentDate, version.FileName, version.ContentType,
                pdfs.Contains(version.BlobHash) ? "application/pdf" : Previews.InlineTypes.Contains(version.ContentType) ? version.ContentType : null,
                [.. byDocument[d.Id].OrderBy(o => o.Title, StringComparer.CurrentCultureIgnoreCase).Select(o => new DocumentObjectRefDto(o.Id, o.Title, o.TypeKey))],
                d.InInbox || byDocument[d.Id].Any(o => editable.Contains(o.Id)), d.ArchivedAt is not null, d.DeletedAt)
            { Status = ReleaseRules.StateOf(version.FileName, version.IsDraft) };
        })];
    }
}
