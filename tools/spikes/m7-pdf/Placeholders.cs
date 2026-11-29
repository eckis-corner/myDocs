using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace M7Spike;

/// <summary>
/// Platzhalter <c>{{Name}}</c> als Text (201). Word zerteilt Text beim Tippen, Korrigieren oder Formatieren in mehrere
/// Läufe (<c>{{Ti</c> | <c>tel}}</c>); deshalb wird je Absatz über alle Texte gesucht und der Wert in den ersten Lauf
/// geschrieben, die Formatierung des ersten Laufs gilt. Unbekannte Platzhalter bleiben stehen und werden gemeldet.
/// </summary>
public static partial class Placeholders
{
    [GeneratedRegex(@"\{\{\s*([^{}]+?)\s*\}\}")]
    private static partial Regex Pattern();

    public static void ReplaceAll(WordprocessingDocument doc, Func<string, string?> resolve, ISet<string> unknown)
    {
        var main = doc.MainDocumentPart!;
        var roots = new List<OpenXmlPartRootElement> { main.Document };
        roots.AddRange(main.HeaderParts.Select(h => (OpenXmlPartRootElement)h.Header));
        roots.AddRange(main.FooterParts.Select(f => (OpenXmlPartRootElement)f.Footer));
        foreach (var root in roots)
        {
            foreach (var paragraph in root.Descendants<Paragraph>().ToList())
            {
                ReplaceInParagraph(paragraph, resolve, unknown);
            }

            root.Save();
        }
    }

    public static string TextOf(Paragraph paragraph) => string.Concat(paragraph.Descendants<Text>().Select(t => t.Text));

    public static void ReplaceInParagraph(Paragraph paragraph, Func<string, string?> resolve, ISet<string> unknown)
    {
        var searchFrom = 0;
        for (var guard = 0; guard < 200; guard++)
        {
            var texts = paragraph.Descendants<Text>().ToList();
            var full = string.Concat(texts.Select(t => t.Text));
            var match = Pattern().Match(full, searchFrom);
            if (!match.Success)
            {
                break;
            }

            var key = match.Groups[1].Value;
            var value = resolve(key);
            if (value is null)
            {
                unknown.Add(key);
                searchFrom = match.Index + match.Length;
                continue;
            }

            // Lage von Anfang und Ende in den Textknoten
            int pos = 0, startNode = -1, startOffset = 0, endNode = -1, endOffset = 0;
            var end = match.Index + match.Length;
            for (var i = 0; i < texts.Count; i++)
            {
                var len = texts[i].Text.Length;
                if (startNode < 0 && match.Index < pos + len)
                {
                    startNode = i;
                    startOffset = match.Index - pos;
                }

                if (startNode >= 0 && end <= pos + len)
                {
                    endNode = i;
                    endOffset = end - pos;
                    break;
                }

                pos += len;
            }

            var first = texts[startNode];
            var suffix = texts[endNode].Text[endOffset..];
            first.Text = first.Text[..startOffset] + value + (startNode == endNode ? suffix : string.Empty);
            first.Space = SpaceProcessingModeValues.Preserve;
            for (var i = startNode + 1; i <= endNode; i++)
            {
                texts[i].Text = i == endNode ? suffix : string.Empty;
            }

            searchFrom = match.Index; // eingesetzten Wert erneut durchsuchen (Platzhalter im Betreff)
            if (value.Contains('\n'))
            {
                SplitLines(first);
            }
        }
    }

    /// <summary>Mehrzeilige Werte (Anschrift) als Zeilenumbrüche im selben Lauf.</summary>
    private static void SplitLines(Text text)
    {
        var run = text.Parent!;
        var parts = text.Text.Split('\n');
        text.Text = parts[0];
        OpenXmlElement after = text;
        foreach (var part in parts.Skip(1))
        {
            var br = new Break();
            run.InsertAfter(br, after);
            var t = new Text(part) { Space = SpaceProcessingModeValues.Preserve };
            run.InsertAfter(t, br);
            after = t;
        }
    }
}

/// <summary>
/// Formatvorlagen über ihren internen Namen (197): Word speichert <c>w:name="heading 1"</c> in jeder Sprache, die ID ist
/// aber übersetzt (<c>berschrift1</c> in einer deutschen Vorlage, <c>Heading1</c> in einer englischen). Fehlt eine
/// Formatvorlage, legt myDocs eine eigene an und meldet das.
/// </summary>
public sealed class StyleMap
{
    private readonly Dictionary<string, Style> _byName;
    private readonly Styles _styles;

    public StyleMap(MainDocumentPart main)
    {
        var part = main.StyleDefinitionsPart ?? main.AddNewPart<StyleDefinitionsPart>();
        part.Styles ??= new Styles();
        _styles = part.Styles;
        _byName = _styles.Elements<Style>()
            .Where(s => s.StyleName?.Val?.Value is not null && s.StyleId?.Value is not null)
            .GroupBy(s => s.StyleName!.Val!.Value!.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.First());
    }

    public List<string> Added { get; } = [];

    public string? Find(string name) => _byName.TryGetValue(name.ToLowerInvariant(), out var s) ? s.StyleId!.Value : null;

    public Style? Get(string name) => _byName.TryGetValue(name.ToLowerInvariant(), out var s) ? s : null;

    public string Ensure(string name, Func<Style> create)
    {
        if (Find(name) is { } id)
        {
            return id;
        }

        var style = create();
        _styles.Append(style);
        _byName[name.ToLowerInvariant()] = style;
        Added.Add(name);
        return style.StyleId!.Value!;
    }

    /// <summary>Ist die Überschrift in der Vorlage mit einer Liste verbunden (Nummerierung aus der Vorlage)?</summary>
    public bool IsNumbered(string name)
    {
        var style = Get(name);
        while (style is not null)
        {
            if (style.StyleParagraphProperties?.NumberingProperties?.NumberingId is not null)
            {
                return style.StyleParagraphProperties.NumberingProperties.NumberingId.Val?.Value != 0;
            }

            var basedOn = style.BasedOn?.Val?.Value;
            style = basedOn is null ? null : _styles.Elements<Style>().FirstOrDefault(s => s.StyleId?.Value == basedOn);
        }

        return false;
    }

    public void Save() => _styles.Save();

    public static Style Paragraph(string id, string name, string? basedOn = "Normal", Action<StyleParagraphProperties, StyleRunProperties>? setup = null)
    {
        var ppr = new StyleParagraphProperties();
        var rpr = new StyleRunProperties();
        setup?.Invoke(ppr, rpr);
        var style = new Style { Type = StyleValues.Paragraph, StyleId = id };
        style.Append(new StyleName { Val = name });
        if (basedOn is not null)
        {
            style.Append(new BasedOn { Val = basedOn });
        }

        style.Append(new PrimaryStyle());
        if (ppr.HasChildren)
        {
            style.Append(ppr);
        }

        if (rpr.HasChildren)
        {
            style.Append(rpr);
        }

        return style;
    }
}
