namespace MyDocs.Shared.Documents;

/// <summary>
/// Steuerkategorien (180): grob nach den Anlagen der Einkommensteuererklärung, damit die Seite „Steuern“ so gegliedert
/// ist, wie Steuerberatung und ELSTER fragen. Texte unter <c>TaxCategory_{Schlüssel}</c>. Werte landen in der
/// Datenbank: nur ergänzen.
/// </summary>
public static class TaxCategories
{
    /// <summary>Steuererklärung, Bescheid, Schreiben vom Finanzamt.</summary>
    public const string Assessment = "assessment";

    /// <summary>Lohnsteuerbescheinigung, Werbungskosten (Anlage N).</summary>
    public const string Employment = "employment";

    /// <summary>Renten, Rentenbezugsmitteilung (Anlage R).</summary>
    public const string Pension = "pension";

    /// <summary>Beiträge zu Kranken-, Pflege-, Renten- und anderen Versicherungen (Anlage Vorsorgeaufwand).</summary>
    public const string Provision = "provision";

    /// <summary>Krankheitskosten und andere außergewöhnliche Belastungen.</summary>
    public const string Health = "health";

    /// <summary>Handwerker und haushaltsnahe Dienstleistungen (§ 35a EStG).</summary>
    public const string Household = "household";

    /// <summary>Spenden und Mitgliedsbeiträge.</summary>
    public const string Donations = "donations";

    /// <summary>Kinderbetreuung, Schulgeld, Kindergeld (Anlage Kind).</summary>
    public const string Children = "children";

    /// <summary>Kapitalerträge, Jahressteuerbescheinigung (Anlage KAP).</summary>
    public const string Capital = "capital";

    /// <summary>Vermietung und Verpachtung (Anlage V).</summary>
    public const string Rental = "rental";

    public const string Other = "other";

    public static IReadOnlyList<string> All { get; } =
        [Assessment, Employment, Pension, Provision, Health, Household, Donations, Children, Capital, Rental, Other];

    public static bool IsValid(string? category) => category is null || All.Contains(category);

    /// <summary>Kategorie für Dokumente an einem steuerlich relevanten Eintrag ohne eigene Angabe (Rechnung, Arztrechnung).</summary>
    public static string ForEntry(string typeKey, IReadOnlyDictionary<string, string> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        return typeKey switch
        {
            "medicalBill" => Health,
            "invoice" when fields.GetValueOrDefault("invoiceKind") is "craftsman" or "householdService" => Household,
            "taxYear" => Assessment,
            _ => Other,
        };
    }
}

/// <summary>Regeln zum Steuerjahr eines Dokuments (180).</summary>
public static class TaxYears
{
    public const int Min = 1990;

    /// <summary>Gültig sind Jahre ab 1990 bis zum nächsten Jahr (Vorauszahlungen); null heißt: nicht steuerlich relevant.</summary>
    public static bool IsValid(int? year, DateOnly today) => year is null || (year >= Min && year <= today.Year + 1);

    /// <summary>
    /// Vorschlag, wenn jemand eine Steuerkategorie wählt: das Jahr des Dokumentdatums, sonst das Vorjahr (für das man
    /// meist gerade die Erklärung macht).
    /// </summary>
    public static int Suggest(DateOnly? documentDate, DateOnly today) => documentDate?.Year ?? today.Year - 1;

    /// <summary>Feldwert „Steuerjahr“ bzw. „Jahr“ eines Eintrags als Zahl.</summary>
    public static int? Parse(string? value) =>
        int.TryParse(value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var year) && year >= Min ? year : null;
}

/// <summary>
/// Seite „Steuern“ (180): alle steuerlich relevanten Dokumente eines Jahres aus allen Bereichen, dazu die Einträge des
/// Jahres. <see cref="Years"/> sind die Jahre, für die es etwas gibt, neueste zuerst.
/// </summary>
public sealed record TaxOverviewDto(int Year, IReadOnlyList<int> Years, IReadOnlyList<TaxDocumentDto> Documents, IReadOnlyList<TaxEntryDto> Entries)
{
    /// <summary>Dokumente, die nach Art und Text für dieses Jahr steuerlich relevant aussehen, aber noch nicht markiert sind (207).</summary>
    public IReadOnlyList<TaxDocumentDto> Suggestions { get; init; } = [];
}

/// <summary>
/// Ein Dokument auf der Seite „Steuern“. <see cref="ViaEntry"/>: Es hat selbst kein Steuerjahr, gehört aber zu einem
/// Eintrag, der für dieses Jahr steuerlich relevant ist; die Kategorie kommt dann vom Eintrag.
/// </summary>
public sealed record TaxDocumentDto(Guid Id, string Title, string? Kind, DateOnly? DocumentDate, string Category, Guid? ObjectId, string? ObjectTitle,
    string? ObjectTypeKey, string FileName, string ContentType, string? PreviewType, bool ViaEntry)
{
    /// <summary>Dokumentnummer (234) wie <c>D-000123</c>.</summary>
    public string? Number { get; init; }

    /// <summary>Status der aktuellen Fassung (<see cref="ReleaseStates"/>, 310).</summary>
    public string? Status { get; init; }

    /// <summary>Bei Vorschlägen: das Stichwort, an dem er erkannt wurde, etwa „Lohnsteuerbescheinigung“.</summary>
    public string? Hint { get; init; }

    /// <summary>Bei Vorschlägen aus einer Posteingangsregel (255): <see cref="Hint"/> ist der Name der Regel.</summary>
    public bool HintByRule { get; init; }

    /// <summary>Bei Vorschlägen: Darf der Aufrufer ihn übernehmen oder ablehnen?</summary>
    public bool CanEdit { get; init; }
}

/// <summary>
/// Vorschlag (207): Nach Titel, Dateiname und erkanntem Text sieht das Dokument steuerlich relevant aus. <see cref="Hint"/>
/// ist das Stichwort, an dem es erkannt wurde. Nur ein Vorschlag: übernommen wird von Hand.
/// </summary>
public sealed record TaxSuggestionDto(int Year, string Category, string Hint)
{
    /// <summary>Aus einer Posteingangsregel (255): <see cref="Hint"/> ist dann der Name der Regel.</summary>
    public bool ByRule { get; init; }
}

/// <summary>Vorschlag übernehmen (Steuerjahr und Kategorie wie vorgeschlagen) oder ablehnen (kommt nicht wieder).</summary>
public sealed record TaxSuggestionDecision(bool Accept);

/// <summary>Steuerlich relevanter Eintrag des Jahres: Rechnung, Arztrechnung oder der Eintrag „Steuerjahr“ selbst.</summary>
public sealed record TaxEntryDto(Guid Id, string Title, string TypeKey, string Category, decimal? Amount);
