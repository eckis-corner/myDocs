using System.Globalization;
using System.Text.RegularExpressions;
using MyDocs.Server.Data;
using MyDocs.Shared.Admin;
using MyDocs.Shared.Documents;

namespace MyDocs.Server.Infrastructure.Documents;

/// <summary>
/// Vorschläge für steuerlich relevante Dokumente (207): Stichwörter in Titel, Dateinamen und erkanntem Text ergeben die
/// Kategorie, ein Jahr im Text („Kalenderjahr 2025“, „01.01.2025 – 31.12.2025“) das Steuerjahr. Ohne Jahr im Text gilt
/// bei Bescheinigungen, die im ersten Halbjahr kommen, das Vorjahr, sonst das Jahr des Dokuments. Eine passende
/// Posteingangsregel mit Steuerkategorie (255) geht den Stichwörtern vor. Nur Vorschläge: übernommen wird von Hand.
/// </summary>
internal static partial class TaxSuggestions
{
    /// <summary>Nur der Anfang des Texts: Das Stichwort steht im Kopf, und lange Scans sollen das Speichern nicht bremsen.</summary>
    private const int MaxTextLength = 20_000;

    /// <summary>Steuerjahr ohne Jahr im Text, aus dem Datum des Dokuments.</summary>
    private enum Fallback
    {
        /// <summary>Rechnungen, Abrechnungen: das Jahr des Dokuments.</summary>
        SameYear,

        /// <summary>Bescheinigungen kommen meist im ersten Halbjahr für das Vorjahr.</summary>
        PreviousInFirstHalf,

        /// <summary>Bescheide kommen immer nach dem Jahr, für das sie gelten.</summary>
        Previous,
    }

    /// <summary>Stichwort in Kleinschreibung, ohne Bindestriche; dazu der Hinweis für die Anzeige.</summary>
    private sealed record Keyword(string Text, string Hint);

    private sealed record Rule(string Category, Fallback Fallback, Keyword[] Keywords);

    private static Keyword K(string text) => new(text, char.ToUpperInvariant(text[0]) + text[1..]);

    private static Keyword K(string text, string hint) => new(text, hint);

    /// <summary>In dieser Reihenfolge geprüft; das erste Stichwort entscheidet.</summary>
    private static readonly Rule[] Rules =
    [
        new(TaxCategories.Assessment, Fallback.Previous,
            [K("einkommensteuerbescheid"), K("über einkommensteuer", "Einkommensteuerbescheid"), K("steuerbescheid"), K("einkommensteuererklärung")]),
        new(TaxCategories.Employment, Fallback.PreviousInFirstHalf, [K("lohnsteuerbescheinigung")]),
        new(TaxCategories.Pension, Fallback.PreviousInFirstHalf, [K("rentenbezugsmitteilung"), K("leistungsmitteilung nach § 22", "Leistungsmitteilung")]),
        new(TaxCategories.Capital, Fallback.PreviousInFirstHalf, [K("jahressteuerbescheinigung"), K("steuerbescheinigung"), K("erträgnisaufstellung"), K("kapitalertragsteuer")]),
        new(TaxCategories.Donations, Fallback.SameYear,
            [K("zuwendungsbestätigung"), K("spendenbescheinigung"), K("spendenquittung"), K("bestätigung über geldzuwendungen", "Zuwendungsbestätigung")]),
        new(TaxCategories.Provision, Fallback.PreviousInFirstHalf,
            [K("beitragsbescheinigung"), K("vorsorgeaufwendungen"), K("beiträge zur kranken und pflegeversicherung", "Beiträge zur Kranken- und Pflegeversicherung")]),
        new(TaxCategories.Household, Fallback.SameYear,
            [K("§ 35a", "§ 35a EStG"), K("haushaltsnahe", "Haushaltsnahe Dienstleistung"), K("handwerkerleistung"), K("nebenkostenabrechnung"),
             K("betriebskostenabrechnung"), K("hausgeldabrechnung")]),
        new(TaxCategories.Children, Fallback.SameYear,
            [K("kinderbetreuungskosten"), K("betreuungsbeitrag"), K("elternbeitrag"), K("kita beitrag", "Kita-Beitrag"), K("kindergartenbeitrag"), K("schulgeld")]),
        new(TaxCategories.Health, Fallback.SameYear,
            [K("gebührenordnung für ärzte", "GOÄ"), K("gebührenordnung für zahnärzte", "GOZ"), K("goä", "GOÄ"), K("goz", "GOZ"), K("privatliquidation"),
             K("zuzahlungsbestätigung")]),
        new(TaxCategories.Rental, Fallback.SameYear, [K("mieteinnahmen"), K("anlage v", "Anlage V"), K("einkünfte aus vermietung", "Einkünfte aus Vermietung")]),
    ];

