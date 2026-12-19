using System.Globalization;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Markdig.Extensions.Footnotes;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using MyDocs.Shared.Markdown;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using MdTable = Markdig.Extensions.Tables.Table;
using MdTableCell = Markdig.Extensions.Tables.TableCell;
using MdTableRow = Markdig.Extensions.Tables.TableRow;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;
using WTable = DocumentFormat.OpenXml.Wordprocessing.Table;
using WTableCell = DocumentFormat.OpenXml.Wordprocessing.TableCell;
using WTableRow = DocumentFormat.OpenXml.Wordprocessing.TableRow;

namespace MyDocs.Server.Infrastructure.Pdf;

/// <summary>Aufgelöste Formatvorlagen-IDs der Layoutvorlage.</summary>
public sealed record StyleIds(string Normal, string[] Headings, string Caption, string FootnoteText, string FootnoteReference,
    string Quote, string ListParagraph, string Code, string Hyperlink, string Table, bool TableHasBanding);

/// <summary>Ein Bild aus den Anlagen des Dokuments (194).</summary>
public sealed record ImageData(byte[] Bytes, bool Png, int Width, int Height);

/// <summary>
/// Schreibt den Text eines Kapitels (Markdig mit den Erweiterungen aus cleverDocs) als Word-Elemente (197). Die
/// Gestaltung kommt aus den Formatvorlagen der Layoutvorlage; hier steht nur Struktur.
/// </summary>
public sealed partial class DocxWriter(MainDocumentPart main, StyleIds styles, bool bandedTables, long textWidthEmu, VerweisKontext context,
    Func<string, string?> placeholder, Func<Guid, ImageData?> image)
{
    private int _figure;
    private uint _drawingId = 1000;
    private int _bulletNum = -1;
    private int _bookmark = 5000;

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
            case ParagraphBlock p when BildVerweis.Abbildung(p) is { } picture:
                foreach (var e in Figure(picture))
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
            case HeadingBlock h:
                // Überschriften im Text sind aus (191); aus fremden Dateien als fetter Absatz.
                yield return Para(styles.Normal, Inlines(h.Inline).Select(e => { if (e is Run r) { Bold(r); } return e; }));
                break;
            case ThematicBreakBlock or HtmlBlock or FootnoteGroup or LinkReferenceDefinitionGroup or LinkReferenceDefinition or BlankLineBlock:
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

        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (i > 0)
            {
                run.Append(new Break());
            }

            run.Append(new Text(lines[i]) { Space = SpaceProcessingModeValues.Preserve });
        }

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

            var rpr = new RunProperties();
            if (charStyle is not null) { rpr.Append(new RunStyle { Val = charStyle }); }
            if (Code || Key) { rpr.Append(new RunFonts { Ascii = "Courier New", HighAnsi = "Courier New", ComplexScript = "Courier New" }); }
            if (Bold) { rpr.Append(new Bold()); }
            if (Italic) { rpr.Append(new Italic()); }
            if (Strike) { rpr.Append(new Strike()); }
            if (Key) { rpr.Append(new Border { Val = BorderValues.Single, Size = 4, Space = 0, Color = "808080" }); }
            if (Code || Key) { rpr.Append(new FontSize { Val = "18" }); }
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
                case TastenInline keys:
                    yield return TextRun(string.Join("+", keys.Tasten), (format with { Key = true }).Properties());
                    break;
                case LineBreakInline br:
                    yield return br.IsHard ? new Run(new Break()) : TextRun(" ", format.Properties());
                    break;
                case ZellenUmbruchInline:
                    yield return new Run(new Break());
                    break;
                case FootnoteLink { IsBackLink: false } link:
                    yield return FootnoteReference(link.Footnote);
                    break;
                case VerweisInline reference:
                    yield return Reference(reference, format);
                    break;
                case FeldInline field:
                    yield return Field(field.Name, format);
                    break;
                case MarkeInline mark:
                    var id = (_bookmark++).ToString(CultureInfo.InvariantCulture);
                    yield return new BookmarkStart { Id = id, Name = Bookmark("m", mark.Name) };
                    yield return new BookmarkEnd { Id = id };
                    break;
                case LinkInline { IsImage: true }:
                    Warnings.Add("image-inline");
                    break;
                case LinkInline link:
                    yield return ExternalLink(link.Url ?? string.Empty, [.. Inlines(link, format).Select(e => Styled(e, styles.Hyperlink))]);
                    break;
                case AutolinkInline auto:
                    yield return ExternalLink(auto.Url, [TextRun(auto.Url, format.Properties(styles.Hyperlink))]);
                    break;
                case HtmlInline:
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

    private static OpenXmlElement Styled(OpenXmlElement element, string style)
    {
        if (element is Run run)
        {
            run.RunProperties ??= new RunProperties();
            run.RunProperties.RunStyle = new RunStyle { Val = style };
        }

        return element;
    }

    /// <summary>Verweis (195): Kapitel und Marken als Sprung im PDF, Dokumente und Einträge als Text.</summary>
    private OpenXmlElement Reference(VerweisInline reference, Format format)
    {
        var target = context.Aufloesen(reference);
        var text = target?.Text ?? reference.Text ?? reference.Ziel;
        return reference.Art switch
        {
            VerweisArt.Kapitel when target is not null => new Hyperlink(TextRun(text, format.Properties(styles.Hyperlink))) { Anchor = Bookmark("k", reference.Ziel) },
            VerweisArt.Marke when target is not null => new Hyperlink(TextRun(text, format.Properties(styles.Hyperlink))) { Anchor = Bookmark("m", reference.Ziel) },
            _ => TextRun(text, format.Properties()),
        };
    }

    /// <summary>Platzhalter im Text (201): der Wert; Seitenzahl und -anzahl als Feld.</summary>
    private OpenXmlElement Field(string name, Format format)
    {
        var field = Felder.Heutiger(name);
        if (field is Felder.Seitenzahl or Felder.Seitenanzahl)
        {
            return new SimpleField(new Run(new Text("1"))) { Instruction = field == Felder.Seitenzahl ? " PAGE " : " NUMPAGES " };
        }

        return TextRun(placeholder(field) ?? "{{" + field + "}}", format.Properties());
    }

    private Hyperlink ExternalLink(string url, IEnumerable<OpenXmlElement> runs)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https" or "mailto"))
        {
            var plain = new Hyperlink();
            foreach (var r in runs)
            {
                plain.Append(r);
            }

            return plain;
        }

        var rel = main.AddHyperlinkRelationship(uri, true);
        var h = new Hyperlink { Id = rel.Id, History = true };
        foreach (var r in runs)
        {
            h.Append(r);
        }

        return h;
    }

    /// <summary>Name einer Textmarke in Word: höchstens 40 Zeichen, Buchstaben, Ziffern, Unterstrich.</summary>
    public static string Bookmark(string prefix, string target)
    {
        var name = $"{prefix}_{BookmarkChars().Replace(target, "_")}";
        return name.Length > 40 ? name[..40] : name;
    }

    [GeneratedRegex("[^A-Za-z0-9_]")]
    private static partial Regex BookmarkChars();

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
                        ppr.NumberingProperties = new NumberingProperties(new NumberingLevelReference { Val = Math.Min(level, 3) }, new NumberingId { Val = numId }));
                }
            }
        }
    }

    // ----- Tabellen -----

    private WTable Table(MdTable table)
    {
        var rows = table.OfType<MdTableRow>().ToList();
        var columns = Math.Max(table.ColumnDefinitions.Count, rows.Count == 0 ? 1 : rows.Max(r => r.Count));

        // Breite nach Inhalt; das längste Wort einer Spalte soll nicht umbrechen (Spike M7.0).
        var weights = new double[columns];
        var minimum = new double[columns];
        foreach (var row in rows)
        {
            for (var c = 0; c < row.Count && c < columns; c++)
            {
                var text = string.Concat(((MdTableCell)row[c]).Descendants<LiteralInline>().Select(l => l.Content.ToString()));
                weights[c] = Math.Max(weights[c], Math.Clamp(text.Length, 4, 40));
                var longest = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w.Length).DefaultIfEmpty(0).Max();
                minimum[c] = Math.Max(minimum[c], (longest * (row.IsHeader ? 125 : 115)) + 260);
            }
        }

        var totalTwips = (int)(textWidthEmu / 635);
        var sum = Math.Max(1, weights.Sum());
        var widths = weights.Select((w, c) => Math.Max(minimum[c], totalTwips * w / sum)).ToArray();
        var scale = widths.Sum() > totalTwips ? totalTwips / widths.Sum() : 1;
        var twips = widths.Select(w => (int)(w * scale)).ToArray();

        var tbl = new WTable();
        tbl.Append(new TableProperties(
            new TableStyle { Val = styles.Table },
            new TableWidth { Type = TableWidthUnitValues.Pct, Width = "5000" },
            new TableLook { Val = "04A0", FirstRow = true, LastRow = false, FirstColumn = false, LastColumn = false, NoHorizontalBand = !bandedTables, NoVerticalBand = true }));
        tbl.Append(new TableGrid(twips.Select(w => new GridColumn { Width = w.ToString(CultureInfo.InvariantCulture) })));

        for (var r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            var tr = new WTableRow(new TableRowProperties(row.IsHeader ? [new TableHeader(), new CantSplit()] : [new CantSplit()]));
            var manualBand = bandedTables && !styles.TableHasBanding && !row.IsHeader && r % 2 == 1;
            for (var c = 0; c < columns; c++)
            {
                var cell = c < row.Count ? (MdTableCell)row[c] : null;
                var align = c < table.ColumnDefinitions.Count ? table.ColumnDefinitions[c].Alignment : null;
                var tcpr = new TableCellProperties(new TableCellWidth { Type = TableWidthUnitValues.Dxa, Width = twips[c].ToString(CultureInfo.InvariantCulture) });
                if (manualBand)
                {
                    tcpr.Append(new Shading { Val = ShadingPatternValues.Clear, Fill = BuiltInLayouts.TableBand, Color = "auto" });
                }

                var content = cell is null ? [] : cell.OfType<ParagraphBlock>().SelectMany(p => Inlines(p.Inline)).ToList();
                tr.Append(new WTableCell(tcpr, Para(styles.Normal, content, ppr =>
                {
                    ppr.SpacingBetweenLines = new SpacingBetweenLines { Before = "40", After = "40" };
                    if (align is TableColumnAlign.Center) { ppr.Justification = new Justification { Val = JustificationValues.Center }; }
                    if (align is TableColumnAlign.Right) { ppr.Justification = new Justification { Val = JustificationValues.Right }; }
                })));
            }

            tbl.Append(tr);
        }

        return tbl;
    }

    // ----- Abbildungen (194) -----

    private IEnumerable<OpenXmlElement> Figure(LinkInline picture)
    {
        ImageData? data = null;
        var width = 100;
        if (BildVerweis.TryParse(picture.Url, out var reference))
        {
            data = image(reference.FileId);
            width = reference.Breite;
        }
        else if (Embedded(picture.Url) is { } embedded)
        {
            // Eingebettetes Bild einer importierten .md (204), bevor es jemand im Editor zur Anlage macht
            data = embedded;
        }

        if (data is null)
        {
            Warnings.Add("image-missing");
            yield break;
        }

        var part = main.AddImagePart(data.Png ? ImagePartType.Png : ImagePartType.Jpeg);
        using (var s = new MemoryStream(data.Bytes))
        {
            part.FeedData(s);
        }

        var cx = textWidthEmu * width / 100;
        var cy = cx * Math.Max(1, data.Height) / Math.Max(1, data.Width);
        var id = _drawingId++;
        var drawing = new Drawing(new DW.Inline(
            new DW.Extent { Cx = cx, Cy = cy },
            new DW.EffectExtent { LeftEdge = 0, TopEdge = 0, RightEdge = 0, BottomEdge = 0 },
            new DW.DocProperties { Id = id, Name = "Abbildung " + id },
            new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks { NoChangeAspect = true }),
            new A.Graphic(new A.GraphicData(
                new PIC.Picture(
                    new PIC.NonVisualPictureProperties(new PIC.NonVisualDrawingProperties { Id = id, Name = $"bild{id}" }, new PIC.NonVisualPictureDrawingProperties()),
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

        _figure++;
        var caption = BildVerweis.Beschriftung(picture);
        yield return Para(styles.Caption, [TextRun(caption.Length > 0 ? $"Abbildung {_figure}: {caption}" : $"Abbildung {_figure}")],
            ppr => ppr.Justification = new Justification { Val = JustificationValues.Center });
    }

    private static ImageData? Embedded(string? url)
    {
        var comma = url?.IndexOf(',', StringComparison.Ordinal) ?? -1;
        if (url is null || comma < 0 || !url.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            var bytes = Convert.FromBase64String(url[(comma + 1)..]);
            return Api.ImageInfo.ContentType(bytes) is { } type && Api.ImageInfo.Size(bytes) is { } size ? new ImageData(bytes, type == "image/png", size.Width, size.Height) : null;
        }
        catch (FormatException)
        {
            return null;
        }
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
        ArgumentNullException.ThrowIfNull(main);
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
            lvl.Append(new PreviousParagraphProperties(new Indentation { Left = (360 * (l + 1)).ToString(CultureInfo.InvariantCulture), Hanging = "360" }));
            abs.Append(lvl);
        }

        if (numbering.Elements<NumberingInstance>().FirstOrDefault() is { } firstNum)
        {
            numbering.InsertBefore(abs, firstNum);
        }
        else
        {
            numbering.Append(abs);
        }

        var num = new NumberingInstance(new AbstractNumId { Val = abstractId }) { NumberID = numId };
        if (numbering.Elements<NumberingIdMacAtCleanup>().FirstOrDefault() is { } cleanup)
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
