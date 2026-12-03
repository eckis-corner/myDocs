using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MyDocs.Shared.Documents;

namespace MyDocs.Shared.Markdown;

/// <summary>Inhalt einer Fassung: Titel, Vorspann, Kapitel und was beim Lesen verloren ging.</summary>
public sealed record ChapterFile(string Title, ChapterFrontDto Front, IReadOnlyList<ChapterDto> Chapters)
{
    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>Der Vorspann stammt von myDocs (sonst ein fremder, der beim Import wegfällt).</summary>
    public bool OwnFrontMatter { get; init; }
}

/// <summary>
/// Eine Fassung als eine .md-Datei (192): YAML-Vorspann mit Titel, Layoutvorlage, Einstellungen, Brief, Mitgeltenden
/// und Fassungen; die Kapitel als <c>#</c> bis <c>####</c> mit <c>{#kennung}</c>. Lesen versteht auch fremde .md
/// (204): tiefere Überschriften bleiben Text, eine einzelne H1 wird der Titel, Text vor der ersten Überschrift ein
/// Kapitel „Einleitung“.
/// </summary>
public static partial class ChapterMarkdown
{
    private const string Marker = "mydocs";
    private static readonly JsonSerializerOptions Json = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [GeneratedRegex(@"^(#{1,6})[ \t]+(.*?)(?:[ \t]+\{#([A-Za-z0-9][A-Za-z0-9_-]*)\})?[ \t]*#*[ \t]*$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^\s*(```|~~~)")]
    private static partial Regex Fence();

    [GeneratedRegex(@"!\[([^\]]*)\]\(\s*<?([^)\s>]+)>?(?:\s+""[^""]*"")?\s*\)")]
    private static partial Regex Image();

    [GeneratedRegex(@"</?[A-Za-z][A-Za-z0-9-]*(\s[^<>]*)?/?>")]
    private static partial Regex HtmlTag();

    // ----- Schreiben -----

