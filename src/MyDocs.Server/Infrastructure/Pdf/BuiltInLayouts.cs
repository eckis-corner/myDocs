using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace MyDocs.Server.Infrastructure.Pdf;

/// <summary>
/// Mitgelieferte Layoutvorlagen (190): „myDocs Standard“ (Farben der Oberfläche, 301; Deckblatt, Kopf- und Fußzeile, Verzeichnis) und
/// „Brief DIN 5008“ (Form B: Anschriftfeld, Informationsblock, Falz- und Lochmarken). Entstehen aus XML wie im Spike
/// M7.0 geprüft; als Muster herunterladbar, damit man eigene in Word daraus baut.
/// </summary>
public static class BuiltInLayouts
{
    private const string W = "xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"";

    // Farben des hellen Modus aus EckisTheme (301), ohne # wie in WordprocessingML.

    /// <summary>Hintergrund des Menüs: Überschriften und die Linie der Kopfzeile.</summary>
    internal const string Menu = "2A4256";

    /// <summary>Titelzeile von Tabellen: Fläche und Schrift.</summary>
    internal const string TableHead = "EAF0F5";
    internal const string TableHeadText = "53687A";

    /// <summary>Jede zweite Tabellenzeile, beginnend mit der ersten.</summary>
    internal const string TableBand = "F7FAFC";

    internal const string TableLine = "D5DFE7";

    /// <summary>Akzent wie die Oberfläche (riXio-Orange, 233) für den Strich neben Zitaten.</summary>
    private const string Accent = "FAA500";

    /// <summary>Dunkleres Orange für Links (6,0:1 auf Weiß), wie im hellen Modus der Oberfläche.</summary>
    private const string AccentText = "8A5800";

    public static byte[] Standard()
    {
        using var stream = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(stream, DocumentFormat.OpenXml.WordprocessingDocumentType.Template))
        {
        var main = doc.AddMainDocumentPart();
        AddCommon(main, "Calibri", 22, "en-US", textWidth: 9070);

        var header = Header(main, $"""
            <w:p><w:pPr><w:pStyle w:val="Header"/><w:pBdr><w:bottom w:val="single" w:sz="4" w:space="4" w:color="{Menu}"/></w:pBdr><w:tabs><w:tab w:val="right" w:pos="9070"/></w:tabs></w:pPr>
              <w:r><w:t>myDocs</w:t></w:r><w:r><w:tab/><w:t>{"{{"}Ti</w:t></w:r><w:r><w:rPr><w:b/></w:rPr><w:t>tel{"}}"}</w:t></w:r></w:p>
            """);
        var headerFirst = Header(main, "<w:p/>");
        var footer = Footer(main, PageFooter("Fassung {{Fassung}} · {{Datum}}", 9070));
        var footerFirst = Footer(main, "<w:p/>");

        main.Document = new Document($"""
            <w:document {W}><w:body>
              <w:p><w:pPr><w:spacing w:before="3600"/></w:pPr></w:p>
              <w:p><w:pPr><w:pStyle w:val="Title"/></w:pPr><w:r><w:t>{"{{"}Titel{"}}"}</w:t></w:r></w:p>
              <w:p><w:pPr><w:pStyle w:val="Subtitle"/></w:pPr><w:r><w:t>{"{{"}Untertitel{"}}"}</w:t></w:r></w:p>
              <w:p><w:pPr><w:spacing w:before="480"/></w:pPr>
                <w:r><w:t xml:space="preserve">{"{{"}Autor{"}}"} · {"{{"}Datum{"}}"} · Fassung {"{{"}Fassung{"}}"}</w:t></w:r></w:p>
              <w:p><w:r><w:br w:type="page"/></w:r></w:p>
              <w:p><w:r><w:t>{"{{"}Inhalt{"}}"}</w:t></w:r></w:p>
              <w:sectPr>
                <w:headerReference w:type="default" r:id="{header}"/><w:headerReference w:type="first" r:id="{headerFirst}"/>
                <w:footerReference w:type="default" r:id="{footer}"/><w:footerReference w:type="first" r:id="{footerFirst}"/>
                <w:pgSz w:w="11906" w:h="16838"/><w:pgMar w:top="1418" w:right="1418" w:bottom="1418" w:left="1418" w:header="709" w:footer="709" w:gutter="0"/>
                <w:titlePg/>
              </w:sectPr>
            </w:body></w:document>
            """);
        AddFootnotes(main);
        }

