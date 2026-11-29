using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Markdig.Extensions.Footnotes;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;
using MdTable = Markdig.Extensions.Tables.Table;
using MdTableRow = Markdig.Extensions.Tables.TableRow;
using MdTableCell = Markdig.Extensions.Tables.TableCell;
using WTable = DocumentFormat.OpenXml.Wordprocessing.Table;
using WTableRow = DocumentFormat.OpenXml.Wordprocessing.TableRow;
using WTableCell = DocumentFormat.OpenXml.Wordprocessing.TableCell;

namespace M7Spike;

/// <summary>Aufgelöste Formatvorlagen-IDs für das Schreiben.</summary>
public sealed record StyleIds(string Normal, string[] Headings, string Caption, string FootnoteText, string FootnoteReference,
    string Quote, string ListParagraph, string Code, string Hyperlink, string Table, bool TableHasBanding);

/// <summary>Ein verlinktes Dokument für „Mitgeltende Dokumente“ (196).</summary>
public sealed record RelatedDocument(string Id, string Title, string? Date);

/// <summary>
/// Schreibt den Text eines Kapitels (Markdig-AST) als OpenXML. Entspricht <c>MarkdownToPdf</c> in cleverDocs, nur mit
/// Word-Elementen statt QuestPDF; die Gestaltung kommt aus den Formatvorlagen der Vorlage, nicht aus dem Code.
/// </summary>
public sealed partial class MarkdownWriter(MainDocumentPart main, StyleIds styles, PdfSettings settings, string baseDirectory,
    long textWidthEmu, Func<string, string?> chapterTitle, Func<string, RelatedDocument?> lookupDocument)
{
    private int _figure;
    private uint _drawingId = 1000;
    private int _bulletNum = -1;

    public List<RelatedDocument> Related { get; } = [];

    public List<string> Warnings { get; } = [];

    public IEnumerable<OpenXmlElement> Blocks(IEnumerable<Block> blocks, int listLevel = 0)
    {
        foreach (var block in blocks)
        {
            foreach (var element in BlockElements(block, listLevel))
            {
                yield return element;
            }
        }
    }

    private IEnumerable<OpenXmlElement> BlockElements(Block block, int listLevel)
    {
        switch (block)
        {
            case ParagraphBlock p when IsFigure(p, out var image):
                foreach (var e in Figure(image!))
                {
                    yield return e;
                }

                break;
            case ParagraphBlock p:
                yield return Para(styles.Normal, Inlines(p.Inline));
                break;
            case QuoteBlock q:
                foreach (var child in q.OfType<ParagraphBlock>())
                {
                    yield return Para(styles.Quote, Inlines(child.Inline));
                }

                break;
            case ListBlock list:
                foreach (var e in List(list, listLevel))
                {
                    yield return e;
                }

                break;
            case FencedCodeBlock or CodeBlock:
                var leaf = (LeafBlock)block;
                foreach (var line in leaf.Lines.Lines.Take(leaf.Lines.Count))
                {
                    yield return Para(styles.Code, [TextRun(line.ToString())]);
                }

                break;
            case MdTable table:
                yield return Table(table);
                yield return new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }));
                break;
            case ThematicBreakBlock:
                Warnings.Add("Trennlinie entfernt (wie cleverDocs)");
                break;
            case HtmlBlock:
                Warnings.Add("HTML entfernt");
                break;
            case FootnoteGroup:
                break;
            case HeadingBlock h:
                // Überschriften im Kapiteltext sind aus (191); im Spike als fetter Absatz
                Warnings.Add($"Überschrift im Text: {h.Inline?.FirstChild}");
                yield return Para(styles.Normal, Inlines(h.Inline).Select(r => { if (r is Run run) { Bold(run); } return r; }));
                break;
            default:
                Warnings.Add("Nicht unterstützt: " + block.GetType().Name);
                break;
        }
    }

    // ----- Absätze und Läufe -----

    public static Paragraph Para(string styleId, IEnumerable<OpenXmlElement> content, Action<ParagraphProperties>? setup = null)
    {
        var ppr = new ParagraphProperties(new ParagraphStyleId { Val = styleId });
        setup?.Invoke(ppr);
        var p = new Paragraph(ppr);
        foreach (var c in content)
        {
            p.Append(c);
        }

        return p;
    }

    public static Run TextRun(string text, RunProperties? rpr = null)
    {
        var run = new Run();
        if (rpr is not null)
        {
            run.Append(rpr);
        }

        run.Append(new Text(text) { Space = SpaceProcessingModeValues.Preserve });
        return run;
    }

    private static void Bold(Run run)
    {
        run.RunProperties ??= new RunProperties();
        run.RunProperties.Bold ??= new Bold();
    }

    private sealed record Format(bool Bold, bool Italic, bool Strike, bool Mark, bool Code, bool Key)
    {
        public RunProperties? Properties(string? charStyle = null)
        {
            if (!Bold && !Italic && !Strike && !Mark && !Code && !Key && charStyle is null)
            {
                return null;
            }

            // Reihenfolge nach dem Schema von rPr
            var rpr = new RunProperties();
            if (charStyle is not null) { rpr.Append(new RunStyle { Val = charStyle }); }
            if (Code || Key) { rpr.RunFonts = new RunFonts { Ascii = "Courier New", HighAnsi = "Courier New", ComplexScript = "Courier New" }; }
            if (Bold) { rpr.Bold = new Bold(); }
            if (Italic) { rpr.Italic = new Italic(); }
            if (Strike) { rpr.Append(new Strike()); }
            if (Key) { rpr.Append(new Border { Val = BorderValues.Single, Size = 4, Space = 0, Color = "808080" }); }
            if (Code || Key) { rpr.FontSize = new FontSize { Val = "18" }; }
            if (Mark) { rpr.Append(new Highlight { Val = HighlightColorValues.Yellow }); }
            if (Code) { rpr.Append(new Shading { Val = ShadingPatternValues.Clear, Fill = "EEEEEE", Color = "auto" }); }
            return rpr;
        }
    }

    private IEnumerable<OpenXmlElement> Inlines(ContainerInline? container, Format? format = null)
    {
        format ??= new Format(false, false, false, false, false, false);
        if (container is null)
        {
            yield break;
        }

        foreach (var inline in container)
        {
            switch (inline)
            {
                case LiteralInline literal:
                    yield return TextRun(literal.Content.ToString(), format.Properties());
                    break;
                case EmphasisInline em:
                    var next = (em.DelimiterChar, em.DelimiterCount) switch
                    {
                        ('*' or '_', 2) => format with { Bold = true },
                        ('*' or '_', 1) => format with { Italic = true },
                        ('*' or '_', 3) => format with { Bold = true, Italic = true },
                        ('~', 2) => format with { Strike = true },
                        ('=', 2) => format with { Mark = true },
                        ('+', 2) => format with { Key = true },
                        _ => format,
                    };
                    foreach (var e in Inlines(em, next))
                    {
                        yield return e;
                    }

                    break;
                case CodeInline code:
                    yield return TextRun(code.Content, (format with { Code = true }).Properties());
                    break;
                case LineBreakInline br:
                    yield return br.IsHard ? new Run(new Break()) : TextRun(" ", format.Properties());
                    break;
                case FootnoteLink { IsBackLink: false } link:
                    yield return FootnoteReference(link.Footnote);
                    break;
                case LinkInline { IsImage: true }:
                    Warnings.Add("Bild im Fließtext entfernt (nur als eigener Absatz)");
                    break;
                case LinkInline link:
                    foreach (var e in Link(link, format))
                    {
                        yield return e;
                    }

                    break;
                case AutolinkInline auto:
                    yield return ExternalLink(auto.Url, [TextRun(auto.Url, format.Properties(styles.Hyperlink))]);
                    break;
                case HtmlInline:
                    Warnings.Add("HTML im Text entfernt");
                    break;
                case ContainerInline inner:
                    foreach (var e in Inlines(inner, format))
                    {
                        yield return e;
                    }

                    break;
            }
        }
    }

    // ----- Links (195) -----

    [GeneratedRegex(@"\[\[(dokument|eintrag|kapitel|marke):([^\]|]+)(?:\|([^\]]+))?\]\]")]
    private static partial Regex WikiLink();

    /// <summary>
    /// Wandelt <c>[[art:ziel|Text]]</c> vor dem Parsen in normale Links mit eigenem Schema, damit Markdig sie nicht in
    /// Klammern und Literale zerlegt.
    /// </summary>
    public static string PrepareLinks(string markdown) =>
        WikiLink().Replace(markdown, m => $"[{(m.Groups[3].Success ? m.Groups[3].Value : "⁣")}](mydocs-{m.Groups[1].Value}:{m.Groups[2].Value.Trim()})");

    private IEnumerable<OpenXmlElement> Link(LinkInline link, Format format)
    {
        var url = link.Url ?? string.Empty;
        var text = string.Concat(link.Descendants<LiteralInline>().Select(l => l.Content.ToString())).Replace("⁣", string.Empty);
        if (url.StartsWith("mydocs-kapitel:", StringComparison.Ordinal) || url.StartsWith("mydocs-marke:", StringComparison.Ordinal))
        {
            var target = url[(url.IndexOf(':') + 1)..];
            var label = text.Length > 0 ? text : chapterTitle(target) ?? target;
            yield return new Hyperlink(TextRun(label, format.Properties(styles.Hyperlink))) { Anchor = Bookmark(target) };
        }
        else if (url.StartsWith("mydocs-dokument:", StringComparison.Ordinal))
        {
            var id = url["mydocs-dokument:".Length..];
            var doc = lookupDocument(id) ?? new RelatedDocument(id, text.Length > 0 ? text : id, null);
            if (Related.All(r => r.Id != id))
            {
                Related.Add(doc);
            }

            yield return TextRun(text.Length > 0 ? text : doc.Title, format.Properties());
        }
        else if (url.StartsWith("mydocs-eintrag:", StringComparison.Ordinal))
        {
            yield return TextRun(text, format.Properties());
        }
        else
        {
            var runs = Inlines(link, format).Select(e =>
            {
                if (e is Run r)
                {
                    r.RunProperties ??= new RunProperties();
                    r.RunProperties.PrependChild(new RunStyle { Val = styles.Hyperlink });
                }

                return e;
            }).ToList();
            yield return ExternalLink(url, runs);
        }
    }

    private Hyperlink ExternalLink(string url, IEnumerable<OpenXmlElement> runs)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            Warnings.Add("Ungültige Adresse: " + url);
            uri = new Uri("about:blank");
        }

        var rel = main.AddHyperlinkRelationship(uri, true);
        var h = new Hyperlink { Id = rel.Id, History = true };
        foreach (var r in runs)
        {
            h.Append(r);
        }

        return h;
    }

    public static string Bookmark(string target) => "k_" + Regex.Replace(target, "[^A-Za-z0-9_]", "_");

    // ----- Listen -----

    private IEnumerable<OpenXmlElement> List(ListBlock list, int level)
    {
        var numId = list.IsOrdered ? Numbering.NewOrdered(main) : (_bulletNum < 0 ? _bulletNum = Numbering.NewBullet(main) : _bulletNum);
        foreach (var item in list.OfType<ListItemBlock>())
        {
            foreach (var child in item)
            {
                if (child is ListBlock nested)
                {
                    foreach (var e in List(nested, level + 1))
                    {
                        yield return e;
                    }
                }
                else if (child is ParagraphBlock p)
                {
                    yield return Para(styles.ListParagraph, Inlines(p.Inline), ppr =>
                        ppr.NumberingProperties = new NumberingProperties(new NumberingLevelReference { Val = level }, new NumberingId { Val = numId }));
                }
            }
        }
    }

    // ----- Tabellen -----

    private WTable Table(MdTable table)
    {
        var rows = table.OfType<MdTableRow>().ToList();
        var columns = table.ColumnDefinitions.Count > 0 ? table.ColumnDefinitions.Count : rows.Max(r => r.Count);
        columns = Math.Max(columns, rows.Max(r => r.Count));

        // Spaltenbreiten nach Inhalt wie cleverDocs (grob: längster Text, gedeckelt)
        var weights = new double[columns];
        foreach (var row in rows)
        {
            for (var c = 0; c < row.Count && c < columns; c++)
            {
                var len = string.Concat(((MdTableCell)row[c]).Descendants<LiteralInline>().Select(l => l.Content.ToString())).Length;
                weights[c] = Math.Max(weights[c], Math.Clamp(len, 4, 40));
            }
        }

        var totalTwips = (int)(textWidthEmu / 635);
        var sum = weights.Sum();
        var widths = weights.Select(w => (int)(totalTwips * w / sum)).ToArray();

        var tbl = new WTable();
        tbl.Append(new TableProperties(
            new TableStyle { Val = styles.Table },
            new TableWidth { Type = TableWidthUnitValues.Pct, Width = "5000" },
            new TableLook { Val = "04A0", FirstRow = true, LastRow = false, FirstColumn = false, LastColumn = false, NoHorizontalBand = !settings.BandedTables, NoVerticalBand = true }));
        tbl.Append(new TableGrid(widths.Select(w => new GridColumn { Width = w.ToString() })));

        for (var r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            var tr = new WTableRow();
            if (row.IsHeader)
            {
                tr.Append(new TableRowProperties(new TableHeader(), new CantSplit()));
            }
            else
            {
                tr.Append(new TableRowProperties(new CantSplit()));
            }

            var manualBand = settings.BandedTables && !styles.TableHasBanding && !row.IsHeader && r % 2 == 0;
            for (var c = 0; c < columns; c++)
            {
                var cell = c < row.Count ? (MdTableCell)row[c] : null;
                var align = c < table.ColumnDefinitions.Count ? table.ColumnDefinitions[c].Alignment : null;
                var tcpr = new TableCellProperties(new TableCellWidth { Type = TableWidthUnitValues.Dxa, Width = widths[c].ToString() });
                if (manualBand)
                {
                    tcpr.Append(new Shading { Val = ShadingPatternValues.Clear, Fill = "EEF6F5", Color = "auto" });
                }

                var content = cell is null ? [] : cell.OfType<ParagraphBlock>().SelectMany(p => Inlines(p.Inline)).ToList();
                var para = Para(styles.Normal, content, ppr =>
                {
                    ppr.SpacingBetweenLines = new SpacingBetweenLines { Before = "40", After = "40" };
                    if (align is TableColumnAlign.Center) { ppr.Justification = new Justification { Val = JustificationValues.Center }; }
                    if (align is TableColumnAlign.Right) { ppr.Justification = new Justification { Val = JustificationValues.Right }; }
                });
                tr.Append(new WTableCell(tcpr, para));
            }

            tbl.Append(tr);
        }

        return tbl;
    }

    // ----- Bilder und Abbildungen -----

    private static bool IsFigure(ParagraphBlock p, out LinkInline? image)
    {
        var items = p.Inline?.Where(i => i is not LineBreakInline && !(i is LiteralInline l && l.Content.IsEmptyOrWhitespace())).ToList();
        image = items is { Count: 1 } && items[0] is LinkInline { IsImage: true } li ? li : null;
        return image is not null;
    }

    private IEnumerable<OpenXmlElement> Figure(LinkInline image)
    {
        var url = image.Url ?? string.Empty;
        var percent = 100;
        var q = url.IndexOf('?');
        if (q >= 0)
        {
            var m = Regex.Match(url[q..], @"breite=(\d+)");
            if (m.Success) { percent = int.Parse(m.Groups[1].Value); }
            url = url[..q];
        }

        var path = Path.Combine(baseDirectory, url);
        if (!File.Exists(path))
        {
            Warnings.Add("Bild fehlt: " + url);
            yield break;
        }

        var bytes = File.ReadAllBytes(path);
        var (pw, ph) = ImageSize.Of(bytes);
        var part = main.AddImagePart(url.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? ImagePartType.Png : ImagePartType.Jpeg);
        using (var s = new MemoryStream(bytes))
        {
            part.FeedData(s);
        }

        var cx = textWidthEmu * percent / 100;
        var cy = cx * ph / pw;
        var id = _drawingId++;
        var drawing = new Drawing(new DW.Inline(
            new DW.Extent { Cx = cx, Cy = cy },
            new DW.EffectExtent { LeftEdge = 0, TopEdge = 0, RightEdge = 0, BottomEdge = 0 },
            new DW.DocProperties { Id = id, Name = "Abbildung " + id },
            new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks { NoChangeAspect = true }),
            new A.Graphic(new A.GraphicData(
                new PIC.Picture(
                    new PIC.NonVisualPictureProperties(new PIC.NonVisualDrawingProperties { Id = id, Name = Path.GetFileName(url) }, new PIC.NonVisualPictureDrawingProperties()),
                    new PIC.BlipFill(new A.Blip { Embed = main.GetIdOfPart(part) }, new A.Stretch(new A.FillRectangle())),
                    new PIC.ShapeProperties(new A.Transform2D(new A.Offset { X = 0, Y = 0 }, new A.Extents { Cx = cx, Cy = cy }),
                        new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle })))
            { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" }))
        { DistanceFromTop = 0, DistanceFromBottom = 0, DistanceFromLeft = 0, DistanceFromRight = 0 });

        yield return Para(styles.Normal, [new Run(drawing)], ppr =>
        {
            ppr.KeepNext = new KeepNext();
            ppr.Justification = new Justification { Val = JustificationValues.Center };
        });

        var caption = string.Concat(image.Descendants<LiteralInline>().Select(l => l.Content.ToString()));
        _figure++;
        yield return Para(styles.Caption, [TextRun($"Abbildung {_figure}: {caption}")], ppr => ppr.Justification = new Justification { Val = JustificationValues.Center });
    }

    // ----- Fußnoten -----

    private Run FootnoteReference(Markdig.Extensions.Footnotes.Footnote footnote)
    {
        var part = main.FootnotesPart ?? CreateFootnotesPart();
        var id = part.Footnotes!.Elements<DocumentFormat.OpenXml.Wordprocessing.Footnote>().Select(f => (int)(f.Id?.Value ?? 0)).DefaultIfEmpty(0).Max() + 1;
        var note = new DocumentFormat.OpenXml.Wordprocessing.Footnote { Id = id };
        var first = true;
        foreach (var p in footnote.OfType<ParagraphBlock>())
        {
            var para = Para(styles.FootnoteText, []);
            if (first)
            {
                para.Append(new Run(new RunProperties(new RunStyle { Val = styles.FootnoteReference }), new FootnoteReferenceMark()));
                para.Append(TextRun(" "));
                first = false;
            }

            foreach (var e in Inlines(p.Inline))
            {
                para.Append(e);
            }

            note.Append(para);
        }

        part.Footnotes.Append(note);
        return new Run(new RunProperties(new RunStyle { Val = styles.FootnoteReference }), new FootnoteReference { Id = id });
    }

    private FootnotesPart CreateFootnotesPart()
    {
        var part = main.AddNewPart<FootnotesPart>();
        part.Footnotes = new Footnotes(
            new DocumentFormat.OpenXml.Wordprocessing.Footnote(new Paragraph(new Run(new SeparatorMark()))) { Type = FootnoteEndnoteValues.Separator, Id = -1 },
            new DocumentFormat.OpenXml.Wordprocessing.Footnote(new Paragraph(new Run(new ContinuationSeparatorMark()))) { Type = FootnoteEndnoteValues.ContinuationSeparator, Id = 0 });
        return part;
    }
}

