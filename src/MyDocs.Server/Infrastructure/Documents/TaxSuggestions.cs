using System.Globalization;
using System.Text.RegularExpressions;
using MyDocs.Server.Data;
using MyDocs.Shared.Documents;

namespace MyDocs.Server.Infrastructure.Documents;

/// <summary>
/// Vorschläge für steuerlich relevante Dokumente (207): Stichwörter in Titel, Dateinamen und erkanntem Text ergeben die
/// Kategorie, ein Jahr im Text („Kalenderjahr 2025“, „01.01.2025 – 31.12.2025“) das Steuerjahr. Ohne Jahr im Text gilt
/// bei Bescheinigungen, die im ersten Halbjahr kommen, das Vorjahr, sonst das Jahr des Dokuments. Nur Vorschläge:
/// übernommen wird von Hand.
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
    public static void Update(Document document, IEnumerable<string> fileNames, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(document);
        var suggestion = For(document.Title, fileNames, document.ContentText, document.DocumentDate ?? DateOnly.FromDateTime(document.CreatedAt.UtcDateTime), today);
        document.SuggestedTaxYear = suggestion?.Year;
        document.SuggestedTaxCategory = suggestion?.Category;
        document.SuggestedTaxHint = suggestion?.Hint;
    }

    /// <summary>Der Vorschlag für die Anzeige: nur ohne eigenes Steuerjahr und wenn niemand ihn abgelehnt hat.</summary>
    public static TaxSuggestionDto? Visible(Document document) =>
        document is { TaxYear: null, TaxSuggestionDismissed: false, SuggestedTaxYear: { } year, SuggestedTaxCategory: { } category }
            ? new TaxSuggestionDto(year, category, document.SuggestedTaxHint ?? string.Empty)
            : null;

    public static TaxSuggestionDto? For(string? title, IEnumerable<string> fileNames, string? text, DateOnly date, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(fileNames);
        var content = text is { Length: > MaxTextLength } ? text[..MaxTextLength] : text ?? string.Empty;
        var haystack = Normalize(string.Join('\n', new[] { title ?? string.Empty }.Concat(fileNames).Append(content)));
        foreach (var rule in Rules)
        {
            if (rule.Keywords.FirstOrDefault(k => Contains(haystack, k.Text)) is not { } keyword)
            {
                continue;
            }

            var year = YearIn(haystack, today) ?? rule.Fallback switch
            {
                Fallback.Previous => date.Year - 1,
                Fallback.PreviousInFirstHalf when date.Month <= 6 => date.Year - 1,
                _ => date.Year,
            };
            return TaxYears.IsValid(year, today) ? new TaxSuggestionDto(year, rule.Category, keyword.Hint) : null;
        }

        return null;
    }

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
