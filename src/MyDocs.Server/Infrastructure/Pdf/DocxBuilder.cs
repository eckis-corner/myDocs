using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Markdig;
using Markdig.Syntax;
using MyDocs.Server.Infrastructure.Templates;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Markdown;

namespace MyDocs.Server.Infrastructure.Pdf;

/// <summary>Was in das DOCX einer Fassung geht (197).</summary>
public sealed record RenditionInput(string Title, ChapterFrontDto Front, IReadOnlyList<ChapterDto> Chapters, PdfSettingsDto Settings,
    Func<string, string?> Placeholder, Func<Guid, ImageData?> Image)
{
    /// <summary>Vorschau des Arbeitsstands: Wasserzeichen „Entwurf“ (199).</summary>
    public bool Watermark { get; init; }
}

public sealed record RenditionResult(byte[] Docx, IReadOnlyList<string> Warnings, IReadOnlyList<string> AddedStyles, bool HasContentAnchor);

/// <summary>
/// Fassung + Layoutvorlage → DOCX (197, Spike M7.0). Die Vorlage liefert Formatvorlagen, Kopf- und Fußzeilen, Ränder und
/// das Deckblatt (alles vor <c>{{Inhalt}}</c>, wenn es mit einem Umbruch endet, 221); myDocs liefert nur die Struktur.
/// </summary>
public static partial class DocxBuilder
{
    [GeneratedRegex(@"\{\{\s*Inhalt\s*\}\}")]
    private static partial Regex ContentAnchor();

    /// <summary>Word-Felder, die beim Bauen ihren Wert bekommen (220); sonst stünde dort etwa der Name der Arbeitsdatei.</summary>
    private static readonly string[] FrozenFields = ["FILENAME", "TITLE", "AUTHOR", "SAVEDATE", "CREATEDATE", "PRINTDATE", "LASTSAVEDBY"];

    public static RenditionResult Build(byte[] template, RenditionInput input)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(input);
        // Bekannte Platzhalter ohne Wert werden leer, unbekannte bleiben stehen (201).
        var resolve = input.Placeholder;
        input = input with { Placeholder = name => resolve(name) ?? (MyDocs.Shared.Templates.PlaceholderNames.IsKnown(name) ? string.Empty : null) };
        var settings = input.Settings.LetterMode == true
            ? input.Settings with { Cover = false, TocDepth = 0, Numbering = false, ChapterOnNewPage = false, ChangeLog = false, RelatedDocuments = false }
            : input.Settings;
        var warnings = new List<string>();

