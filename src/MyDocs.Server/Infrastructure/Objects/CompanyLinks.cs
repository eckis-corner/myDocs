using Microsoft.EntityFrameworkCore;
using MyCommon.Catalog;
using MyDocs.Server.Data;
using MyDocs.Shared.Objects;

namespace MyDocs.Server.Infrastructure.Objects;

/// <summary>
/// Verknüpfte Felder (284, 306): Ablageorte (143), Firmen und andere Einträge tragen den Namen als Text und die ID unter
/// <c>Locations</c>. Hier werden Verknüpfungen beim Speichern geprüft, Freitext mit einem gleichnamigen Eintrag verknüpft
/// und eine Umbenennung in die Felder der verknüpften Einträge getragen.
/// </summary>
internal static class CompanyLinks
{
    /// <summary>
    /// Verknüpfungen bereinigen: nur auf Felder der Art, nur auf vorhandene Einträge der passenden Art; der Text folgt dem
    /// Namen. Eine Verknüpfung auf einen Eintrag im Papierkorb bleibt, damit sie nach dem Wiederherstellen wieder gilt.
    /// Private Einträge anderer lassen sich nicht neu verknüpfen, sonst stünde ihr Name hier; <paramref name="existing"/> bleibt.
    /// Freitext wird mit einem Eintrag des Haushalts gleichen Namens verknüpft (Groß-/Kleinschreibung egal), außer beim Ablageort.
    /// </summary>
    public static async Task NormalizeAsync(MyDocsDbContext db, ObjectTypeDefinition type, ObjectData data, Guid? person,
        IReadOnlyDictionary<string, Guid>? existing, CancellationToken ct)
    {
        var fields = type.Fields.Where(f => f.LinkTypes.Count > 0).ToDictionary(f => f.Key, StringComparer.Ordinal);
        var ids = data.Locations.Values.ToList();
        var types = fields.Values.SelectMany(f => f.LinkTypes).Distinct().ToList();
        var targets = fields.Count == 0
            ? []
            : await db.Objects.Where(o => ids.Contains(o.Id) || (!o.IsDeleted && o.OwnerPersonId == null && types.Contains(o.TypeKey)))
                .OrderBy(o => o.CreatedAt).Select(o => new { o.Id, o.TypeKey, o.Title, o.IsDeleted, o.OwnerPersonId }).ToListAsync(ct);
        foreach (var (key, id) in data.Locations.ToList())
        {
            var target = fields.TryGetValue(key, out var field)
                ? targets.FirstOrDefault(t => t.Id == id && field.LinkTypes.Contains(t.TypeKey)
                    && (t.OwnerPersonId is null || t.OwnerPersonId == person || existing?.GetValueOrDefault(key) == id))
                : null;
            if (target is null)
            {
                data.Locations.Remove(key);
            }
            else
            {
                data.Set(key, target.Title);
            }
        }

        foreach (var field in fields.Values.Where(f => f.Type != FieldType.Location && !data.Locations.ContainsKey(f.Key)))
        {
            var text = data.Get(field.Key);
            if (text.Length > 0
                && targets.FirstOrDefault(t => !t.IsDeleted && t.OwnerPersonId is null && field.LinkTypes.Contains(t.TypeKey) && Same(t.Title, text)) is { } match)
            {
                data.SetLocation(field.Key, match.Id, match.Title);
            }
        }
    }

    /// <summary>Neuer Name eines Eintrags: in die Felder aller verknüpften Einträge übernehmen, mit Historie.</summary>
    public static async Task PropagateRenameAsync(MyDocsDbContext db, DocObject renamed, string oldTitle, Guid actor, DateTimeOffset at, CancellationToken ct)
    {
        if (renamed.Title == oldTitle)
        {
            return;
        }

        // Die Verknüpfungen stehen in jsonb; im Haushalt sind es wenige Einträge, daher hier gefiltert.
        foreach (var item in (await db.Objects.Where(o => o.Id != renamed.Id).ToListAsync(ct)).Where(o => o.Locations.ContainsValue(renamed.Id)))
        {
            var fields = new Dictionary<string, string>(item.Fields, StringComparer.Ordinal);
            foreach (var key in item.Locations.Where(l => l.Value == renamed.Id).Select(l => l.Key))
            {
                var old = fields.GetValueOrDefault(key);
                if (old == renamed.Title)
                {
                    continue;
                }

                fields[key] = renamed.Title;
                db.ObjectHistory.Add(new ObjectHistoryEntry { ObjectId = item.Id, At = at, ActorId = actor, Field = $"field:{key}", OldValue = old, NewValue = renamed.Title });
            }

            item.Fields = fields;
            Search.SearchIndex.Update(item);
        }
    }

    public static bool Same(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
}
