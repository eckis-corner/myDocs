using System.Text.Json.Serialization;

namespace MyDocs.Shared.Admin;

/// <summary>
/// Regel für den Posteingang (254): Passt ein Dokument im Posteingang (Kanal und Stichwörter), setzt sie Titel,
/// Dokumentart und den Posteingang einer Person und schlägt Einträge und eine Steuerkategorie (255) vor. Bedingungen gelten zusammen; leer heißt
/// „egal“, aber mindestens eine Bedingung und eine Wirkung sind nötig.
/// </summary>
public sealed record InboxRuleDto
{
    public Guid Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public bool Enabled { get; init; } = true;

    /// <summary>Eingangskanal (<see cref="MyDocs.Shared.Documents.DocumentSources"/>); null für alle.</summary>
    public string? Source { get; init; }

    /// <summary>Gesucht in Titel, Herkunft (Betreff), Dateinamen und erkanntem Text; ohne Groß-/Kleinschreibung.</summary>
    public List<string> Keywords { get; init; } = [];

    /// <summary>true: alle Stichwörter müssen vorkommen; false: eines genügt.</summary>
    public bool AllKeywords { get; init; } = true;

    /// <summary>Neuer Titel; null lässt ihn.</summary>
    public string? Title { get; init; }

    /// <summary>Dokumentart; null lässt sie.</summary>
    public string? Kind { get; init; }

    /// <summary>
    /// Steuerkategorie (<see cref="MyDocs.Shared.Documents.TaxCategories"/>); null lässt sie. Wird zum Steuervorschlag (207)
    /// mit Vorrang vor den Stichwörtern; das Jahr kommt wie dort aus dem Text oder dem Datum.
    /// </summary>
    public string? TaxCategory { get; init; }

    /// <summary>Vorgeschlagene Einträge; in der Zuordnung schon ausgewählt.</summary>
    public List<Guid> ObjectIds { get; init; } = [];

    /// <summary>
    /// Automatisch zuordnen (258): Passt die Regel, kommt das Dokument ohne Rückfrage an ihre Einträge und verlässt den
    /// Posteingang. Nur mit mindestens einem Eintrag.
    /// </summary>
    public bool AutoAssign { get; init; }

    /// <summary>Nur zur Anzeige: Titel der Einträge, vom Server ergänzt; gelöschte fehlen.</summary>
    public Dictionary<Guid, string> ObjectTitles { get; init; } = [];

    /// <summary>Älteres Format mit einem Eintrag; der Server übernimmt ihn beim Lesen in <see cref="ObjectIds"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? ObjectId { get; init; }

    /// <summary>Die Einträge samt einem Eintrag aus dem älteren Format, ohne doppelte.</summary>
    public InboxRuleDto WithObjectIds() => this with { ObjectIds = [.. ObjectIds.Concat(ObjectId is { } id ? [id] : []).Distinct()], ObjectId = null };

    /// <summary>Dokumente aus dem Posteingang des Haushalts gehen in den Posteingang dieser Person; null lässt sie.</summary>
    public Guid? PersonId { get; init; }
}

/// <summary>Ergebnis von „Jetzt auf den Posteingang anwenden“ (258): zugeordnete und sonst geänderte Dokumente.</summary>
public sealed record InboxRulesAppliedDto(int Assigned, int Changed);

/// <summary>Alle Regeln in ihrer Reihenfolge, als JSON in <c>system_settings</c>.</summary>
public sealed record InboxRuleSettingsDto
{
    public List<InboxRuleDto> Rules { get; init; } = [];
}

/// <summary>
/// Platzhalter im Titel einer Regel (256), ersetzt mit dem Eingangsdatum des Dokuments (258): <c>{JJJJ}</c> Jahr,
/// <c>{JJ}</c> Jahr zweistellig, <c>{MM}</c> Monat, <c>{TT}</c> Tag, <c>{VORJAHR}</c> das Jahr davor (257); dazu englisch
/// <c>{YYYY}</c>, <c>{YY}</c>, <c>{DD}</c>, <c>{LASTYEAR}</c>.
/// Groß- und Kleinschreibung egal; unbekannte Platzhalter bleiben stehen.
/// </summary>
public static class InboxRuleTitles
{
    public static string Fill(string template, DateOnly date)
    {
        ArgumentNullException.ThrowIfNull(template);
        return System.Text.RegularExpressions.Regex.Replace(template, @"\{(jjjj|yyyy|jj|yy|mm|tt|dd|vorjahr|lastyear)\}", m => m.Groups[1].Value.ToLowerInvariant() switch
        {
            "jjjj" or "yyyy" => date.ToString("yyyy", System.Globalization.CultureInfo.InvariantCulture),
            "vorjahr" or "lastyear" => (date.Year - 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
            "jj" or "yy" => date.ToString("yy", System.Globalization.CultureInfo.InvariantCulture),
            "mm" => date.ToString("MM", System.Globalization.CultureInfo.InvariantCulture),
            _ => date.ToString("dd", System.Globalization.CultureInfo.InvariantCulture),
        }, System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    }
}

public static class InboxRuleLimits
{
    public const int MaxRules = 100;
    public const int MaxKeywords = 20;
    public const int MaxKeywordLength = 100;
    public const int MaxNameLength = 100;
    public const int MaxTitleLength = 200;
    public const int MaxObjects = 20;

    /// <summary>Kürzere Stichwörter träfen fast jeden Brief.</summary>
    public const int MinKeywordLength = 3;
}

/// <summary>Fehler beim Speichern der Regeln; Texte unter <c>InboxRuleError_{Code}</c>. Das Detail nennt die Regel.</summary>
public static class InboxRuleErrors
{
    public const string TooMany = "too-many";
    public const string NameRequired = "name-required";
    public const string NeedsCondition = "needs-condition";
    public const string NeedsAction = "needs-action";
    public const string InvalidSource = "invalid-source";
    public const string InvalidKeyword = "invalid-keyword";
    public const string InvalidTitle = "invalid-title";
    public const string InvalidKind = "invalid-kind";
    public const string InvalidTaxCategory = "invalid-tax-category";
    public const string InvalidObject = "invalid-object";
    public const string InvalidPerson = "invalid-person";
}