        using var stream = new MemoryStream();
        stream.Write(template);
        stream.Position = 0;
        bool hasAnchor;
        List<string> added;
        using (var doc = WordprocessingDocument.Open(stream, true))
        {
            if (doc.DocumentType == WordprocessingDocumentType.Template)
            {
                doc.ChangeDocumentType(WordprocessingDocumentType.Document);
            }

            var main = doc.MainDocumentPart!;
            var body = main.Document!.Body!;
            var map = new StyleMap(main);
            var ids = ResolveStyles(map, settings);

            var sect = body.Elements<SectionProperties>().LastOrDefault() ?? body.Descendants<SectionProperties>().LastOrDefault();
            var pageWidth = (long)(sect?.GetFirstChild<PageSize>()?.Width?.Value ?? 11906);
            var margin = sect?.GetFirstChild<PageMargin>();
            var textWidthTwips = pageWidth - (margin?.Left?.Value ?? 1418) - (margin?.Right?.Value ?? 1418);

            // Anker {{Inhalt}}; Deckblatt nur, wenn der Teil davor mit einem Umbruch endet (221)
            var anchor = body.Elements<Paragraph>().FirstOrDefault(p => ContentAnchor().IsMatch(OfficeFiles.TextOf(p)));
            hasAnchor = anchor is not null;
            var before = anchor is null ? body.Elements<Paragraph>().ToList() : body.Elements().TakeWhile(e => e != anchor).OfType<Paragraph>().ToList();
            var hasText = before.Any(p => OfficeFiles.TextOf(p).Trim().Length > 0);
            var endsWithBreak = anchor is not null
                && ((anchor.PreviousSibling<Paragraph>() is { } last && (last.Descendants<Break>().Any(b => b.Type?.Value == BreakValues.Page) || last.Descendants<SectionProperties>().Any()))
                    || anchor.ParagraphProperties?.PageBreakBefore is not null);
            var templateCover = anchor is not null && endsWithBreak && hasText;
            var letterhead = anchor is not null && !endsWithBreak && hasText;
            if (templateCover && settings.Cover != true)
            {
                foreach (var p in before.Where(p => !p.Descendants<SectionProperties>().Any()))
                {
                    p.Remove();
                }

                templateCover = false;
            }

            var atPageStart = anchor is null ? !hasText : !hasText || templateCover;

            var chapters = input.Chapters;
            var levels = chapters.Select(c => c.Level).ToList();
            var numbers = SectionOutline.Numbers(levels);
            var visible = Enumerable.Range(0, chapters.Count).Where(i => settings.HideEmptyChapters != true || !IsEmpty(chapters, i)).ToList();
            var context = VerweisKontext.Aus(visible.Select(i => new DocumentSectionView(chapters[i].Title, chapters[i].Key, chapters[i].Level, chapters[i].Body)));
            var writer = new DocxWriter(main, ids, settings.BandedTables == true, textWidthTwips * 635, context, input.Placeholder, input.Image);

            var output = new List<OpenXmlElement>();
            if (settings.Cover == true && !templateCover && !letterhead)
            {
                output.Add(DocxWriter.Para(ids.Normal, [], p => p.SpacingBetweenLines = new SpacingBetweenLines { Before = "3600" }));
                output.Add(DocxWriter.Para(map.Find("title") ?? ids.Normal, [DocxWriter.TextRun(input.Title)]));
                if (input.Front.Subtitle is { } subtitle)
                {
                    output.Add(DocxWriter.Para(map.Find("subtitle") ?? ids.Normal, [DocxWriter.TextRun(subtitle)]));
                }

                var line = string.Join(" · ", new[] { input.Placeholder("Fassung") is { } f ? $"Fassung {f}" : null, input.Placeholder("Datum"), input.Placeholder("Autor") }.Where(x => x is not null));
                output.Add(DocxWriter.Para(ids.Normal, [DocxWriter.TextRun(line)]));
                output.Add(PageBreak());
                atPageStart = true;
            }

            var tocHeading = map.Find("toc heading") ?? ids.Headings[0];
            if (settings.TocDepth is > 0)
            {
                output.Add(DocxWriter.Para(tocHeading, [DocxWriter.TextRun("Inhalt")], p => Unnumbered(p, map)));
                output.Add(TocField(ids.Normal, settings.TocDepth.Value));
                atPageStart = false;
            }

            if (settings.ChangeLog == true && input.Front.History.Count > 0)
            {
                output.Add(DocxWriter.Para(tocHeading, [DocxWriter.TextRun("Änderungsverzeichnis")], p =>
                {
                    Unnumbered(p, map);
                    p.PageBreakBefore = new PageBreakBefore { Val = false };
                    if (settings.TocDepth is > 0) { p.SpacingBetweenLines = new SpacingBetweenLines { Before = "480" }; }
                }));
                var table = new StringBuilder("| Fassung | Datum | Person | Änderung |\n|---|---|---|---|\n");
                foreach (var entry in input.Front.History)
                {
                    table.Append(CultureInfo.InvariantCulture, $"| {entry.Number} | {entry.Date:dd.MM.yyyy} | {Cell(entry.Person)} | {Cell(entry.Note ?? string.Empty)} |\n");
                }

                output.AddRange(writer.Blocks(Parse(table.ToString())));
                atPageStart = false;
            }

            if ((settings.TocDepth is > 0 || (settings.ChangeLog == true && input.Front.History.Count > 0)) && settings.ChapterOnNewPage != true)
            {
                output.Add(PageBreak());
                atPageStart = true;
            }

            var bookmark = 100;
            foreach (var i in visible)
            {
                var chapter = chapters[i];
                if (Heading(chapter, numbers[i], ids, map, settings, ref atPageStart, bookmark++) is { } heading)
                {
                    output.Add(heading);
                }

                output.AddRange(writer.Blocks(Parse(chapter.Body)));
            }

            // Mitgeltende Dokumente als letztes Hauptkapitel (196)
            if (settings.RelatedDocuments == true && (input.Front.Related.Count > 0 || settings.HideEmptyRelated != true))
            {
                var number = (visible.Count(i => chapters[i].Level == 1) + 1).ToString(CultureInfo.InvariantCulture);
                output.Add(Heading(new ChapterDto("mitgeltende", "Mitgeltende Dokumente", 1, string.Empty), number, ids, map, settings, ref atPageStart, bookmark++)!);
                if (input.Front.Related.Count == 0)
                {
                    output.Add(DocxWriter.Para(ids.Normal, [DocxWriter.TextRun("Keine mitgeltenden Dokumente vorhanden.")]));
                }
                else
                {
                    // Spalte „Nr.“ (234), sobald ein Dokument eine Nummer hat; Fassungen von davor bleiben ohne.
                    var numbered = input.Front.Related.Any(r => r.Number is not null);
                    var table = new StringBuilder(numbered ? "| Nr. | Titel | Datum |\n|---|---|---|\n" : "| Titel | Datum |\n|---|---|\n");
                    foreach (var related in input.Front.Related)
                    {
                        var numberCell = numbered ? $"| {Cell(related.Number ?? "–")} " : string.Empty;
                        table.Append(CultureInfo.InvariantCulture, $"{numberCell}| {Cell(related.Title)} | {related.Date?.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) ?? "–"} |\n");
                    }

                    output.AddRange(writer.Blocks(Parse(table.ToString())));
                }
            }

            var insertBefore = (OpenXmlElement?)anchor ?? body.Elements<SectionProperties>().LastOrDefault();
            foreach (var element in output)
            {
                if (insertBefore is not null)
                {
                    body.InsertBefore(element, insertBefore);
                }
                else
                {
                    body.Append(element);
                }
            }

            anchor?.Remove();
            map.Save();

            // Platzhalter in Text, Kopf- und Fußzeilen (201) und eingefrorene Word-Felder (220)
            foreach (var root in OfficeFiles.WordRoots(doc))
            {
                foreach (var paragraph in root.Descendants<Paragraph>().ToList())
                {
                    OfficeFiles.ReplaceInParagraph(paragraph, input.Placeholder);
                }

                FreezeFields(root, input);
                root.Save();
            }

            if (input.Watermark)
            {
                AddWatermark(main, body);
            }

            doc.PackageProperties.Title = input.Title;
            doc.PackageProperties.Creator = input.Placeholder("Autor");
            main.Document.Save();
            warnings.AddRange(writer.Warnings.Distinct());
            added = map.Added;
        }

