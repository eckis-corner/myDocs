using System.Globalization;
using System.Text;

namespace MyDocs.Shared.Documents;

/// <summary>Formate der Dateinamen (299): intern gespeichert und beim Herunterladen.</summary>
public sealed record FileNameSettingsDto
{
    public const string DefaultStored = "{Titel} - {Datum}";
    public const string DefaultDownload = "{Objekt} - {Titel} - {Datum}";

    /// <summary>Interner Name an jeder Version; ohne Angaben des Eintrags, weil ein Dokument an mehreren hängen kann.</summary>
    public string Stored { get; init; } = DefaultStored;

    /// <summary>Name beim Herunterladen, Öffnen und Bearbeiten, im Steuer-ZIP und in myLife.</summary>
    public string Download { get; init; } = DefaultDownload;
}

/// <summary>Angaben, aus denen ein Dateiname entsteht. Fehlt das Dokumentdatum, gilt der Tag des Hochladens.</summary>
public sealed record FileNameValues
{
    public string? Entry { get; init; }

    public string? EntryType { get; init; }

    public string? Area { get; init; }

    public string Title { get; init; } = string.Empty;

    public DateOnly? DocumentDate { get; init; }

    /// <summary>Hochgeladen, in der Zeit des Servers; liefert auch die Uhrzeit, denn ein Dokumentdatum hat keine.</summary>
    public DateTime UploadedAt { get; init; }

    public string? Kind { get; init; }

    public string? Number { get; init; }

    /// <summary>Name beim Hochladen, ohne Endung.</summary>
    public string? OriginalName { get; init; }
}

public static class FileNameErrors
{
    public const string Required = "settings-required";
    public const string TooLong = "settings-too-long";
    public const string Syntax = "filename-syntax";
    public const string NoPlaceholder = "filename-no-placeholder";
    public const string UnknownPlaceholder = "filename-unknown-placeholder";
    public const string UnknownOption = "filename-unknown-option";
    public const string EntryNotAllowed = "filename-entry-not-allowed";
    public const string InvalidCharacter = "filename-invalid-character";
}

/// <summary>
/// Format eines Dateinamens (299): Text mit Platzhaltern wie <c>{Titel}</c>, dahinter nach einem Doppelpunkt
/// Formatierungen, mit Komma getrennt und von links nach rechts angewendet: <c>{Titel:max 30,GROSS}</c>,
/// <c>{Datum:TT.MM.JJJJ}</c>. Leere Angaben fallen samt Trennzeichen weg, gleiche stehen nur einmal da. Groß- und
/// Kleinschreibung der Platzhalter ist egal; die englischen Namen gelten in jeder Sprache.
/// </summary>
public sealed class FileNameFormat
{
    public const int MaxFormatLength = 200;

    /// <summary>Länge ohne Endung. Adressen zum Bearbeiten in Office und Ordner unter Windows vertragen nicht mehr.</summary>
    public const int MaxNameLength = 150;

