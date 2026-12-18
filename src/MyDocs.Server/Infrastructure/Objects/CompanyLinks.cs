using Microsoft.EntityFrameworkCore;
using MyCommon.Catalog;
using MyDocs.Server.Data;
using MyDocs.Shared.Objects;

namespace MyDocs.Server.Infrastructure.Objects;

/// <summary>
/// Verknüpfte Felder (284): Ablageorte (143) und Firmen tragen den Namen als Text und die ID unter <c>Locations</c>.
/// Hier werden Verknüpfungen beim Speichern geprüft, Freitext mit einer gleichnamigen Firma verknüpft und eine
/// Umbenennung in die Felder der verknüpften Einträge getragen.
/// </summary>
internal static class CompanyLinks
{
    /// <summary>Art der Einträge, auf die ein Feld verknüpft; null bei Feldern ohne Verknüpfung.</summary>
    public static string? TargetType(FieldDefinition field) => field.Type switch
    {
        FieldType.Location => ObjectCatalog.LocationType,
        FieldType.Company => ObjectCatalog.CompanyType,
        _ => null,
    };

    /// <summary>
    /// Verknüpfungen bereinigen: nur auf Felder der Art, nur auf vorhandene Einträge der passenden Art; der Text folgt dem
    /// Namen. Eine Verknüpfung auf einen Eintrag im Papierkorb bleibt, damit sie nach dem Wiederherstellen wieder gilt.
    /// Firmenfelder mit Freitext werden mit einer Firma gleichen Namens verknüpft (Groß-/Kleinschreibung egal).
    /// </summary>
    public static async Task NormalizeAsync(MyDocsDbContext db, ObjectTypeDefinition type, ObjectData data, CancellationToken ct)
    {
        var fields = type.Fields.Where(f => TargetType(f) is not null).ToDictionary(f => f.Key, StringComparer.Ordinal);
        var ids = data.Locations.Values.ToList();
        var targets = fields.Count == 0
            ? []
            : await db.Objects.Where(o => ids.Contains(o.Id) || (!o.IsDeleted && o.TypeKey == ObjectCatalog.CompanyType))
                .Select(o => new { o.Id, o.TypeKey, o.Title, o.IsDeleted }).ToListAsync(ct);
        foreach (var (key, id) in data.Locations.ToList())
        {
            var target = fields.TryGetValue(key, out var field) ? targets.FirstOrDefault(t => t.Id == id && t.TypeKey == TargetType(field)) : null;
            if (target is null)
            {
                data.Locations.Remove(key);
            }
            else
            {
                data.Set(key, target.Title);
            }
        }

        foreach (var field in fields.Values.Where(f => f.Type == FieldType.Company && !data.Locations.ContainsKey(f.Key)))
        {
            var text = data.Get(field.Key);
            if (text.Length > 0 && targets.FirstOrDefault(t => !t.IsDeleted && t.TypeKey == ObjectCatalog.CompanyType && Same(t.Title, text)) is { } company)
            {
                data.SetLocation(field.Key, company.Id, company.Title);
            }
        }
    }

    /// <summary>Neuer Name eines Ablageorts oder einer Firma: in die Felder aller verknüpften Einträge übernehmen, mit Historie.</summary>
    public static async Task PropagateRenameAsync(MyDocsDbContext db, DocObject renamed, string oldTitle, Guid actor, DateTimeOffset at, CancellationToken ct)
    {
        if (renamed.TypeKey is not (ObjectCatalog.LocationType or ObjectCatalog.CompanyType) || renamed.Title == oldTitle)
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
