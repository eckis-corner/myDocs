using MyCommon.Catalog;
using MyCommon.Ui;
using MyDocs.Shared.Objects;

namespace MyDocs.UI.Services;

/// <summary>Kurzinfo eines Eintrags für Listen: zwei wichtige Angaben.</summary>
public static class EntrySummary
{
    /// <summary>Arten, bei denen andere Angaben wichtiger sind als Pflicht- und Auswahlfelder.</summary>
    private static readonly Dictionary<string, string[]> Preferred = new(StringComparer.Ordinal)
    {
        ["service"] = ["ports", "serviceAddress"],
    };

    /// <param name="except">Felder, die schon anders zu sehen sind, etwa die Verknüpfung selbst; dann fehlt auch, was nur den Titel wiederholt.</param>
    public static string Of(ObjectSummaryDto item, CatalogText catalog, ObjectDirectory directory, IReadOnlyCollection<FieldDefinition>? except = null)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(directory);
        if (MyDocsCatalog.Find(item.TypeKey) is not { } type)
        {
            return string.Empty;
        }

        var values = new ObjectData { Fields = item.Fields };
        var preferred = Preferred.GetValueOrDefault(type.Key) ?? [];
        return string.Join(" · ", type.Fields
            .Where(f => f.Type is not (FieldType.LongText or FieldType.Reference) && values.Get(f.Key).Length > 0 && (except is null || (!except.Contains(f) && values.Get(f.Key) != item.ReferenceName)))
            .OrderByDescending(f => preferred.Contains(f.Key))
            .ThenByDescending(f => f.Required || f.Type == FieldType.Choice)
            .Take(2)
            .Select(f => catalog.Display(f, values.Get(f.Key), directory.TitleOf)));
    }
}