    private const string Invalid = "\\/:*?\"<>|";
    private const string Separators = " -–—_.,;+&~#";
    private const string DefaultDate = "JJJJ-MM-TT";
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    private static readonly Dictionary<string, Field> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Objekt"] = Field.Entry, ["Eintrag"] = Field.Entry, ["Entry"] = Field.Entry,
        ["Objektart"] = Field.EntryType, ["EntryType"] = Field.EntryType,
        ["Bereich"] = Field.Area, ["Area"] = Field.Area,
        ["Titel"] = Field.Title, ["Title"] = Field.Title,
        ["Datum"] = Field.Date, ["Date"] = Field.Date,
        ["Dokumentart"] = Field.Kind, ["DocumentType"] = Field.Kind,
        ["Nummer"] = Field.Number, ["Number"] = Field.Number,
        ["Originalname"] = Field.OriginalName, // deckt auch „OriginalName“ ab
    };

    private readonly List<Part> _parts;

    private FileNameFormat(List<Part> parts) => _parts = parts;

    private enum Field
    {
        Text, Entry, EntryType, Area, Title, Date, Kind, Number, OriginalName,
    }

    private sealed record Part(Field Field, string Text, IReadOnlyList<Func<string, string>> Options);

    /// <summary>Kommt die Dokumentnummer vor? Sie steht sonst erst nach dem Speichern fest.</summary>
    public bool UsesNumber => _parts.Exists(p => p.Field == Field.Number);

    /// <summary>Fehlercode (<see cref="FileNameErrors"/>) oder null.</summary>
    public static string? Validate(string? format, bool allowEntry) => Parse(format, allowEntry).Error;

    /// <summary>Das Format oder, wenn es nicht (mehr) gültig ist, die Vorgabe.</summary>
    public static FileNameFormat ParseOr(string? format, string fallback) =>
        Parse(format, allowEntry: true).Format ?? Parse(fallback, allowEntry: true).Format!;

    public static (FileNameFormat? Format, string? Error) Parse(string? format, bool allowEntry)
    {
        if (string.IsNullOrWhiteSpace(format))
        {
            return (null, FileNameErrors.Required);
        }

        if (format.Length > MaxFormatLength)
        {
            return (null, FileNameErrors.TooLong);
        }

        var parts = new List<Part>();
        var position = 0;
        while (position < format.Length)
        {
            var open = format.IndexOf('{', position);
            var text = open < 0 ? format[position..] : format[position..open];
            if (text.Contains('}', StringComparison.Ordinal))
            {
                return (null, FileNameErrors.Syntax);
            }

            if (text.Any(c => char.IsControl(c) || Invalid.Contains(c, StringComparison.Ordinal)))
            {
                return (null, FileNameErrors.InvalidCharacter);
            }

            if (text.Length > 0)
            {
                parts.Add(new Part(Field.Text, text, []));
            }

            if (open < 0)
            {
                break;
            }

            var close = format.IndexOf('}', open);
            if (close < 0 || format.IndexOf('{', open + 1) is var next && next >= 0 && next < close)
            {
                return (null, FileNameErrors.Syntax);
            }

            var (part, error) = Placeholder(format[(open + 1)..close]);
            if (part is null)
            {
                return (null, error);
            }

            if (!allowEntry && (part.Field is Field.Entry or Field.EntryType or Field.Area))
            {
                return (null, FileNameErrors.EntryNotAllowed);
            }

            parts.Add(part);
            position = close + 1;
        }

        return parts.Exists(p => p.Field != Field.Text) ? (new FileNameFormat(parts), null) : (null, FileNameErrors.NoPlaceholder);
    }

    /// <summary>
    /// Name ohne Endung, gültig unter Windows, macOS und Linux. Ist er zu lang, kürzt myDocs die längsten Angaben, nicht
    /// das Ende: Datum und Nummer bleiben stehen.
    /// </summary>
    public string Build(FileNameValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var rendered = _parts.Select(p => p.Field == Field.Text ? p.Text : Render(p, values)).ToList();
        var name = Join(rendered);
        for (var limit = MaxNameLength; name.Length > MaxNameLength && limit > 10; limit -= 5)
        {
            name = Join([.. rendered.Select((r, i) => _parts[i].Field is Field.Text or Field.Date or Field.Number ? r : Cut(r, limit).TrimEnd())]);
        }

        name = Cut(name, MaxNameLength).Trim().TrimStart('.').TrimEnd('.', ' ');
        return name.Length == 0 ? "Dokument" : IsReserved(name) ? name + "_" : name;
    }

    /// <summary>Wie <see cref="Build"/>, mit Endung; <paramref name="suffix"/> steht davor, etwa „ (Version 2)“.</summary>
    public string Build(FileNameValues values, string? extension, string suffix = "")
    {
        var clean = new string([.. (extension ?? string.Empty).TrimStart('.').Where(char.IsLetterOrDigit)]).ToLowerInvariant();
        return Build(values) + suffix + (clean.Length is > 0 and <= 20 ? "." + clean : string.Empty);
    }

    private static (Part? Part, string? Error) Placeholder(string content)
    {
        var colon = content.IndexOf(':', StringComparison.Ordinal);
        var name = (colon < 0 ? content : content[..colon]).Trim();
        if (!Names.TryGetValue(name, out var field))
        {
            return (null, FileNameErrors.UnknownPlaceholder);
        }

        var format = colon < 0 ? null : content[(colon + 1)..].Trim();
        if (format is { Length: 0 })
        {
            return (null, FileNameErrors.UnknownOption);
        }

        if (field == Field.Date)
        {
            return DatePattern(format ?? DefaultDate) is null ? (null, FileNameErrors.UnknownOption) : (new Part(field, format ?? DefaultDate, []), null);
        }

        var options = new List<Func<string, string>>();
        foreach (var option in format?.Split(',', StringSplitOptions.TrimEntries) ?? [])
        {
            if (Option(option) is not { } apply)
            {
                return (null, FileNameErrors.UnknownOption);
            }

            options.Add(apply);
        }

        return (new Part(field, name, options), null);
    }

    private static Func<string, string>? Option(string option)
    {
        switch (option.ToLowerInvariant())
        {
            case "gross" or "groß" or "upper":
                return v => v.ToUpper(German);
            case "klein" or "lower":
                return v => v.ToLower(German);
            case "wortanfang" or "words":
                return Capitalize;
            case "unterstrich" or "underscore":
                return v => v.Replace(' ', '_');
            case "ohne leerzeichen" or "no spaces":
                return v => v.Replace(" ", string.Empty, StringComparison.Ordinal);
            case "ohne umlaute" or "no umlauts":
                return WithoutUmlauts;
        }

        var words = option.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length != 2 || !int.TryParse(words[1], NumberStyles.None, CultureInfo.InvariantCulture, out var count) || count is < 1 or > MaxNameLength)
        {
            return null;
        }

        return words[0].ToLowerInvariant() switch
        {
            "erste" or "first" => v => Cut(v, count).TrimEnd(),
            "letzte" or "last" => v => CutStart(v, count).TrimStart(),
            "max" => v => CutAtWord(v, count),
            _ => null,
        };
    }

    private static string Render(Part part, FileNameValues values)
    {
        if (part.Field == Field.Date)
        {
            var day = values.DocumentDate ?? DateOnly.FromDateTime(values.UploadedAt);
            var at = day.ToDateTime(TimeOnly.FromDateTime(values.UploadedAt));
            return string.Concat(DatePattern(part.Text)!.Select(t => t(at)));
        }

        var value = Clean(part.Field switch
        {
            Field.Entry => values.Entry,
            Field.EntryType => values.EntryType,
            Field.Area => values.Area,
            Field.Title => values.Title,
            Field.Kind => values.Kind,
            Field.Number => values.Number,
            _ => values.OriginalName,
        });
        return part.Options.Aggregate(value, (current, option) => option(current));
    }

    /// <summary>
    /// Setzt die Teile zusammen. Ein leerer Teil nimmt ein Trennzeichen mit: das davor, am Anfang das danach; leere
    /// Klammern um ihn fallen ebenso weg.
    /// </summary>
    private string Join(List<string> rendered)
    {
        var texts = rendered.ToArray();
        var seen = new Dictionary<string, Field>(StringComparer.CurrentCultureIgnoreCase);
        var any = false;
        for (var i = 0; i < texts.Length; i++)
        {
            var field = _parts[i].Field;
            if (field == Field.Text)
            {
                continue;
            }

            // „Hausrat“ am Eintrag „Hausrat“: nur einmal.
            if (texts[i].Length > 0 && field != Field.Date && seen.TryGetValue(texts[i], out var other) && other != field)
            {
                texts[i] = string.Empty;
            }

            if (texts[i].Length > 0)
            {
                seen.TryAdd(texts[i], field);
                any = true;
                continue;
            }

            var before = i > 0 && _parts[i - 1].Field == Field.Text ? i - 1 : -1;
            var after = i + 1 < texts.Length && _parts[i + 1].Field == Field.Text ? i + 1 : -1;
            if (before >= 0 && after >= 0 && texts[before].Length > 0 && texts[after].Length > 0
                && (texts[before][^1], texts[after][0]) is ('(', ')') or ('[', ']'))
            {
                texts[before] = texts[before][..^1];
                texts[after] = texts[after][1..];
            }

            if (before >= 0 && any)
            {
                texts[before] = texts[before].TrimEnd(Separators.ToCharArray());
            }
            else if (after >= 0)
            {
                texts[after] = texts[after].TrimStart(Separators.ToCharArray());
            }
        }

        return Collapse(string.Concat(texts));
    }

    /// <summary>Teile eines Datumsformats; null, wenn etwas darin nicht vorkommen darf.</summary>
    private static List<Func<DateTime, string>>? DatePattern(string pattern)
    {
        var result = new List<Func<DateTime, string>>();
        var afterHour = false;
        var position = 0;
        while (position < pattern.Length)
        {
            var letter = pattern[position];
            var length = 1;
            while (position + length < pattern.Length && pattern[position + length] == letter)
            {
                length++;
            }

            position += length;
            if (!char.IsLetter(letter))
            {
                if (char.IsControl(letter) || char.IsDigit(letter) || Invalid.Contains(letter, StringComparison.Ordinal))
                {
                    return null;
                }

                var text = new string(letter, length);
                result.Add(_ => text);
                continue;
            }

            // „MM“ sind Monate, gleich nach den Stunden Minuten: JJJJ-MM-TT HH.MM.SS.
            var minutes = letter == 'm' || (letter == 'M' && afterHour);
            string? format = (char.ToUpperInvariant(letter), length) switch
            {
                ('J' or 'Y', 4) => "yyyy",
                ('J' or 'Y', 2) => "yy",
                ('M', 2) when minutes => "mm",
                ('M', 4) when !minutes => "MMMM",
                ('M', 3) when !minutes => "MMM",
                ('M', 2) => "MM",
                ('M', 1) when !minutes => "%M",
                ('T' or 'D', 4) => "dddd",
                ('T' or 'D', 2) => "dd",
                ('T' or 'D', 1) => "%d",
                ('H', 2) => "HH",
                ('S', 2 or 3) => "ss",
                _ => null,
            };
            if (format is null)
            {
                return null;
            }

            afterHour = format == "HH";
            result.Add(d => d.ToString(format, German).TrimEnd('.'));
        }

        return result;
    }

    /// <summary>Schrägstriche werden zu Bindestrichen, übrige verbotene Zeichen fallen weg.</summary>
    private static string Clean(string? value)
    {
        var text = new StringBuilder();
        foreach (var c in value ?? string.Empty)
        {
            if (c is '/' or '\\' or '|')
            {
                text.Append('-');
            }
            else if (char.IsWhiteSpace(c))
            {
                text.Append(' ');
            }
            else if (!char.IsControl(c) && !Invalid.Contains(c, StringComparison.Ordinal))
            {
                text.Append(c);
            }
        }

        return Collapse(text.ToString());
    }

    private static string Collapse(string value) => string.Join(' ', value.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static string Capitalize(string value) =>
        string.Join(' ', value.Split(' ').Select(w => w.Length == 0 ? w : char.ToUpper(w[0], German) + w[1..]));

    private static string WithoutUmlauts(string value)
    {
        var text = value
            .Replace("ä", "ae", StringComparison.Ordinal).Replace("ö", "oe", StringComparison.Ordinal).Replace("ü", "ue", StringComparison.Ordinal)
            .Replace("Ä", "Ae", StringComparison.Ordinal).Replace("Ö", "Oe", StringComparison.Ordinal).Replace("Ü", "Ue", StringComparison.Ordinal)
            .Replace("ß", "ss", StringComparison.Ordinal);
        return text;
    }

    /// <summary>Höchstens so viele Zeichen, ohne ein Zeichen aus zwei Hälften (etwa ein Emoji) zu zerschneiden.</summary>
    private static string Cut(string value, int length) =>
        value.Length <= length ? value : value[..(char.IsHighSurrogate(value[length - 1]) ? length - 1 : length)];

    private static string CutStart(string value, int length) =>
        value.Length <= length ? value : value[(value.Length - length + (char.IsLowSurrogate(value[^length]) ? 1 : 0))..];

    private static string CutAtWord(string value, int length)
    {
        if (value.Length <= length)
        {
            return value;
        }

        var cut = Cut(value, length);
        var end = value[length] == ' ' ? cut.Length : cut.LastIndexOf(' ');
        return (end > 0 ? cut[..end] : cut).TrimEnd(Separators.ToCharArray());
    }

    /// <summary>Namen, die Windows für Geräte reserviert.</summary>
    private static bool IsReserved(string name)
    {
        var stem = name.Split('.')[0].TrimEnd().ToUpperInvariant();
        return stem is "CON" or "PRN" or "AUX" or "NUL" || (stem.Length == 4 && (stem[..3] is "COM" or "LPT") && char.IsAsciiDigit(stem[3]));
    }
}