        return new RenditionResult(stream.ToArray(), warnings, added, hasAnchor);
    }

    private static MarkdownDocument Parse(string markdown) => Markdig.Markdown.Parse(markdown, MarkdownService.Pipeline);

    private static string Cell(string text) => text.Replace("|", "/", StringComparison.Ordinal).Replace('\n', ' ');

    private static bool IsEmpty(IReadOnlyList<ChapterDto> chapters, int index)
    {
        var end = index + 1;
        while (end < chapters.Count && chapters[end].Level > chapters[index].Level)
        {
            end++;
        }

        return chapters.Skip(index).Take(end - index).All(c => string.IsNullOrWhiteSpace(c.Body));
    }

    private static StyleIds ResolveStyles(StyleMap map, PdfSettingsDto settings)
    {
        var normal = map.Ensure("normal", () => StyleMap.Paragraph("Normal", "Normal", basedOn: null));
        var headings = Enumerable.Range(1, 4).Select(level => map.Ensure($"heading {level}", () =>
            StyleMap.Paragraph($"myDocsHeading{level}", $"heading {level}", normal, (ppr, rpr) =>
            {
                ppr.KeepNext = new KeepNext();
                ppr.SpacingBetweenLines = new SpacingBetweenLines { Before = "240", After = "120" };
                ppr.OutlineLevel = new OutlineLevel { Val = level - 1 };
                rpr.Bold = new Bold();
                rpr.FontSize = new FontSize { Val = (32 - (4 * (level - 1))).ToString(CultureInfo.InvariantCulture) };
            }))).ToArray();
        var caption = map.Ensure("caption", () => StyleMap.Paragraph("myDocsCaption", "caption", normal, (_, rpr) =>
        {
            rpr.Italic = new Italic();
            rpr.FontSize = new FontSize { Val = "18" };
        }));
        var footnoteText = map.Ensure("footnote text", () => StyleMap.Paragraph("myDocsFootnoteText", "footnote text", normal, (ppr, rpr) =>
        {
            ppr.SpacingBetweenLines = new SpacingBetweenLines { After = "0" };
            rpr.FontSize = new FontSize { Val = "18" };
        }));
        var footnoteRef = map.Ensure("footnote reference", () => new Style(
            new StyleName { Val = "footnote reference" },
            new StyleRunProperties(new VerticalTextAlignment { Val = VerticalPositionValues.Superscript }))
        { Type = StyleValues.Character, StyleId = "myDocsFootnoteReference" });
        var quote = map.Ensure("quote", () => StyleMap.Paragraph("myDocsQuote", "Quote", normal, (ppr, rpr) =>
        {
            ppr.Indentation = new Indentation { Left = "567" };
            rpr.Italic = new Italic();
        }));
        var listParagraph = map.Ensure("list paragraph", () => StyleMap.Paragraph("myDocsListParagraph", "List Paragraph", normal, (ppr, _) =>
            ppr.SpacingBetweenLines = new SpacingBetweenLines { After = "60" }));
        var code = map.Ensure("mydocs code", () => StyleMap.Paragraph("myDocsCode", "myDocs Code", normal, (ppr, rpr) =>
        {
            ppr.Shading = new Shading { Val = ShadingPatternValues.Clear, Fill = "F2F2F2", Color = "auto" };
            ppr.SpacingBetweenLines = new SpacingBetweenLines { After = "0", Line = "240", LineRule = LineSpacingRuleValues.Auto };
            rpr.RunFonts = new RunFonts { Ascii = "Courier New", HighAnsi = "Courier New", ComplexScript = "Courier New" };
            rpr.FontSize = new FontSize { Val = "18" };
        }));
        var hyperlink = map.Ensure("hyperlink", () => new Style(
            new StyleName { Val = "Hyperlink" },
            new StyleRunProperties(new Color { Val = "0563C1" }, new Underline { Val = UnderlineValues.Single }))
        { Type = StyleValues.Character, StyleId = "myDocsHyperlink" });

        // Tabellenformat: das gebänderte myDocs-Format oder „Grid Table 4“ der Vorlage, sonst „Table Grid“.
        var tableStyle = map.Get("mydocs table") ?? map.Get("grid table 4 accent 1") ?? map.Get("grid table 4 accent 5") ?? map.Get("table grid");
        var table = tableStyle?.StyleId?.Value ?? map.Ensure("table grid", () => new Style(
            new StyleName { Val = "Table Grid" },
            new StyleTableProperties(new TableBorders(
                new TopBorder { Val = BorderValues.Single, Size = 4, Color = "auto" },
                new LeftBorder { Val = BorderValues.Single, Size = 4, Color = "auto" },
                new BottomBorder { Val = BorderValues.Single, Size = 4, Color = "auto" },
                new RightBorder { Val = BorderValues.Single, Size = 4, Color = "auto" },
                new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4, Color = "auto" },
                new InsideVerticalBorder { Val = BorderValues.Single, Size = 4, Color = "auto" })))
        { Type = StyleValues.Table, StyleId = "myDocsTableGrid" });
        var hasBanding = tableStyle?.Elements<TableStyleProperties>().Any(t => t.Type?.Value == TableStyleOverrideValues.Band1Horizontal) == true;
        _ = settings;
        return new StyleIds(normal, headings, caption, footnoteText, footnoteRef, quote, listParagraph, code, hyperlink, table, hasBanding);
    }

    /// <summary>
    /// Überschrift eines Kapitels: Einstellungen wirken ausdrücklich am Absatz (222), damit sie die Vorlage überstimmen.
    /// Briefe haben keine Überschriften (199): im Brief-Modus keine.
    /// </summary>
    private static Paragraph? Heading(ChapterDto chapter, string number, StyleIds ids, StyleMap map, PdfSettingsDto settings, ref bool atPageStart, int bookmarkId)
    {
        if (settings.LetterMode == true)
        {
            atPageStart = false;
            return null;
        }

        var level = Math.Clamp(chapter.Level, 1, 4);
        var numberedByTemplate = map.IsNumbered($"heading {level}");
        var ppr = new ParagraphProperties(new ParagraphStyleId { Val = ids.Headings[level - 1] })
        {
            PageBreakBefore = new PageBreakBefore { Val = settings.ChapterOnNewPage == true && level == 1 && !atPageStart },
        };
        if (numberedByTemplate && settings.Numbering != true)
        {
            ppr.NumberingProperties = new NumberingProperties(new NumberingLevelReference { Val = 0 }, new NumberingId { Val = 0 });
        }

        var id = bookmarkId.ToString(CultureInfo.InvariantCulture);
        var paragraph = new Paragraph(ppr, new BookmarkStart { Id = id, Name = DocxWriter.Bookmark("k", chapter.Key) });
        paragraph.Append(DocxWriter.TextRun(settings.Numbering == true && !numberedByTemplate ? $"{number} {chapter.Title}" : chapter.Title));
        paragraph.Append(new BookmarkEnd { Id = id });
        atPageStart = false;
        return paragraph;
    }

    private static void Unnumbered(ParagraphProperties ppr, StyleMap map)
    {
        if (map.IsNumbered("toc heading") || (map.Find("toc heading") is null && map.IsNumbered("heading 1")))
        {
            ppr.NumberingProperties = new NumberingProperties(new NumberingLevelReference { Val = 0 }, new NumberingId { Val = 0 });
        }

        ppr.OutlineLevel = new OutlineLevel { Val = 9 };
    }

    private static Paragraph PageBreak() => new(new Run(new Break { Type = BreakValues.Page }));

    private static Paragraph TocField(string normal, int depth) => new(
        new ParagraphProperties(new ParagraphStyleId { Val = normal }),
        new Run(new FieldChar { FieldCharType = FieldCharValues.Begin, Dirty = true }),
        new Run(new FieldCode($" TOC \\o \"1-{Math.Clamp(depth, 1, PdfSettingsDto.MaxTocDepth)}\" \\h \\z \\u ") { Space = SpaceProcessingModeValues.Preserve }),
        new Run(new FieldChar { FieldCharType = FieldCharValues.Separate }),
        new Run(new Text("Das Verzeichnis wird beim Erzeugen des PDF aktualisiert.")),
        new Run(new FieldChar { FieldCharType = FieldCharValues.End }));

    /// <summary>Word-Felder wie FILENAME oder SAVEDATE durch Titel, Autor und Datum der Fassung ersetzen (220).</summary>
    private static void FreezeFields(OpenXmlElement root, RenditionInput input)
    {
        string? Value(string instruction)
        {
            var name = instruction.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToUpperInvariant();
            return name switch
            {
                "FILENAME" or "TITLE" => input.Title,
                "AUTHOR" or "LASTSAVEDBY" => input.Placeholder("Autor") ?? string.Empty,
                "SAVEDATE" or "CREATEDATE" or "PRINTDATE" => input.Placeholder("Datum") ?? string.Empty,
                _ => null,
            };
        }

        foreach (var simple in root.Descendants<SimpleField>().ToList())
        {
            if (Value(simple.Instruction?.Value ?? string.Empty) is { } value)
            {
                var rpr = simple.Descendants<RunProperties>().FirstOrDefault()?.CloneNode(true) as RunProperties;
                simple.InsertBeforeSelf(DocxWriter.TextRun(value, rpr));
                simple.Remove();
            }
        }

        foreach (var paragraph in root.Descendants<Paragraph>().ToList())
        {
            var runs = paragraph.Descendants<Run>().ToList();
            for (var i = 0; i < runs.Count; i++)
            {
                if (runs[i].GetFirstChild<FieldChar>()?.FieldCharType?.Value != FieldCharValues.Begin)
                {
                    continue;
                }

                var instruction = new StringBuilder();
                int separate = -1, end = -1;
                for (var j = i + 1; j < runs.Count; j++)
                {
                    var type = runs[j].GetFirstChild<FieldChar>()?.FieldCharType?.Value;
                    if (type == FieldCharValues.Separate && separate < 0)
                    {
                        separate = j;
                    }
                    else if (type == FieldCharValues.End)
                    {
                        end = j;
                        break;
                    }
                    else if (separate < 0)
                    {
                        instruction.Append(string.Concat(runs[j].Elements<FieldCode>().Select(c => c.Text)));
                    }
                }

                if (end < 0 || !FrozenFields.Any(f => instruction.ToString().TrimStart().StartsWith(f, StringComparison.OrdinalIgnoreCase)) || Value(instruction.ToString()) is not { } value)
                {
                    continue;
                }

                var rpr = (separate >= 0 && separate + 1 < end ? runs[separate + 1].RunProperties : runs[i].RunProperties)?.CloneNode(true) as RunProperties;
                runs[i].InsertBeforeSelf(DocxWriter.TextRun(value, rpr));
                for (var k = i; k <= end; k++)
                {
                    runs[k].Remove();
                }

                i = end;
            }
        }
    }

    /// <summary>Wasserzeichen „ENTWURF“ hinter dem Text jeder Seite (Vorschau des Arbeitsstands, 199).</summary>
    private static void AddWatermark(MainDocumentPart main, Body body)
    {
        const string Vml = """
            <w:p xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main" xmlns:v="urn:schemas-microsoft-com:vml" xmlns:o="urn:schemas-microsoft-com:office:office"><w:r><w:pict>
              <v:shapetype id="_x0000_t136" coordsize="21600,21600" o:spt="136" adj="10800" path="m@7,l@8,m@5,21600l@6,21600e"><v:path textpathok="t" o:connecttype="custom"/><v:textpath on="t" fitshape="t"/></v:shapetype>
              <v:shape id="PowerPlusWaterMarkObject1" o:spid="_x0000_s2049" type="#_x0000_t136" style="position:absolute;margin-left:0;margin-top:0;width:440pt;height:110pt;rotation:315;z-index:-251655168;mso-position-horizontal:center;mso-position-horizontal-relative:margin;mso-position-vertical:center;mso-position-vertical-relative:margin" o:allowincell="f" fillcolor="#d9d9d9" stroked="f">
                <v:fill opacity=".5"/><v:textpath style="font-family:&quot;Arial&quot;;font-size:1pt" string="ENTWURF"/>
              </v:shape></w:pict></w:r></w:p>
            """;
        var sections = body.Descendants<SectionProperties>().ToList();
        foreach (var header in main.HeaderParts)
        {
            header.Header!.Append(new Paragraph(Vml));
            header.Header.Save();
        }

        foreach (var section in sections.Where(s => !s.Elements<HeaderReference>().Any(h => h.Type?.Value == HeaderFooterValues.Default)))
        {
            var part = main.AddNewPart<HeaderPart>();
            part.Header = new Header(new Paragraph(Vml));
            section.PrependChild(new HeaderReference { Type = HeaderFooterValues.Default, Id = main.GetIdOfPart(part) });
        }
    }
}
