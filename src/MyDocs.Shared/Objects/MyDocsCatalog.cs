using MyCommon.Catalog;

namespace MyDocs.Shared.Objects;

/// <summary>
/// Was myDocs vom Katalog nutzt (76): die gemeinsamen Bereiche und Typen und die Zusatztypen nur für myDocs (7) in den
/// Bereichen ab 15. Die Bereiche nur für den Notfall (11 Persönliche Wünsche, 12 Checkliste) bleiben in myLife (64),
/// ebenso das eigene Datenblatt (<c>profile</c>): Personen führt myDocs selbst (77).
/// </summary>
public static class MyDocsCatalog
{
    public static IReadOnlyList<int> AreasOnlyInMyLife { get; } = [11, ObjectCatalog.ChecklistArea];

    public static IReadOnlyList<string> TypesOnlyInMyLife { get; } = ["profile"];

    /// <summary>Alle Typen in der Reihenfolge des Katalogs: die gemeinsamen, dann die Zusatztypen (7).</summary>
    private static readonly IReadOnlyList<ObjectTypeDefinition> AllTypes = [.. ObjectCatalog.Types, .. ObjectCatalog.MyDocsTypes];

    private static readonly Dictionary<string, ObjectTypeDefinition> ByKey = AllTypes.ToDictionary(t => t.Key, StringComparer.Ordinal);

    /// <summary>Bereiche in der Reihenfolge der Navigation: die Zusatzbereiche vor den Ablageorten, die alle anderen nutzen.</summary>
    public static IReadOnlyList<AreaDefinition> Areas { get; } =
    [
        .. ObjectCatalog.Areas.Where(a => a.IsAvailable && !AreasOnlyInMyLife.Contains(a.Number) && a.Number != ObjectCatalog.LocationArea),
        .. ObjectCatalog.MyDocsAreas,
        .. ObjectCatalog.Areas.Where(a => a.Number == ObjectCatalog.LocationArea),
    ];

    public static IEnumerable<ObjectTypeDefinition> TypesIn(int area) =>
        AllTypes.Where(t => t.Area == area && IsAvailable(t));

    public static bool IsAvailable(ObjectTypeDefinition type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return !AreasOnlyInMyLife.Contains(type.Area) && !TypesOnlyInMyLife.Contains(type.Key);
    }

    /// <summary>Typ, den myDocs führt; null für unbekannte oder nur in myLife geführte Typen.</summary>
    public static ObjectTypeDefinition? Find(string? key) => Lookup(key) is { } type && IsAvailable(type) ? type : null;

    /// <summary>Jeder bekannte Typ, auch einer nur für myLife; für Anzeigen zu gespeicherten Einträgen.</summary>
    public static ObjectTypeDefinition? Lookup(string? key) => key is not null && ByKey.TryGetValue(key, out var type) ? type : null;

    /// <summary>Darf ein Eintrag dieses Typs nach myLife (57)? Zusatztypen nie (7).</summary>
    public static bool GoesToMyLife(string? key) => Find(key) is { MyLifeRelevant: true };

    /// <summary>Prüft Titel und Felder. Schlüssel: Feldschlüssel bzw. <c>title</c>.</summary>
    public static Dictionary<string, string> Validate(ObjectTypeDefinition type, ObjectData data)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(data);
        var errors = FieldValues.ValidateFields(type, data);
        if (string.IsNullOrWhiteSpace(data.Title))
        {
            errors["title"] = "required";
        }
        else if (data.Title.Length > 200)
        {
            errors["title"] = "too-long";
        }

        if (data.Notes is { Length: > FieldValues.MaxLongTextLength })
        {
            errors["notes"] = "too-long";
        }

        if (data.ReminderWeeks is { } weeks && !ContractTerms.ReminderWeeks.Contains(weeks))
        {
            errors["reminderWeeks"] = "invalid";
        }

        if (data.Prices.Count > ContractPrices.MaxEntries || data.Prices.Any(p => p.Amount < 0) || data.Prices.DistinctBy(p => p.From).Count() != data.Prices.Count)
        {
            errors[ContractPrices.CostField] = "invalid";
        }

        return errors;
    }
}
