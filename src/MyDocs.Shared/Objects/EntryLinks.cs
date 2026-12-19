using MyCommon.Catalog;

namespace MyDocs.Shared.Objects;

/// <summary>Verknüpfungen aus Sicht des Ziels (308): über welche Felder ein Eintrag hierher verweist und welche Arten es können.</summary>
public static class EntryLinks
{
    /// <summary>Felder, über die <paramref name="item"/> auf <paramref name="target"/> verweist; ausgeblendete zählen nicht.</summary>
    public static IReadOnlyList<FieldDefinition> Between(ObjectSummaryDto item, Guid target)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (MyDocsCatalog.Lookup(item.TypeKey) is not { } type)
        {
            return [];
        }

        var values = new ObjectData { Fields = item.Fields };
        return [.. type.Fields.Where(f => FieldValues.IsVisible(f, values)
            && (f.Type == FieldType.Reference ? Guid.TryParse(values.Get(f.Key), out var id) && id == target : item.Locations.GetValueOrDefault(f.Key) == target))];
    }

    /// <summary>Alle Felder aller Arten, in denen ein Eintrag der Art <paramref name="typeKey"/> stehen kann.</summary>
    public static IReadOnlyList<(ObjectTypeDefinition Type, FieldDefinition Field)> To(string typeKey) =>
        [.. MyDocsCatalog.Areas.SelectMany(a => MyDocsCatalog.TypesIn(a.Number)).SelectMany(t => t.Fields.Where(f => Accepts(f, typeKey)).Select(f => (t, f)))];

    public static bool Accepts(FieldDefinition field, string typeKey)
    {
        ArgumentNullException.ThrowIfNull(field);
        return field.Type == FieldType.Reference ? field.ReferenceTypes.Contains(typeKey) : field.LinkTypes.Contains(typeKey);
    }

    /// <summary>
    /// Trägt <paramref name="target"/> in das Feld eines neuen Eintrags ein. Hängt das Feld an einer Auswahl (das Fahrzeug an der
    /// KFZ-Versicherung), wird auch sie gesetzt.
    /// </summary>
    public static void Set(ObjectData data, FieldDefinition field, ObjectSummaryDto target)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(target);
        if (field.VisibleWhen is { } condition)
        {
            data.Set(condition.FieldKey, condition.Values[0]);
        }

        if (field.Type == FieldType.Reference)
        {
            data.Set(field.Key, target.Id.ToString());
        }
        else
        {
            data.SetLocation(field.Key, target.Id, target.Title);
        }
    }
}