        return stream.ToArray();
    }

    /// <summary>DIN 5008 Form B: Anschriftfeld 45 mm von oben, 20 mm von links, 85 × 45 mm; Informationsblock ab 125 mm; Falzmarken 105 und 210 mm, Lochmarke 148,5 mm.</summary>
    public static byte[] Letter()
    {
        using var stream = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(stream, DocumentFormat.OpenXml.WordprocessingDocumentType.Template))
        {
        var main = doc.AddMainDocumentPart();
        AddCommon(main, "Arial", 22, "de-DE", textWidth: 9355);

        static string Mark(int y) =>
            $"""<w:p><w:pPr><w:framePr w:w="340" w:h="40" w:hRule="exact" w:wrap="around" w:vAnchor="page" w:hAnchor="page" w:x="227" w:y="{y}"/><w:pBdr><w:top w:val="single" w:sz="4" w:space="0" w:color="808080"/></w:pBdr><w:spacing w:after="0" w:line="20" w:lineRule="exact"/></w:pPr><w:r><w:rPr><w:sz w:val="2"/></w:rPr><w:t xml:space="preserve"> </w:t></w:r></w:p>""";

        var headerFirst = Header(main, $"""
            <w:p><w:pPr><w:spacing w:after="0"/><w:jc w:val="right"/></w:pPr><w:r><w:rPr><w:b/><w:color w:val="{Menu}"/><w:sz w:val="32"/></w:rPr><w:t>{"{{"}Absender.Name{"}}"}</w:t></w:r></w:p>
            {Mark(5953)}{Mark(8419)}{Mark(11906)}
            <w:p><w:pPr><w:spacing w:after="0"/></w:pPr></w:p>
            """);
        var header = Header(main, $"""<w:p><w:pPr><w:pStyle w:val="Header"/><w:jc w:val="right"/></w:pPr><w:r><w:t>{"{{"}Absender.Name{"}}"}</w:t></w:r></w:p>""");
        var footer = Footer(main, PageFooter(string.Empty, 9355));

        const string address = """<w:framePr w:w="4819" w:h="2551" w:hRule="exact" w:wrap="around" w:vAnchor="page" w:hAnchor="page" w:x="1134" w:y="2551"/>""";
        const string info = """<w:framePr w:w="4252" w:wrap="around" w:vAnchor="page" w:hAnchor="page" w:x="7087" w:y="2835"/>""";
        main.Document = new Document($"""
            <w:document {W}><w:body>
              <w:p><w:pPr>{address}<w:spacing w:before="720" w:after="0" w:line="240" w:lineRule="auto"/></w:pPr><w:r><w:rPr><w:sz w:val="14"/><w:u w:val="single"/></w:rPr><w:t>{"{{"}Absender.Zeile{"}}"}</w:t></w:r></w:p>
              <w:p><w:pPr>{address}<w:spacing w:before="200" w:after="0" w:line="240" w:lineRule="auto"/></w:pPr><w:r><w:t>{"{{"}Empfänger.Adresse{"}}"}</w:t></w:r></w:p>
              <w:p><w:pPr>{info}<w:spacing w:after="0"/></w:pPr><w:r><w:rPr><w:sz w:val="18"/></w:rPr><w:t>{"{{"}Absender.Name{"}}"}</w:t></w:r></w:p>
              <w:p><w:pPr>{info}<w:spacing w:after="0"/></w:pPr><w:r><w:rPr><w:sz w:val="18"/></w:rPr><w:t>{"{{"}Absender.Adresse{"}}"}</w:t></w:r></w:p>
              <w:p><w:pPr>{info}<w:spacing w:before="240" w:after="0"/></w:pPr><w:r><w:rPr><w:sz w:val="18"/></w:rPr><w:t xml:space="preserve">Datum: {"{{"}Datum{"}}"}</w:t></w:r></w:p>
              <w:p><w:pPr><w:spacing w:before="4270" w:after="240"/></w:pPr><w:r><w:rPr><w:b/></w:rPr><w:t>{"{{"}Betreff{"}}"}</w:t></w:r></w:p>
              <w:p><w:r><w:t>{"{{"}Inhalt{"}}"}</w:t></w:r></w:p>
              <w:sectPr>
                <w:headerReference w:type="default" r:id="{header}"/><w:headerReference w:type="first" r:id="{headerFirst}"/>
                <w:footerReference w:type="default" r:id="{footer}"/><w:footerReference w:type="first" r:id="{footer}"/>
                <w:pgSz w:w="11906" w:h="16838"/><w:pgMar w:top="1531" w:right="1134" w:bottom="1134" w:left="1417" w:header="567" w:footer="567" w:gutter="0"/>
                <w:titlePg/>
              </w:sectPr>
            </w:body></w:document>
            """);
        }

        return stream.ToArray();
    }

    private static string PageFooter(string left, int right) => $"""
        <w:p><w:pPr><w:pStyle w:val="Footer"/><w:tabs><w:tab w:val="right" w:pos="{right}"/></w:tabs></w:pPr>
          <w:r><w:t xml:space="preserve">{left}</w:t></w:r><w:r><w:tab/><w:t xml:space="preserve">Seite </w:t></w:r>
          <w:fldSimple w:instr=" PAGE "><w:r><w:t>1</w:t></w:r></w:fldSimple><w:r><w:t xml:space="preserve"> von </w:t></w:r>
          <w:fldSimple w:instr=" NUMPAGES "><w:r><w:t>1</w:t></w:r></w:fldSimple></w:p>
        """;

    private static string Header(MainDocumentPart main, string body)
    {
        var part = main.AddNewPart<HeaderPart>();
        part.Header = new Header($"<w:hdr {W}>{body}</w:hdr>");
        return main.GetIdOfPart(part);
    }

    private static string Footer(MainDocumentPart main, string body)
    {
        var part = main.AddNewPart<FooterPart>();
        part.Footer = new Footer($"<w:ftr {W}>{body}</w:ftr>");
        return main.GetIdOfPart(part);
    }

    private static void AddFootnotes(MainDocumentPart main)
    {
        var part = main.AddNewPart<FootnotesPart>();
        part.Footnotes = new Footnotes($"""
            <w:footnotes {W}>
              <w:footnote w:type="separator" w:id="-1"><w:p><w:pPr><w:spacing w:after="0" w:line="240" w:lineRule="auto"/></w:pPr><w:r><w:separator/></w:r></w:p></w:footnote>
              <w:footnote w:type="continuationSeparator" w:id="0"><w:p><w:pPr><w:spacing w:after="0" w:line="240" w:lineRule="auto"/></w:pPr><w:r><w:continuationSeparator/></w:r></w:p></w:footnote>
            </w:footnotes>
            """);
    }

    private static void AddCommon(MainDocumentPart main, string font, int size, string lang, int textWidth)
    {
        var styles = main.AddNewPart<StyleDefinitionsPart>();
        string P(string id, string name, string ppr, string rpr, string basedOn = "Normal") =>
            $"""<w:style w:type="paragraph" w:styleId="{id}"><w:name w:val="{name}"/><w:basedOn w:val="{basedOn}"/><w:next w:val="Normal"/><w:qFormat/><w:pPr>{ppr}</w:pPr><w:rPr>{rpr}</w:rPr></w:style>""";
        var toc = $"""<w:tabs><w:tab w:val="right" w:leader="dot" w:pos="{textWidth}"/></w:tabs>""";
        styles.Styles = new Styles($"""
            <w:styles {W}>
              <w:docDefaults>
                <w:rPrDefault><w:rPr><w:rFonts w:ascii="{font}" w:hAnsi="{font}" w:eastAsia="{font}" w:cs="{font}"/><w:sz w:val="{size}"/><w:szCs w:val="{size}"/><w:lang w:val="{lang}"/></w:rPr></w:rPrDefault>
                <w:pPrDefault><w:pPr><w:spacing w:after="160" w:line="264" w:lineRule="auto"/></w:pPr></w:pPrDefault>
              </w:docDefaults>
              <w:style w:type="paragraph" w:default="1" w:styleId="Normal"><w:name w:val="Normal"/><w:qFormat/></w:style>
              {P("Heading1", "heading 1", $"""<w:keepNext/><w:keepLines/><w:spacing w:before="360" w:after="160"/><w:outlineLvl w:val="0"/>""", $"""<w:b/><w:color w:val="{Menu}"/><w:sz w:val="32"/>""")}
              {P("Heading2", "heading 2", """<w:keepNext/><w:keepLines/><w:spacing w:before="280" w:after="120"/><w:outlineLvl w:val="1"/>""", $"""<w:b/><w:color w:val="{Menu}"/><w:sz w:val="28"/>""")}
              {P("Heading3", "heading 3", """<w:keepNext/><w:keepLines/><w:spacing w:before="240" w:after="80"/><w:outlineLvl w:val="2"/>""", $"""<w:b/><w:color w:val="{Menu}"/><w:sz w:val="24"/>""")}
              {P("Heading4", "heading 4", """<w:keepNext/><w:keepLines/><w:spacing w:before="200" w:after="60"/><w:outlineLvl w:val="3"/>""", $"""<w:b/><w:i/><w:color w:val="{Menu}"/>""")}
              {P("Title", "Title", """<w:spacing w:after="240" w:line="240" w:lineRule="auto"/>""", $"""<w:color w:val="{Menu}"/><w:sz w:val="60"/>""")}
              {P("Subtitle", "Subtitle", """<w:spacing w:after="160"/>""", """<w:color w:val="595959"/><w:sz w:val="32"/>""")}
              {P("TOCHeading", "TOC Heading", """<w:outlineLvl w:val="9"/>""", string.Empty, basedOn: "Heading1")}
              {P("TOC1", "toc 1", toc + """<w:spacing w:before="120" w:after="40"/>""", "<w:b/>")}
              {P("TOC2", "toc 2", toc + """<w:spacing w:after="40"/><w:ind w:left="220"/>""", string.Empty)}
              {P("TOC3", "toc 3", toc + """<w:spacing w:after="40"/><w:ind w:left="440"/>""", string.Empty)}
              {P("Caption", "caption", """<w:spacing w:before="60" w:after="240"/>""", """<w:i/><w:color w:val="595959"/><w:sz w:val="18"/>""")}
              {P("FootnoteText", "footnote text", """<w:spacing w:after="0" w:line="240" w:lineRule="auto"/>""", """<w:sz w:val="18"/>""")}
              {P("Quote", "Quote", $"""<w:pBdr><w:left w:val="single" w:sz="18" w:space="8" w:color="{Accent}"/></w:pBdr><w:ind w:left="284"/>""", """<w:i/><w:color w:val="404040"/>""")}
              {P("ListParagraph", "List Paragraph", """<w:spacing w:after="60"/><w:ind w:left="720"/><w:contextualSpacing/>""", string.Empty)}
              {P("Header", "header", $"""<w:tabs><w:tab w:val="right" w:pos="{textWidth}"/></w:tabs><w:spacing w:after="0"/>""", """<w:color w:val="7F7F7F"/><w:sz w:val="16"/>""")}
              {P("Footer", "footer", $"""<w:tabs><w:tab w:val="right" w:pos="{textWidth}"/></w:tabs><w:spacing w:after="0"/>""", """<w:color w:val="7F7F7F"/><w:sz w:val="16"/>""")}
              <w:style w:type="character" w:default="1" w:styleId="DefaultParagraphFont"><w:name w:val="Default Paragraph Font"/><w:uiPriority w:val="1"/><w:semiHidden/></w:style>
              <w:style w:type="character" w:styleId="FootnoteReference"><w:name w:val="footnote reference"/><w:rPr><w:vertAlign w:val="superscript"/></w:rPr></w:style>
              <w:style w:type="character" w:styleId="Hyperlink"><w:name w:val="Hyperlink"/><w:rPr><w:color w:val="{AccentText}"/><w:u w:val="single"/></w:rPr></w:style>
              <w:style w:type="table" w:default="1" w:styleId="TableNormal"><w:name w:val="Normal Table"/><w:uiPriority w:val="99"/><w:semiHidden/><w:tblPr><w:tblInd w:w="0" w:type="dxa"/><w:tblCellMar><w:top w:w="0" w:type="dxa"/><w:left w:w="108" w:type="dxa"/><w:bottom w:w="0" w:type="dxa"/><w:right w:w="108" w:type="dxa"/></w:tblCellMar></w:tblPr></w:style>
              <w:style w:type="table" w:styleId="myDocsTable"><w:name w:val="myDocs Table"/><w:basedOn w:val="TableNormal"/><w:tblPr><w:tblStyleRowBandSize w:val="1"/><w:tblBorders><w:top w:val="single" w:sz="4" w:space="0" w:color="{TableLine}"/><w:bottom w:val="single" w:sz="4" w:space="0" w:color="{TableLine}"/><w:insideH w:val="single" w:sz="4" w:space="0" w:color="{TableLine}"/></w:tblBorders></w:tblPr>
                <w:tblStylePr w:type="firstRow"><w:rPr><w:b/><w:caps/><w:color w:val="{TableHeadText}"/><w:spacing w:val="18"/><w:sz w:val="17"/></w:rPr><w:tcPr><w:shd w:val="clear" w:color="auto" w:fill="{TableHead}"/></w:tcPr></w:tblStylePr>
                <w:tblStylePr w:type="band1Horz"><w:tcPr><w:shd w:val="clear" w:color="auto" w:fill="{TableBand}"/></w:tcPr></w:tblStylePr>
              </w:style>
            </w:styles>
            """);

        var settings = main.AddNewPart<DocumentSettingsPart>();
        settings.Settings = new DocumentFormat.OpenXml.Wordprocessing.Settings($"""
            <w:settings {W}><w:defaultTabStop w:val="709"/><w:characterSpacingControl w:val="doNotCompress"/>
              <w:compat><w:compatSetting w:name="compatibilityMode" w:uri="http://schemas.microsoft.com/office/word" w:val="15"/></w:compat></w:settings>
            """);
    }
}