    public static string Write(string title, ChapterFrontDto front, IReadOnlyList<ChapterDto> chapters)
    {
        ArgumentNullException.ThrowIfNull(front);
        ArgumentNullException.ThrowIfNull(chapters);
        var yaml = new StringBuilder("---\n");
        Scalar(yaml, 0, Marker, "1");
        Text(yaml, 0, "titel", title);
        Text(yaml, 0, "untertitel", front.Subtitle);
        Text(yaml, 0, "layout", front.LayoutTemplateId?.ToString());
        Scalar(yaml, 0, "layoutVersion", front.LayoutVersion?.ToString(CultureInfo.InvariantCulture));
        if (front.Settings is { IsEmpty: false } settings)
        {
            yaml.Append("pdf:\n");
            Bool(yaml, "kapitelNeueSeite", settings.ChapterOnNewPage);
            Scalar(yaml, 2, "inhaltsverzeichnis", settings.TocDepth?.ToString(CultureInfo.InvariantCulture));
            Bool(yaml, "nummerierung", settings.Numbering);
            Bool(yaml, "deckblatt", settings.Cover);
            Bool(yaml, "mitgeltende", settings.RelatedDocuments);
            Bool(yaml, "leereMitgeltendeAusblenden", settings.HideEmptyRelated);
            Bool(yaml, "aenderungsverzeichnis", settings.ChangeLog);
            Bool(yaml, "tabellenGebaendert", settings.BandedTables);
            Bool(yaml, "leereKapitelAusblenden", settings.HideEmptyChapters);
            Bool(yaml, "wasserzeichenEntwurf", settings.DraftWatermark);
            Bool(yaml, "brief", settings.LetterMode);
        }

        if (front.Letter is { } letter)
        {
            yaml.Append("brief:\n");
            Text(yaml, 2, "absenderName", letter.SenderName);
            Text(yaml, 2, "absenderAdresse", letter.SenderAddress);
            Text(yaml, 2, "empfaengerName", letter.RecipientName);
            Text(yaml, 2, "empfaengerAdresse", letter.RecipientAddress);
            Text(yaml, 2, "betreff", letter.Subject);
        }

        if (front.Related.Count > 0)
        {
            yaml.Append("mitgeltende:\n");
            foreach (var related in front.Related)
            {
                yaml.Append("  - id: ").Append(Quote(related.Id.ToString())).Append('\n');
                Text(yaml, 4, "nummer", related.Number);
                Text(yaml, 4, "titel", related.Title);
                Text(yaml, 4, "datum", related.Date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            }
        }

        if (front.History.Count > 0)
        {
            yaml.Append("fassungen:\n");
            foreach (var entry in front.History)
            {
                yaml.Append("  - nummer: ").Append(entry.Number.ToString(CultureInfo.InvariantCulture)).Append('\n');
                Text(yaml, 4, "datum", entry.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                Text(yaml, 4, "person", entry.Person);
                Text(yaml, 4, "notiz", entry.Note);
            }
        }

        yaml.Append("---\n");
        foreach (var chapter in chapters)
        {
            yaml.Append('\n').Append('#', Math.Clamp(chapter.Level, 1, SectionOutline.MaxLevel)).Append(' ')
                .Append(chapter.Title.Replace('\n', ' ').Trim()).Append(" {#").Append(chapter.Key).Append("}\n");
            var body = chapter.Body.Replace("\r\n", "\n", StringComparison.Ordinal).Trim('\n');
            if (body.Length > 0)
            {
                yaml.Append('\n').Append(body).Append('\n');
            }
        }

        return yaml.ToString();
    }

    private static string Quote(string value) => JsonSerializer.Serialize(value, Json);

    private static void Text(StringBuilder yaml, int indent, string key, string? value)
    {
        if (value is not null)
        {
            yaml.Append(' ', indent).Append(key).Append(": ").Append(Quote(value)).Append('\n');
        }
    }

    private static void Scalar(StringBuilder yaml, int indent, string key, string? value)
    {
        if (value is not null)
        {
            yaml.Append(' ', indent).Append(key).Append(": ").Append(value).Append('\n');
        }
    }

    private static void Bool(StringBuilder yaml, string key, bool? value) =>
        Scalar(yaml, 2, key, value is { } b ? (b ? "true" : "false") : null);

    // ----- Lesen -----

    public static ChapterFile Read(string markdown, string fallbackTitle)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        var lines = markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n').ToList();
        Dictionary<string, object?>? yaml = null;
        var start = 0;
        if (lines.Count > 0 && lines[0].Trim() == "---")
        {
            var end = lines.FindIndex(1, l => l.Trim() is "---" or "...");
            if (end > 0)
            {
                yaml = MiniYaml.Parse(lines.GetRange(1, end - 1));
                start = end + 1;
            }
        }

        var own = yaml?.ContainsKey(Marker) == true;
        var warnings = new List<string>();
        var (chapters, intro, h1Count, firstH1) = Split(lines.Skip(start).ToList(), warnings);

        var title = own && yaml!.GetValueOrDefault("titel") is string t && t.Length > 0 ? t : fallbackTitle;
        // Fremde .md: eine einzelne H1 ist der Titel, ihre Unterkapitel rücken eine Ebene hoch (204).
        if (!own && h1Count == 1 && firstH1 is { } h1 && chapters.Count > 0 && chapters[0].Level == 1)
        {
            title = h1.Title.Length > 0 ? h1.Title : title;
            var body = chapters[0].Body;
            chapters.RemoveAt(0);
            if (!string.IsNullOrWhiteSpace(body))
            {
                intro = string.IsNullOrWhiteSpace(intro) ? body : intro + "\n\n" + body;
            }

            chapters = [.. chapters.Select(c => c with { Level = Math.Max(1, c.Level - 1) })];
        }

        if (!string.IsNullOrWhiteSpace(intro))
        {
            var used = chapters.Select(c => c.Key).ToHashSet(StringComparer.Ordinal);
            chapters.Insert(0, new ChapterDto(Kennung.Frei("Einleitung", used), "Einleitung", 1, intro.Trim('\n')));
        }

        if (chapters.Count == 0)
        {
            chapters.Add(new ChapterDto("einleitung", "Einleitung", 1, string.Empty));
        }

        Normalize(chapters);
        MoveFootnotes(chapters);
        var front = own ? Front(yaml!) : new ChapterFrontDto();
        if (yaml is not null && !own)
        {
            warnings.Add("front-matter");
        }

        return new ChapterFile(title.Length > 200 ? title[..200] : title, front, chapters) { Warnings = [.. warnings.Distinct(StringComparer.Ordinal)], OwnFrontMatter = own };
    }

    private static (List<ChapterDto> Chapters, string Intro, int H1Count, ChapterDto? FirstH1) Split(List<string> lines, List<string> warnings)
    {
        var chapters = new List<ChapterDto>();
        var used = new HashSet<string>(StringComparer.Ordinal);
        var body = new StringBuilder();
        var intro = string.Empty;
        string? title = null, key = null;
        var level = 0;
        var inFence = false;
        var h1 = 0;
        ChapterDto? firstH1 = null;

        void Flush()
        {
            var text = body.ToString().Trim('\n');
            if (title is null)
            {
                intro = text;
            }
            else
            {
                var chapter = new ChapterDto(key!, title, level, text);
                chapters.Add(chapter);
                if (level == 1 && firstH1 is null)
                {
                    firstH1 = chapter;
                }
            }

            body.Clear();
        }

        foreach (var line in lines)
        {
            if (Fence().IsMatch(line))
            {
                inFence = !inFence;
            }

            var match = inFence ? Match.Empty : Heading().Match(line);
            if (match.Success && match.Groups[1].Length <= SectionOutline.MaxLevel)
            {
                Flush();
                level = match.Groups[1].Length;
                h1 += level == 1 ? 1 : 0;
                title = match.Groups[2].Value.Trim();
                var wanted = match.Groups[3].Success ? match.Groups[3].Value.ToLowerInvariant() : null;
                key = wanted is not null && Kennung.IstGueltig(wanted) && !used.Contains(wanted) ? wanted : Kennung.Frei(title, used);
                used.Add(key);
                continue;
            }

            if (match.Success)
            {
                // ##### und tiefer: kein Kapitel, sondern fetter Text (191)
                warnings.Add("deep-heading");
                body.Append("**").Append(match.Groups[2].Value.Trim()).Append("**\n");
                continue;
            }

            body.Append(inFence ? line : Clean(line, warnings)).Append('\n');
        }

        Flush();
        return (chapters, intro, h1, firstH1);
    }

    /// <summary>
    /// Fremde Inhalte (204): Bilder nur aus den Anlagen (<c>anlage:</c>) oder eingebettet (<c>data:</c>, wird beim
    /// Bearbeiten eine Anlage); relative und externe Bilder fallen weg, ebenso HTML-Tags. Jedes mit Hinweis.
    /// </summary>
    private static string Clean(string line, List<string> warnings)
    {
        var cleaned = Image().Replace(line, m =>
        {
            var url = m.Groups[2].Value;
            if (url.StartsWith("anlage:", StringComparison.OrdinalIgnoreCase) || url.StartsWith("data:image/png;base64,", StringComparison.OrdinalIgnoreCase)
                || url.StartsWith("data:image/jpeg;base64,", StringComparison.OrdinalIgnoreCase))
            {
                return m.Value;
            }

            warnings.Add(url.Contains("://", StringComparison.Ordinal) ? "image-external" : "image-relative");
            return m.Groups[1].Value;
        });
        return HtmlTag().Replace(cleaned, m =>
        {
            if (m.Value.Contains("://", StringComparison.Ordinal) || m.Value.Contains('@', StringComparison.Ordinal))
            {
                return m.Value;
            }

            if (m.Value.Equals("<br>", StringComparison.OrdinalIgnoreCase) || m.Value.Equals("<br/>", StringComparison.OrdinalIgnoreCase))
            {
                return m.Value;
            }

            warnings.Add("html");
            return string.Empty;
        });
    }

    [GeneratedRegex(@"^ {0,3}\[\^([^\]\s]+)\]:")]
    private static partial Regex FootnoteDefinition();

    [GeneratedRegex(@"\[\^([^\]\s]+)\](?!:)")]
    private static partial Regex FootnoteReference();

    /// <summary>
    /// Fußnoten gehören zum Kapitel (Markdig je Kapitel): Eine fremde .md hat ihre Fußnotentexte meist am Ende, also im
    /// letzten Kapitel. Ein Text, auf den sein Kapitel nicht verweist, wandert in jedes Kapitel, das ihn braucht und
    /// keinen eigenen hat; sonst stünde dort „[^name]“ und der Text fiele weg.
    /// </summary>
    private static void MoveFootnotes(List<ChapterDto> chapters)
    {
        var parsed = chapters.Select(c => SplitFootnotes(c.Body)).ToList();
        var orphans = new List<(int Chapter, string Label, string Text)>();
        for (var i = 0; i < parsed.Count; i++)
        {
            orphans.AddRange(parsed[i].Definitions.Where(d => !parsed[i].References.Contains(d.Label)).Select(d => (i, d.Label, d.Text)));
        }

        if (orphans.Count == 0)
        {
            return;
        }

        var moved = new HashSet<(int, string)>();
        var added = parsed.Select(_ => new List<string>()).ToList();
        for (var i = 0; i < parsed.Count; i++)
        {
            foreach (var label in parsed[i].References.Where(l => parsed[i].Definitions.All(d => d.Label != l)))
            {
                if (orphans.FirstOrDefault(o => o.Label == label && o.Chapter != i) is { Text: not null } orphan)
                {
                    added[i].Add(orphan.Text);
                    moved.Add((orphan.Chapter, label));
                }
            }
        }

        for (var i = 0; i < parsed.Count; i++)
        {
            if (added[i].Count == 0 && parsed[i].Definitions.All(d => !moved.Contains((i, d.Label))))
            {
                continue;
            }

            var keep = parsed[i].Definitions.Where(d => !moved.Contains((i, d.Label))).Select(d => d.Text);
            var parts = new[] { parsed[i].Text }.Concat(keep).Concat(added[i]).Where(p => p.Length > 0);
            chapters[i] = chapters[i] with { Body = string.Join("\n\n", parts) };
        }
    }

    /// <summary>Text ohne Fußnotentexte, die Fußnotentexte (samt eingerückter Fortsetzung) und die Verweise im Text.</summary>
    private static (string Text, List<(string Label, string Text)> Definitions, HashSet<string> References) SplitFootnotes(string body)
    {
        var lines = body.Split('\n');
        var text = new List<string>();
        var definitions = new List<(string Label, string Text)>();
        var references = new HashSet<string>(StringComparer.Ordinal);
        var inFence = false;
        for (var i = 0; i < lines.Length; i++)
        {
            if (Fence().IsMatch(lines[i]))
            {
                inFence = !inFence;
            }

            var match = inFence ? Match.Empty : FootnoteDefinition().Match(lines[i]);
            if (!match.Success)
            {
                text.Add(lines[i]);
                if (!inFence)
                {
                    references.UnionWith(FootnoteReference().Matches(lines[i]).Select(m => m.Groups[1].Value));
                }

                continue;
            }

            // Fortsetzung: direkt folgende Zeilen (auch ohne Einrückung) und nach Leerzeilen eingerückte Absätze.
            var block = new List<string> { lines[i] };
            var j = i + 1;
            while (j < lines.Length && !FootnoteDefinition().IsMatch(lines[j]))
            {
                if (lines[j].Trim().Length > 0)
                {
                    block.Add(lines[j]);
                    j++;
                    continue;
                }

                var next = j;
                while (next < lines.Length && lines[next].Trim().Length == 0)
                {
                    next++;
                }

                if (next < lines.Length && (lines[next].StartsWith("    ", StringComparison.Ordinal) || lines[next].StartsWith('\t')))
                {
                    block.AddRange(lines[j..(next + 1)]);
                    j = next + 1;
                    continue;
                }

                break;
            }

            // Keine doppelte Leerzeile dort, wo der Fußnotentext stand.
            if (j < lines.Length && lines[j].Trim().Length == 0 && (text.Count == 0 || text[^1].Trim().Length == 0))
            {
                j++;
            }

            definitions.Add((match.Groups[1].Value, string.Join('\n', block)));
            references.UnionWith(block.Skip(1).Concat([lines[i][match.Length..]]).SelectMany(l => FootnoteReference().Matches(l).Select(m => m.Groups[1].Value)));
            i = j - 1;
        }

        return (string.Join('\n', text).Trim('\n'), definitions, references);
    }

    /// <summary>Die erste Ebene ist 1, und keine springt mehr als eine Ebene tiefer.</summary>
    private static void Normalize(List<ChapterDto> chapters)
    {
        var previous = 0;
        for (var i = 0; i < chapters.Count; i++)
        {
            var level = Math.Clamp(chapters[i].Level, 1, Math.Min(previous + 1, SectionOutline.MaxLevel));
            if (level != chapters[i].Level)
            {
                chapters[i] = chapters[i] with { Level = level };
            }

            previous = level;
        }
    }

    private static ChapterFrontDto Front(Dictionary<string, object?> yaml)
    {
        static string? S(Dictionary<string, object?> map, string key) => map.GetValueOrDefault(key) as string;
        static bool? B(Dictionary<string, object?> map, string key) => S(map, key) switch { "true" => true, "false" => false, _ => null };
        static DateOnly? D(Dictionary<string, object?> map, string key) =>
            DateOnly.TryParseExact(S(map, key), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

        PdfSettingsDto? settings = null;
        if (yaml.GetValueOrDefault("pdf") is Dictionary<string, object?> pdf)
        {
            settings = new PdfSettingsDto
            {
                ChapterOnNewPage = B(pdf, "kapitelNeueSeite"),
                TocDepth = int.TryParse(S(pdf, "inhaltsverzeichnis"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var depth) ? Math.Clamp(depth, 0, PdfSettingsDto.MaxTocDepth) : null,
                Numbering = B(pdf, "nummerierung"),
                Cover = B(pdf, "deckblatt"),
                RelatedDocuments = B(pdf, "mitgeltende"),
                HideEmptyRelated = B(pdf, "leereMitgeltendeAusblenden"),
                ChangeLog = B(pdf, "aenderungsverzeichnis"),
                BandedTables = B(pdf, "tabellenGebaendert"),
                HideEmptyChapters = B(pdf, "leereKapitelAusblenden"),
                DraftWatermark = B(pdf, "wasserzeichenEntwurf"),
                LetterMode = B(pdf, "brief"),
            };
        }

        LetterDto? letter = null;
        if (yaml.GetValueOrDefault("brief") is Dictionary<string, object?> brief)
        {
            letter = new LetterDto
            {
                SenderName = S(brief, "absenderName"),
                SenderAddress = S(brief, "absenderAdresse"),
                RecipientName = S(brief, "empfaengerName"),
                RecipientAddress = S(brief, "empfaengerAdresse"),
                Subject = S(brief, "betreff"),
            };
        }

        var related = (yaml.GetValueOrDefault("mitgeltende") as List<object?> ?? []).OfType<Dictionary<string, object?>>()
            .Where(m => Guid.TryParse(S(m, "id"), out _))
            .Select(m => new RelatedDocumentDto(Guid.Parse(S(m, "id")!), S(m, "titel") ?? string.Empty, D(m, "datum")) { Number = S(m, "nummer") }).ToList();
        var history = (yaml.GetValueOrDefault("fassungen") as List<object?> ?? []).OfType<Dictionary<string, object?>>()
            .Where(m => int.TryParse(S(m, "nummer"), NumberStyles.Integer, CultureInfo.InvariantCulture, out _) && D(m, "datum") is not null)
            .Select(m => new ChangeLogEntryDto(int.Parse(S(m, "nummer")!, CultureInfo.InvariantCulture), D(m, "datum")!.Value, S(m, "person") ?? string.Empty, S(m, "notiz"))).ToList();

        return new ChapterFrontDto
        {
            Subtitle = S(yaml, "untertitel"),
            LayoutTemplateId = Guid.TryParse(S(yaml, "layout"), out var layout) ? layout : null,
            LayoutVersion = int.TryParse(S(yaml, "layoutVersion"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var version) ? version : null,
            Settings = settings,
            Letter = letter,
            Related = related,
            History = history,
        };
    }

    [GeneratedRegex(@"\[\[dokument:([0-9a-fA-F-]{36}|[Dd]-?\d{1,12})(?:\|([^\]]*))?\]\]")]
    private static partial Regex DocumentLink();

    /// <summary>
    /// Verlinkte Dokumente (196) in der Reihenfolge ihres ersten Auftretens, mit dem Text des Links. Das Ziel ist die
    /// Kennung oder die Dokumentnummer (234), je nachdem, wie der Link geschrieben ist.
    /// </summary>
    public static IReadOnlyList<(DocumentLinkTarget Target, string? Text)> DocumentLinks(IEnumerable<ChapterDto> chapters)
    {
        ArgumentNullException.ThrowIfNull(chapters);
        var result = new List<(DocumentLinkTarget, string?)>();
        foreach (Match m in chapters.SelectMany(c => DocumentLink().Matches(c.Body)))
        {
            var target = DocumentLinkTarget.Parse(m.Groups[1].Value);
            if (target is not null && result.All(r => r.Item1 != target))
            {
                result.Add((target, m.Groups[2].Success ? m.Groups[2].Value.Trim() : null));
            }
        }

        return result;
    }

    /// <summary>Text für die Suche (206): Titel und Kapitel ohne Auszeichnung.</summary>
    public static string PlainText(string title, IEnumerable<ChapterDto> chapters)
    {
        ArgumentNullException.ThrowIfNull(chapters);
        var text = new StringBuilder(title).Append('\n');
        foreach (var chapter in chapters)
        {
            text.Append(chapter.Title).Append('\n').Append(Markdig.Markdown.ToPlainText(chapter.Body)).Append('\n');
        }

        return text.ToString();
    }
}

/// <summary>
/// Das bisschen YAML, das der Vorspann braucht: Schlüssel und Werte, eingerückte Abschnitte, Listen von Abschnitten,
/// Blöcke mit <c>|</c>. Werte in doppelten Anführungszeichen wie JSON.
/// </summary>
public static class MiniYaml
{
    public static Dictionary<string, object?> Parse(IReadOnlyList<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var list = lines.Where(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith('#')).ToList();
        var i = 0;
        return Map(list, ref i, Indent(list.FirstOrDefault() ?? string.Empty));
    }

    private static int Indent(string line) => line.Length - line.TrimStart(' ').Length;

    private static Dictionary<string, object?> Map(List<string> lines, ref int i, int indent)
    {
        var map = new Dictionary<string, object?>(StringComparer.Ordinal);
        while (i < lines.Count && Indent(lines[i]) == indent && !lines[i].TrimStart().StartsWith("- ", StringComparison.Ordinal))
        {
            var line = lines[i].Trim();
            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0)
            {
                i++;
                continue;
            }

            var key = line[..colon].Trim();
            var rest = line[(colon + 1)..].Trim();
            i++;
            if (rest is "|" or "|-" or ">" or ">-")
            {
                var block = new List<string>();
                while (i < lines.Count && Indent(lines[i]) > indent)
                {
                    block.Add(lines[i].Trim());
                    i++;
                }

                map[key] = string.Join(rest.StartsWith('>') ? " " : "\n", block);
            }
            else if (rest.Length == 0 && i < lines.Count && Indent(lines[i]) > indent)
            {
                map[key] = lines[i].TrimStart().StartsWith("- ", StringComparison.Ordinal) ? List(lines, ref i, Indent(lines[i])) : Map(lines, ref i, Indent(lines[i]));
            }
            else
            {
                map[key] = Scalar(rest);
            }
        }

        return map;
    }

    private static List<object?> List(List<string> lines, ref int i, int indent)
    {
        var list = new List<object?>();
        while (i < lines.Count && Indent(lines[i]) == indent && lines[i].TrimStart().StartsWith("- ", StringComparison.Ordinal))
        {
            var item = lines[i].TrimStart()[2..];
            if (item.Contains(':', StringComparison.Ordinal) && !item.StartsWith('"'))
            {
                // „- schlüssel: wert“: ein Abschnitt, dessen erste Zeile auf der Zeile des Strichs steht
                lines[i] = new string(' ', indent + 2) + item;
                list.Add(Map(lines, ref i, indent + 2));
            }
            else
            {
                list.Add(Scalar(item.Trim()));
                i++;
            }
        }

        return list;
    }

    private static string? Scalar(string value)
    {
        if (value.StartsWith('"'))
        {
            try
            {
                return JsonSerializer.Deserialize<string>(value);
            }
            catch (JsonException)
            {
                return value.Trim('"');
            }
        }

        if (value.StartsWith('\'') && value.EndsWith('\'') && value.Length >= 2)
        {
            return value[1..^1].Replace("''", "'", StringComparison.Ordinal);
        }

        return value is "~" or "null" ? null : value;
    }
}
