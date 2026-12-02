using System.Globalization;
using System.Text.RegularExpressions;

namespace MyDocs.Server.Infrastructure.Inbox;

/// <summary>
/// Datumsangaben im erkannten Text (256) als Vorschläge für das Dokumentdatum im Posteingang, in der Reihenfolge im
/// Text. Erkannt werden Zahlen (<c>01.04.2026</c>, <c>1.4.26</c>, <c>1-4-2026</c>, <c>1/4/2026</c>, <c>2026-04-01</c>) und
/// Monatsnamen deutsch wie englisch, ausgeschrieben oder abgekürzt (<c>8. Juli 2026</c>, <c>8 Jul. 26</c>,
/// <c>Jan 5, 26</c>, <c>January 5th, 2026</c>, <c>5-Jan-2026</c>). Punkt und Bindestrich heißen Tag.Monat.Jahr; beim
/// Schrägstrich ebenso, außer der erste Teil kann kein Tag-vor-Monat sein (<c>4/25/2026</c>). Zweistellige Jahre sind
/// 20xx, solange sie höchstens 20 Jahre in der Zukunft liegen, sonst 19xx.
/// </summary>
internal static partial class DateSuggestions
{
    public const int MaxCount = 5;

    /// <summary>Nur der Anfang des Texts: Das Datum steht im Kopf des Schreibens.</summary>
    private const int MaxTextLength = 20_000;

    private const int MinYear = 1990;

    private static readonly (string Name, int Month)[] MonthNames =
    [
        ("januar", 1), ("jänner", 1), ("january", 1), ("jan", 1),
        ("februar", 2), ("february", 2), ("febr", 2), ("feb", 2),
        ("märz", 3), ("maerz", 3), ("march", 3), ("mrz", 3), ("mär", 3), ("mar", 3),
        ("april", 4), ("apr", 4),
        ("mai", 5), ("may", 5),
        ("juni", 6), ("june", 6), ("jun", 6),
        ("juli", 7), ("july", 7), ("jul", 7),
        ("august", 8), ("aug", 8),
        ("september", 9), ("sept", 9), ("sep", 9),
        ("oktober", 10), ("october", 10), ("okt", 10), ("oct", 10),
        ("november", 11), ("nov", 11),
        ("dezember", 12), ("december", 12), ("dez", 12), ("dec", 12),
    ];

    private static readonly Dictionary<string, int> Months = MonthNames.ToDictionary(m => m.Name, m => m.Month, StringComparer.Ordinal);

    /// <summary>Gefundene Daten ohne doppelte, höchstens <see cref="MaxCount"/>; nur Jahre ab 1990 bis zehn Jahre voraus.</summary>
    public static IReadOnlyList<DateOnly> For(string? text, DateOnly today)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var haystack = (text.Length > MaxTextLength ? text[..MaxTextLength] : text).ToLowerInvariant();
        var found = new List<(int Index, int End, DateOnly Date)>();
        foreach (var match in Numeric().Matches(haystack).Concat(Iso().Matches(haystack)).Concat(DayMonthName().Matches(haystack)).Concat(MonthNameDay().Matches(haystack)))
        {
            // Dieselbe Stelle nur einmal, auch wenn zwei Muster sie treffen.
            if (found.Exists(f => match.Index < f.End && f.Index < match.Index + match.Length) || ToDate(match, today) is not { } date)
            {
                continue;
            }

            found.Add((match.Index, match.Index + match.Length, date));
        }

        return [.. found.OrderBy(f => f.Index).Select(f => f.Date).Distinct().Take(MaxCount)];
    }

    private static DateOnly? ToDate(Match match, DateOnly today)
    {
        var groups = match.Groups;
        var year = Year(groups["year"].Value, today);
        int day, month;
        if (groups["name"].Success)
        {
            month = Months[groups["name"].Value.TrimEnd('.')];
            day = Number(groups["day"].Value);
        }
        else if (groups["sep"].Value == "/" && Number(groups["first"].Value) <= 12 && Number(groups["second"].Value) > 12)
        {
            // 4/25/2026: amerikanisch, Monat zuerst.
            (month, day) = (Number(groups["first"].Value), Number(groups["second"].Value));
        }
        else if (groups["first"].Success)
        {
            (day, month) = (Number(groups["first"].Value), Number(groups["second"].Value));
        }
        else
        {
            (day, month) = (Number(groups["day"].Value), Number(groups["month"].Value));
        }

        if (year < MinYear || year > today.Year + 10 || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
        {
            return null;
        }

        return new DateOnly(year, month, day);
    }

    private static int Number(string value) => int.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture);

    private static int Year(string value, DateOnly today)
    {
        var year = Number(value.TrimStart('\''));
        if (value.TrimStart('\'').Length > 2)
        {
            return year;
        }

        return 2000 + year <= today.Year + 20 ? 2000 + year : 1900 + year;
    }

    private const string MonthPattern = @"(?<name>januar|jänner|january|februar|february|febr|märz|maerz|march|april|mai|may|juni|june|juli|july|august|september|sept|oktober|october|november|dezember|december|jan|feb|mrz|mär|mar|apr|jun|jul|aug|sep|okt|oct|nov|dez|dec)\.?";

    private const string YearPattern = @"(?<year>\d{4}|'?\d{2})(?!\d)";

    [GeneratedRegex(@"(?<!\d)(?<first>\d{1,2})(?<sep>[./-])(?<second>\d{1,2})\k<sep>(?<year>\d{4}|\d{2})(?![\d.]\d)")]
    private static partial Regex Numeric();

    [GeneratedRegex(@"(?<!\d)(?<year>(19|20)\d{2})-(?<month>\d{1,2})-(?<day>\d{1,2})(?!\d)")]
    private static partial Regex Iso();

    [GeneratedRegex(@"(?<!\d)(?<day>\d{1,2})(\.|st|nd|rd|th)?[\s-]*" + MonthPattern + @"(?![a-zäöü])[\s,-]*" + YearPattern)]
    private static partial Regex DayMonthName();

    [GeneratedRegex(@"(?<![a-zäöü])" + MonthPattern + @"(?![a-zäöü])\s*(?<day>\d{1,2})(\.|st|nd|rd|th)?,?\s+" + YearPattern)]
    private static partial Regex MonthNameDay();
}