/// <summary>Listen: eigene Definitionen hinter denen der Vorlage (abstractNum vor num, wie das Schema verlangt).</summary>
public static class Numbering
{
    public static int NewBullet(MainDocumentPart main) => Add(main, ordered: false);

    public static int NewOrdered(MainDocumentPart main) => Add(main, ordered: true);

    private static int Add(MainDocumentPart main, bool ordered)
    {
        var part = main.NumberingDefinitionsPart ?? main.AddNewPart<NumberingDefinitionsPart>();
        part.Numbering ??= new DocumentFormat.OpenXml.Wordprocessing.Numbering();
        var numbering = part.Numbering;
        var abstractId = numbering.Elements<AbstractNum>().Select(a => (int)(a.AbstractNumberId?.Value ?? 0)).DefaultIfEmpty(0).Max() + 1;
        var numId = numbering.Elements<NumberingInstance>().Select(n => (int)(n.NumberID?.Value ?? 0)).DefaultIfEmpty(0).Max() + 1;

        var abs = new AbstractNum(new MultiLevelType { Val = MultiLevelValues.HybridMultilevel }) { AbstractNumberId = abstractId };
        string[] bullets = ["•", "◦", "▪", "•"];
        for (var l = 0; l < 4; l++)
        {
            var lvl = new Level { LevelIndex = l };
            lvl.Append(new StartNumberingValue { Val = 1 });
            lvl.Append(new NumberingFormat { Val = ordered ? (l == 1 ? NumberFormatValues.LowerLetter : NumberFormatValues.Decimal) : NumberFormatValues.Bullet });
            lvl.Append(new LevelText { Val = ordered ? $"%{l + 1}." : bullets[l] });
            lvl.Append(new LevelJustification { Val = LevelJustificationValues.Left });
            lvl.Append(new PreviousParagraphProperties(new Indentation { Left = (360 * (l + 1)).ToString(), Hanging = "360" }));
            abs.Append(lvl);
        }

        var firstNum = numbering.Elements<NumberingInstance>().FirstOrDefault();
        if (firstNum is not null)
        {
            numbering.InsertBefore(abs, firstNum);
        }
        else
        {
            numbering.Append(abs);
        }

        var num = new NumberingInstance(new AbstractNumId { Val = abstractId }) { NumberID = numId };
        var cleanup = numbering.Elements<NumberingIdMacAtCleanup>().FirstOrDefault();
        if (cleanup is not null)
        {
            numbering.InsertBefore(num, cleanup);
        }
        else
        {
            numbering.Append(num);
        }

        return numId;
    }
}

/// <summary>Maße von PNG und JPEG aus den Kopfdaten.</summary>
public static class ImageSize
{
    public static (long Width, long Height) Of(byte[] b)
    {
        if (b.Length > 24 && b[0] == 0x89 && b[1] == 0x50)
        {
            return (BE(b, 16), BE(b, 20));
        }

        for (var i = 2; i + 9 < b.Length;)
        {
            if (b[i] != 0xFF) { i++; continue; }
            var marker = b[i + 1];
            var len = (b[i + 2] << 8) | b[i + 3];
            if (marker is >= 0xC0 and <= 0xC3)
            {
                return ((b[i + 7] << 8) | b[i + 8], (b[i + 5] << 8) | b[i + 6]);
            }

            i += 2 + len;
        }

        return (800, 600);
    }

    private static long BE(byte[] b, int o) => (b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3];
}