    /// <summary>Berechnet den Vorschlag neu und legt ihn am Dokument ab (mit dem Suchtext, <see cref="Search.SearchIndex"/>).</summary>
    /// <param name="rule">Erste passende Posteingangsregel mit Steuerkategorie (255), sonst null.</param>
    public static void Update(Document document, IEnumerable<string> fileNames, DateOnly today, InboxRuleDto? rule = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        var date = document.DocumentDate ?? DateOnly.FromDateTime(document.CreatedAt.UtcDateTime);
        var suggestion = rule is { TaxCategory: { } category }
            ? ForRule(rule.Name, category, document.Title, fileNames, document.ContentText, date, today)
            : For(document.Title, fileNames, document.ContentText, date, today);
        document.SuggestedTaxYear = suggestion?.Year;
        document.SuggestedTaxCategory = suggestion?.Category;
        document.SuggestedTaxHint = suggestion?.Hint;
        document.SuggestedTaxByRule = suggestion?.ByRule ?? false;
    }

    /// <summary>Der Vorschlag für die Anzeige: nur ohne eigenes Steuerjahr und wenn niemand ihn abgelehnt hat.</summary>
    public static TaxSuggestionDto? Visible(Document document) =>
        document is { TaxYear: null, TaxSuggestionDismissed: false, SuggestedTaxYear: { } year, SuggestedTaxCategory: { } category }
            ? new TaxSuggestionDto(year, category, document.SuggestedTaxHint ?? string.Empty) { ByRule = document.SuggestedTaxByRule }
            : null;

    /// <summary>
    /// Vorschlag aus einer Posteingangsregel (255): Kategorie aus der Regel, Hinweis ist ihr Name. Das Jahr wie bei den
    /// Stichwörtern: genannt im Text, sonst nach der Kategorie aus dem Datum (ohne eigene Regel: das Jahr des Dokuments).
    /// </summary>
    public static TaxSuggestionDto? ForRule(string ruleName, string category, string? title, IEnumerable<string> fileNames, string? text, DateOnly date, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(fileNames);
        var fallback = Rules.FirstOrDefault(r => r.Category == category)?.Fallback ?? Fallback.SameYear;
        var year = YearIn(Haystack(title, fileNames, text), today) ?? YearFrom(fallback, date);
        return TaxYears.IsValid(year, today) ? new TaxSuggestionDto(year, category, ruleName) { ByRule = true } : null;
    }

    public static TaxSuggestionDto? For(string? title, IEnumerable<string> fileNames, string? text, DateOnly date, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(fileNames);
        var haystack = Haystack(title, fileNames, text);
        foreach (var rule in Rules)
        {
            if (rule.Keywords.FirstOrDefault(k => Contains(haystack, k.Text)) is not { } keyword)
            {
                continue;
            }

            var year = YearIn(haystack, today) ?? YearFrom(rule.Fallback, date);
            return TaxYears.IsValid(year, today) ? new TaxSuggestionDto(year, rule.Category, keyword.Hint) : null;
        }

        return null;
    }

    private static string Haystack(string? title, IEnumerable<string> fileNames, string? text)
    {
        var content = text is { Length: > MaxTextLength } ? text[..MaxTextLength] : text ?? string.Empty;
        return Normalize(string.Join('\n', new[] { title ?? string.Empty }.Concat(fileNames).Append(content)));
    }

    private static int YearFrom(Fallback fallback, DateOnly date) => fallback switch
    {
        Fallback.Previous => date.Year - 1,
        Fallback.PreviousInFirstHalf when date.Month <= 6 => date.Year - 1,
        _ => date.Year,
    };

    /// <summary>
    /// Kurze Stichwörter wie „goä“ oder „anlage v“ nur als ganzes Wort, damit „Anlage vom“ oder „Logoänderung“ nicht zählen.
    /// </summary>
    private static bool Contains(string haystack, string keyword)
    {
        if (keyword.Length > 9)
        {
            return haystack.Contains(keyword, StringComparison.Ordinal);
        }

        for (var index = haystack.IndexOf(keyword, StringComparison.Ordinal); index >= 0; index = haystack.IndexOf(keyword, index + 1, StringComparison.Ordinal))
        {
            var before = index == 0 || !char.IsLetterOrDigit(haystack[index - 1]);
            var end = index + keyword.Length;
            var after = end >= haystack.Length || !char.IsLetterOrDigit(haystack[end]);
            if (before && after)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Ein ausdrücklich genanntes Jahr: Zeitraum vom 1.1. bis 31.12. oder „Kalenderjahr“, „Steuerjahr“, „für das Jahr“, „für“.</summary>
    private static int? YearIn(string haystack, DateOnly today)
    {
        foreach (var match in new[] { FullYear().Match(haystack), NamedYear().Match(haystack) })
        {
            if (match.Success && int.TryParse(match.Groups["year"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var year) && TaxYears.IsValid(year, today))
            {
                return year;
            }
        }

        return null;
    }

    private static string Normalize(string text) => Spaces().Replace(text.ToLowerInvariant().Replace('-', ' ').Replace('­', ' '), " ");

    [GeneratedRegex(@"\b0?1\.0?1\.(?<year>(19|20)\d\d)\s*(-|–|bis)\s*31\.12\.\k<year>")]
    private static partial Regex FullYear();

    [GeneratedRegex(@"(kalenderjahr|veranlagungszeitraum|steuerjahr|beitragsjahr|für das jahr|bescheid für|bescheinigung für|für)\s*:?\s*(?<year>(19|20)\d\d)\b")]
    private static partial Regex NamedYear();

    [GeneratedRegex(@"[ \t]+")]
    private static partial Regex Spaces();
}
