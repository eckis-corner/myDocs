using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Markdig;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace M7Spike;

public sealed record EmbeddedFont(string Family, string Variant, string Path);

public sealed class BuildResult
{
    public List<string> Warnings { get; } = [];
    public SortedSet<string> UnknownPlaceholders { get; } = [];
    public List<string> AddedStyles { get; set; } = [];
    public bool HeadingsNumberedByTemplate { get; set; }
    public long ElapsedMs { get; set; }
}

/// <summary>Ein Kapitel (191): im Produkt ein Datensatz, im Spike aus den Überschriften der .md.</summary>
public sealed class Chapter
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required int Level { get; init; }
    public string Number { get; set; } = string.Empty;
    public List<Block> Blocks { get; } = [];
    public List<Chapter> Children { get; } = [];
    public bool IsEmpty => Blocks.Count == 0 && Children.All(c => c.IsEmpty);
}

/// <summary>
/// Fassung + Layoutvorlage → DOCX (197). Die Vorlage liefert Formatvorlagen, Kopf- und Fußzeilen, Ränder und das
/// Deckblatt (alles vor <c>{{Inhalt}}</c>); myDocs liefert nur die Struktur.
/// </summary>
public static partial class DocxBuilder
{
    public static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .DisableHtml()
        .UsePipeTables()
        .UseEmphasisExtras(Markdig.Extensions.EmphasisExtras.EmphasisExtraOptions.Strikethrough
            | Markdig.Extensions.EmphasisExtras.EmphasisExtraOptions.Marked
            | Markdig.Extensions.EmphasisExtras.EmphasisExtraOptions.Inserted)
        .UseFootnotes()
        .UseGenericAttributes()
        .Build();

    [GeneratedRegex(@"\{\{\s*Inhalt\s*\}\}")]
    private static partial Regex ContentAnchor();

