using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace MyDocs.Server.Infrastructure.Pdf;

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
