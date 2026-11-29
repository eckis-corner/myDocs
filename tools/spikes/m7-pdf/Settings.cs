namespace M7Spike;

/// <summary>PDF-Einstellungen (199). Im Produkt: global → Layoutvorlage → Dokument; im Spike nur aus dem Vorspann.</summary>
public sealed record PdfSettings
{
    public bool ChapterOnNewPage { get; init; } = true;
    public int TocDepth { get; init; } = 3;          // 0 = kein Verzeichnis
    public bool Numbering { get; init; } = true;
    public bool Cover { get; init; } = true;
    public bool RelatedDocuments { get; init; } = true;
    public bool HideEmptyRelated { get; init; }
    public bool ChangeLog { get; init; } = true;
    public bool BandedTables { get; init; } = true;
    public bool HideEmptyChapters { get; init; }
    public bool LetterMode { get; init; }
    public string? TableStyle { get; init; }

    /// <summary>Der Brief-Modus schaltet Deckblatt, Verzeichnis, Nummern und Seitenumbrüche ab (199).</summary>
    public PdfSettings Effective() => LetterMode
        ? this with { Cover = false, TocDepth = 0, Numbering = false, ChapterOnNewPage = false, ChangeLog = false, RelatedDocuments = false }
        : this;
}

/// <summary>Minimaler YAML-Vorspann: <c>schlüssel: wert</c> und Blöcke mit <c>|</c>. Im Produkt YamlDotNet.</summary>
public sealed class FrontMatter
{
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

    public string Body { get; private set; } = string.Empty;

    public static FrontMatter Parse(string markdown)
    {
        var result = new FrontMatter();
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        if (lines.Length == 0 || lines[0].Trim() != "---")
        {
            result.Body = markdown;
            return result;
        }

        var i = 1;
        for (; i < lines.Length && lines[i].Trim() != "---"; i++)
        {
            var line = lines[i];
            var colon = line.IndexOf(':');
            if (colon <= 0 || char.IsWhiteSpace(line[0]))
            {
                continue;
            }

            var key = line[..colon].Trim();
            var value = line[(colon + 1)..].Trim();
            if (value == "|")
            {
                var block = new List<string>();
                while (i + 1 < lines.Length && lines[i + 1].StartsWith("  ", StringComparison.Ordinal))
                {
                    block.Add(lines[++i][2..]);
                }

                value = string.Join("\n", block);
            }

            result._values[key] = value;
        }

        result.Body = string.Join("\n", lines.Skip(i + 1));
        return result;
    }

    public string? this[string key] => _values.TryGetValue(key, out var v) ? v : null;

    public IEnumerable<KeyValuePair<string, string>> WithPrefix(string prefix) =>
        _values.Where(kv => kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    public bool Flag(string key, bool fallback) => this[key] is { } v ? v is "true" or "ja" or "1" : fallback;

    public PdfSettings Settings() => new()
    {
        ChapterOnNewPage = Flag("kapitelNeueSeite", true),
        TocDepth = int.TryParse(this["inhaltsverzeichnis"], out var depth) ? depth : 3,
        Numbering = Flag("nummerierung", true),
        Cover = Flag("deckblatt", true),
        RelatedDocuments = Flag("mitgeltende", true),
        HideEmptyRelated = Flag("leereMitgeltendeAusblenden", false),
        ChangeLog = Flag("aenderungsverzeichnis", true),
        BandedTables = Flag("tabellenGebaendert", true),
        HideEmptyChapters = Flag("leereKapitelAusblenden", false),
        LetterMode = Flag("brief", false),
        TableStyle = this["tabellenstil"],
    };
}