    public static BuildResult Build(string templatePath, string markdownPath, string outputPath, IReadOnlyList<EmbeddedFont> fonts, bool updateFieldsFlag)
    {
        var watch = Stopwatch.StartNew();
        var result = new BuildResult();
        var front = FrontMatter.Parse(File.ReadAllText(markdownPath));
        var settings = front.Settings().Effective();

        using var stream = new MemoryStream();
        stream.Write(File.ReadAllBytes(templatePath));
        using (var doc = WordprocessingDocument.Open(stream, true))
        {
            if (doc.DocumentType == WordprocessingDocumentType.Template)
            {
                doc.ChangeDocumentType(WordprocessingDocumentType.Document);
            }

            var main = doc.MainDocumentPart!;
            var body = main.Document.Body!;
            var map = new StyleMap(main);
            var ids = ResolveStyles(map, settings);
            result.HeadingsNumberedByTemplate = map.IsNumbered("heading 1");

            // Satzspiegel aus der Vorlage
            var sect = body.Elements<SectionProperties>().LastOrDefault() ?? body.Descendants<SectionProperties>().Last();
            var pageWidth = (long)(sect.GetFirstChild<PageSize>()?.Width?.Value ?? 11906);
            var margin = sect.GetFirstChild<PageMargin>();
            var textWidthTwips = pageWidth - (margin?.Left?.Value ?? 1418) - (margin?.Right?.Value ?? 1418);

            // Ankerpunkt {{Inhalt}}; ohne Anker hinter den Inhalt der Vorlage
            var anchor = body.Elements<Paragraph>().FirstOrDefault(p => ContentAnchor().IsMatch(Placeholders.TextOf(p)));
            var before = anchor is null
                ? body.Elements<Paragraph>().ToList()
                : body.Elements().TakeWhile(e => e != anchor).OfType<Paragraph>().ToList();
            // Deckblatt ist der Teil vor {{Inhalt}} nur, wenn er mit einem Seiten- oder Abschnittsumbruch endet (200).
            // Sonst ist er Briefkopf, Anschriftfeld oder Einleitung und bleibt immer, auch im Brief-Modus.
            var endsWithBreak = anchor is not null
                && (anchor.PreviousSibling<Paragraph>() is { } last
                    && (last.Descendants<Break>().Any(b => b.Type?.Value == BreakValues.Page) || last.Descendants<SectionProperties>().Any())
                    || anchor.ParagraphProperties?.PageBreakBefore is not null);
            var templateHasCover = anchor is not null && endsWithBreak && before.Any(p => Placeholders.TextOf(p).Trim().Length > 0);
            var templateHasLetterhead = anchor is not null && !endsWithBreak && before.Any(p => Placeholders.TextOf(p).Trim().Length > 0);
            if (anchor is not null && templateHasCover && !settings.Cover)
            {
                foreach (var p in before.Where(p => p.Descendants<SectionProperties>().FirstOrDefault() is null))
                {
                    p.Remove();
                }

                templateHasCover = false;
            }

            var atPageStart = anchor is null
                ? before.All(p => Placeholders.TextOf(p).Trim().Length == 0)
                : !before.Any(p => Placeholders.TextOf(p).Trim().Length > 0)
                  || anchor.PreviousSibling<Paragraph>()?.Descendants<Break>().Any(b => b.Type?.Value == BreakValues.Page) == true
                  || anchor.ParagraphProperties?.PageBreakBefore is not null;

            // Kapitel aus der .md
            var markdown = Markdown.Parse(MarkdownWriter.PrepareLinks(front.Body), Pipeline);
            var (intro, chapters) = SplitChapters(markdown, settings);
            var flat = Flatten(chapters).ToList();

            RelatedDocument? Lookup(string id)
            {
                var value = front[$"dokument.{id}"];
                if (value is null)
                {
                    return null;
                }

                var parts = value.Split(';', 2, StringSplitOptions.TrimEntries);
                return new RelatedDocument(id, parts[0], parts.Length > 1 ? parts[1] : null);
            }

            var writer = new MarkdownWriter(main, ids, settings, Path.GetDirectoryName(Path.GetFullPath(markdownPath))!, textWidthTwips * 635,
                target => flat.FirstOrDefault(c => c.Id == target) is { } c ? (settings.Numbering ? c.Number + " " : string.Empty) + c.Title : null,
                Lookup);

            var output = new List<OpenXmlElement>();
            if (settings.Cover && !templateHasCover && !templateHasLetterhead)
            {
                output.Add(MarkdownWriter.Para(ids.Normal, [], p => p.SpacingBetweenLines = new SpacingBetweenLines { Before = "3600" }));
                output.Add(MarkdownWriter.Para(map.Find("title") ?? ids.Normal, [MarkdownWriter.TextRun(front["titel"] ?? "Ohne Titel")]));
                if (front["untertitel"] is { } sub)
                {
                    output.Add(MarkdownWriter.Para(map.Find("subtitle") ?? ids.Normal, [MarkdownWriter.TextRun(sub)]));
                }

                output.Add(MarkdownWriter.Para(ids.Normal, [MarkdownWriter.TextRun($"Fassung {front["fassung"]} · {front["datum"]} · {front["autor"]}")]));
                output.Add(PageBreak());
                atPageStart = true;
            }

            var tocHeading = map.Find("toc heading") ?? ids.Headings[0];
            if (settings.TocDepth > 0)
            {
                output.Add(MarkdownWriter.Para(tocHeading, [MarkdownWriter.TextRun("Inhalt")], NoNumbering(map, tocHeading)));
                output.Add(TocField(ids.Normal, settings.TocDepth));
                atPageStart = false;
            }

            if (settings.ChangeLog && front.WithPrefix("fassung.").Any())
            {
                output.Add(MarkdownWriter.Para(tocHeading, [MarkdownWriter.TextRun("Änderungsverzeichnis")], p =>
                {
                    NoNumbering(map, tocHeading)(p);
                    if (settings.TocDepth > 0) { p.SpacingBetweenLines = new SpacingBetweenLines { Before = "480" }; }
                }));
                var table = new StringBuilder("| Fassung | Datum | Person | Änderung |\n|---|---|---|---|\n");
                foreach (var (key, value) in front.WithPrefix("fassung.").OrderBy(kv => kv.Key, StringComparer.Ordinal))
                {
                    table.Append($"| {key["fassung.".Length..]} | {string.Join(" | ", value.Split(';', StringSplitOptions.TrimEntries))} |\n");
                }

                output.AddRange(writer.Blocks(Markdown.Parse(table.ToString(), Pipeline)));
                atPageStart = false;
            }

            if ((settings.TocDepth > 0 || settings.ChangeLog) && !settings.ChapterOnNewPage && output.Count > 0)
            {
                output.Add(PageBreak());
                atPageStart = true;
            }

            output.AddRange(writer.Blocks(intro));
            if (intro.Count > 0)
            {
                atPageStart = false;
            }

            foreach (var chapter in flat)
            {
                if (settings.HideEmptyChapters && chapter.IsEmpty)
                {
                    continue;
                }

                output.Add(Heading(chapter, ids, map, settings, ref atPageStart));
                output.AddRange(writer.Blocks(chapter.Blocks));
            }

            // Mitgeltende Dokumente als letztes Hauptkapitel (196)
            if (settings.RelatedDocuments && (writer.Related.Count > 0 || !settings.HideEmptyRelated))
            {
                var number = (chapters.Count(c => !(settings.HideEmptyChapters && c.IsEmpty)) + 1).ToString();
                var related = new Chapter { Id = "mitgeltende", Title = "Mitgeltende Dokumente", Level = 1, Number = number };
                output.Add(Heading(related, ids, map, settings, ref atPageStart));
                if (writer.Related.Count == 0)
                {
                    output.Add(MarkdownWriter.Para(ids.Normal, [MarkdownWriter.TextRun("Keine mitgeltenden Dokumente vorhanden.")]));
                }
                else
                {
                    var table = new StringBuilder("| Titel | Datum |\n|---|---|\n");
                    foreach (var r in writer.Related)
                    {
                        table.Append($"| {r.Title} | {r.Date ?? "–"} |\n");
                    }

                    output.AddRange(writer.Blocks(Markdown.Parse(table.ToString(), Pipeline)));
                }
            }

            // Einfügen am Anker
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

            // Platzhalter (201)
            Placeholders.ReplaceAll(doc, key => Resolve(front, key), result.UnknownPlaceholders);

            var settingsPart = main.DocumentSettingsPart ?? main.AddNewPart<DocumentSettingsPart>();
            settingsPart.Settings ??= new Settings();
            if (updateFieldsFlag)
            {
                settingsPart.Settings.Append(new UpdateFieldsOnOpen { Val = true });
            }

            foreach (var font in fonts)
            {
                FontEmbedder.Embed(main, font.Family, font.Variant, font.Path);
            }

            if (fonts.Count > 0)
            {
                FontEmbedder.EnableInSettings(settingsPart.Settings);
            }

            settingsPart.Settings.Save();
            doc.PackageProperties.Title = front["titel"];
            doc.PackageProperties.Creator = front["autor"];
            main.Document.Save();

            result.Warnings.AddRange(writer.Warnings);
            result.AddedStyles = map.Added;
        }

        File.WriteAllBytes(outputPath, stream.ToArray());
        result.ElapsedMs = watch.ElapsedMilliseconds;
        return result;
    }

    private static string? Resolve(FrontMatter front, string key)
    {
        var k = key.Replace("ä", "ae").Replace("Ä", "Ae").Replace("ö", "oe").Replace("ü", "ue");
        if (k.Equals("Absender.Zeile", StringComparison.OrdinalIgnoreCase))
        {
            return front["absender.name"] is { } name
                ? string.Join(" · ", new[] { name }.Concat((front["absender.adresse"] ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries)))
                : null;
        }

        return front[k];
    }

    private static StyleIds ResolveStyles(StyleMap map, PdfSettings settings)
    {
        var normal = map.Ensure("normal", () => StyleMap.Paragraph("Normal", "Normal", basedOn: null));
        var headings = Enumerable.Range(1, 4).Select(level => map.Ensure($"heading {level}", () =>
            StyleMap.Paragraph($"myDocsHeading{level}", $"heading {level}", normal, (ppr, rpr) =>
            {
                ppr.KeepNext = new KeepNext();
                ppr.SpacingBetweenLines = new SpacingBetweenLines { Before = "240", After = "120" };
                ppr.OutlineLevel = new OutlineLevel { Val = level - 1 };
                rpr.Bold = new Bold();
                rpr.FontSize = new FontSize { Val = (32 - (4 * (level - 1))).ToString() };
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

        var tableName = settings.TableStyle ?? "table grid";
        var table = map.Find(tableName) ?? map.Ensure("table grid", () => new Style(
            new StyleName { Val = "Table Grid" },
            new StyleTableProperties(new TableBorders(
                new TopBorder { Val = BorderValues.Single, Size = 4, Color = "auto" },
                new LeftBorder { Val = BorderValues.Single, Size = 4, Color = "auto" },
                new BottomBorder { Val = BorderValues.Single, Size = 4, Color = "auto" },
                new RightBorder { Val = BorderValues.Single, Size = 4, Color = "auto" },
                new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4, Color = "auto" },
                new InsideVerticalBorder { Val = BorderValues.Single, Size = 4, Color = "auto" })))
        { Type = StyleValues.Table, StyleId = "myDocsTableGrid" });
        var hasBanding = map.Get(settings.TableStyle ?? "table grid")?.Elements<TableStyleProperties>()
            .Any(t => t.Type?.Value == TableStyleOverrideValues.Band1Horizontal) == true;

        return new StyleIds(normal, headings, caption, footnoteText, footnoteRef, quote, listParagraph, code, hyperlink, table, hasBanding);
    }

    private static (List<Block> Intro, List<Chapter> Chapters) SplitChapters(MarkdownDocument markdown, PdfSettings settings)
    {
        var intro = new List<Block>();
        var roots = new List<Chapter>();
        var stack = new List<Chapter>();
        foreach (var block in markdown)
        {
            if (block is HeadingBlock { Level: <= 4 } h)
            {
                var title = string.Concat(h.Inline?.Descendants<LiteralInline>().Select(l => l.Content.ToString()) ?? []);
                var id = h.GetAttributes().Id ?? Slug(title);
                var chapter = new Chapter { Id = id, Title = title, Level = h.Level };
                while (stack.Count > 0 && stack[^1].Level >= h.Level)
                {
                    stack.RemoveAt(stack.Count - 1);
                }

                (stack.Count == 0 ? roots : stack[^1].Children).Add(chapter);
                stack.Add(chapter);
            }
            else if (stack.Count > 0)
            {
                stack[^1].Blocks.Add(block);
            }
            else
            {
                intro.Add(block);
            }
        }

        // Nummern berechnet, nicht gespeichert (191); ausgeblendete Kapitel zählen nicht mit
        void Number(List<Chapter> list, string prefix)
        {
            var n = 0;
            foreach (var c in list)
            {
                if (settings.HideEmptyChapters && c.IsEmpty)
                {
                    continue;
                }

                n++;
                c.Number = prefix.Length == 0 ? n.ToString() : $"{prefix}.{n}";
                Number(c.Children, c.Number);
            }
        }

        Number(roots, string.Empty);
        return (intro, roots);
    }

    private static IEnumerable<Chapter> Flatten(IEnumerable<Chapter> chapters)
    {
        foreach (var c in chapters)
        {
            yield return c;
            foreach (var child in Flatten(c.Children))
            {
                yield return child;
            }
        }
    }

    private static int _bookmarkId = 100;

    private static Paragraph Heading(Chapter chapter, StyleIds ids, StyleMap map, PdfSettings settings, ref bool atPageStart)
    {
        if (settings.LetterMode)
        {
            return MarkdownWriter.Para(ids.Normal, [MarkdownWriter.TextRun(chapter.Title, new RunProperties(new Bold()))], p => p.KeepNext = new KeepNext());
        }

        var styleName = $"heading {chapter.Level}";
        var numberedByTemplate = map.IsNumbered(styleName);
        var ppr = new ParagraphProperties(new ParagraphStyleId { Val = ids.Headings[chapter.Level - 1] });
        if (settings.ChapterOnNewPage && chapter.Level == 1 && !atPageStart)
        {
            ppr.PageBreakBefore = new PageBreakBefore();
        }

        if (numberedByTemplate && !settings.Numbering)
        {
            ppr.NumberingProperties = new NumberingProperties(new NumberingLevelReference { Val = 0 }, new NumberingId { Val = 0 });
        }

        var id = (_bookmarkId++).ToString();
        var paragraph = new Paragraph(ppr, new BookmarkStart { Id = id, Name = MarkdownWriter.Bookmark(chapter.Id) });
        var text = settings.Numbering && !numberedByTemplate ? $"{chapter.Number} {chapter.Title}" : chapter.Title;
        paragraph.Append(MarkdownWriter.TextRun(text));
        paragraph.Append(new BookmarkEnd { Id = id });
        atPageStart = false;
        return paragraph;
    }

    private static Action<ParagraphProperties> NoNumbering(StyleMap map, string styleId) => ppr =>
    {
        if (map.IsNumbered("toc heading") || styleId == map.Find("heading 1") && map.IsNumbered("heading 1"))
        {
            ppr.NumberingProperties = new NumberingProperties(new NumberingLevelReference { Val = 0 }, new NumberingId { Val = 0 });
        }

        ppr.OutlineLevel = new OutlineLevel { Val = 9 };
    };

    private static Paragraph PageBreak() => new(new Run(new Break { Type = BreakValues.Page }));

    private static Paragraph TocField(string normal, int depth) => new(
        new ParagraphProperties(new ParagraphStyleId { Val = normal }),
        new Run(new FieldChar { FieldCharType = FieldCharValues.Begin, Dirty = true }),
        new Run(new FieldCode($" TOC \\o \"1-{depth}\" \\h \\z \\u ") { Space = SpaceProcessingModeValues.Preserve }),
        new Run(new FieldChar { FieldCharType = FieldCharValues.Separate }),
        new Run(new Text("Das Verzeichnis wird beim Erzeugen des PDF aktualisiert.")),
        new Run(new FieldChar { FieldCharType = FieldCharValues.End }));

    private static string Slug(string title) => Regex.Replace(title.ToLowerInvariant(), "[^a-z0-9äöüß]+", "-").Trim('-');
}
