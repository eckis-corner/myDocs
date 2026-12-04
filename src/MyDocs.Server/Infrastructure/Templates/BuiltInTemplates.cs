using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using S = DocumentFormat.OpenXml.Spreadsheet;
using W = DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Files;
using MyDocs.Shared.Templates;

namespace MyDocs.Server.Infrastructure.Templates;

/// <summary>Eine mitgelieferte Vorlage (190). Steigt <see cref="Revision"/>, bekommt die Vorlage beim Start eine neue Version.</summary>
public sealed record BuiltInTemplate(string Key, string Kind, string Format, string FileName, int Revision, Func<byte[]> Content)
{
    public string? DocumentKind { get; init; }

    /// <summary>Kapitelvorlagen: Schlüssel der mitgelieferten Layoutvorlage.</summary>
    public string? LayoutKey { get; init; }
}

/// <summary>
/// Mitgelieferte Vorlagen (190): eine leere Datei je Format (Apple-Formate nur, wenn jemand eine hochlädt). docx und
/// xlsx entstehen im Code; pptx und die LibreOffice-Formate sind einmal mit LibreOffice erzeugt und eingebettet.
/// </summary>
public static class BuiltInTemplates
{
    private static readonly List<BuiltInTemplate> Registered =
    [
        new("blank-docx", TemplateKinds.File, "docx", "Leer.docx", 1, BlankDocx),
        new("blank-xlsx", TemplateKinds.File, "xlsx", "Leer.xlsx", 1, BlankXlsx),
        new("blank-pptx", TemplateKinds.File, "pptx", "Leer.pptx", 1, () => Embedded("blank.pptx")),
        new("blank-odt", TemplateKinds.File, "odt", "Leer.odt", 1, () => Embedded("blank.odt")),
        new("blank-ods", TemplateKinds.File, "ods", "Leer.ods", 1, () => Embedded("blank.ods")),
        new("blank-odp", TemplateKinds.File, "odp", "Leer.odp", 1, () => Embedded("blank.odp")),
        new("blank-md", TemplateKinds.Chapter, "md", "Leer.md", 2, () => Encoding.UTF8.GetBytes(MyDocs.Shared.Markdown.ChapterMarkdown.Write("Leer",
            new MyDocs.Shared.Documents.ChapterFrontDto(), [new MyDocs.Shared.Documents.ChapterDto("einleitung", "Einleitung", 1, string.Empty)]))),
        new("blank-txt", TemplateKinds.File, "txt", "Leer.txt", 1, () => []),
        // Layoutvorlagen zuerst: Kapitelvorlagen verweisen darauf (190).
        new(Pdf.RenditionService.StandardLayoutKey, TemplateKinds.Layout, "docx", "myDocs Standard.dotx", 2, Pdf.BuiltInLayouts.Standard),
        new(Pdf.RenditionService.LetterLayoutKey, TemplateKinds.Layout, "docx", "Brief DIN 5008.dotx", 1, Pdf.BuiltInLayouts.Letter),
    ];

    public static IReadOnlyList<BuiltInTemplate> All => [.. Registered, .. BuiltInChapters.All.Where(c => Registered.All(r => r.Key != c.Key))];

    /// <summary>Weitere mitgelieferte Vorlagen (Layouts, Kapitelvorlagen) melden sich hier an.</summary>
    public static void Register(BuiltInTemplate template)
    {
        if (Registered.All(t => t.Key != template.Key))
        {
            Registered.Add(template);
        }
    }

    public static BuiltInTemplate? Find(string? key) => All.FirstOrDefault(t => t.Key == key);

    internal static byte[] Embedded(string name)
    {
        using var stream = typeof(BuiltInTemplates).Assembly.GetManifestResourceStream($"MyDocs.Server.Templates.{name}")
            ?? throw new InvalidOperationException($"Eingebettete Vorlage fehlt: {name}");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    /// <summary>Leeres Word-Dokument mit Calibri 11 und den üblichen Formatvorlagen.</summary>
    public static byte[] BlankDocx()
    {
        using var stream = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var main = doc.AddMainDocumentPart();
            main.Document = new W.Document(new W.Body(new W.Paragraph(),
                new W.SectionProperties(new W.PageSize { Width = 11906, Height = 16838 },
                    new W.PageMargin { Top = 1418, Right = 1418, Bottom = 1134, Left = 1418, Header = 709, Footer = 709, Gutter = 0 })));
            var styles = main.AddNewPart<StyleDefinitionsPart>();
            styles.Styles = new W.Styles("""
                <w:styles xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
                  <w:docDefaults><w:rPrDefault><w:rPr><w:rFonts w:ascii="Calibri" w:hAnsi="Calibri" w:eastAsia="Calibri" w:cs="Calibri"/><w:sz w:val="22"/><w:szCs w:val="22"/><w:lang w:val="de-DE"/></w:rPr></w:rPrDefault>
                    <w:pPrDefault><w:pPr><w:spacing w:after="160" w:line="259" w:lineRule="auto"/></w:pPr></w:pPrDefault></w:docDefaults>
                  <w:style w:type="paragraph" w:default="1" w:styleId="Normal"><w:name w:val="Normal"/><w:qFormat/></w:style>
                  <w:style w:type="paragraph" w:styleId="Heading1"><w:name w:val="heading 1"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:qFormat/><w:pPr><w:keepNext/><w:spacing w:before="240" w:after="120"/><w:outlineLvl w:val="0"/></w:pPr><w:rPr><w:b/><w:sz w:val="32"/></w:rPr></w:style>
                  <w:style w:type="paragraph" w:styleId="Heading2"><w:name w:val="heading 2"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:qFormat/><w:pPr><w:keepNext/><w:spacing w:before="200" w:after="80"/><w:outlineLvl w:val="1"/></w:pPr><w:rPr><w:b/><w:sz w:val="26"/></w:rPr></w:style>
                  <w:style w:type="paragraph" w:styleId="Heading3"><w:name w:val="heading 3"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:qFormat/><w:pPr><w:keepNext/><w:spacing w:before="160" w:after="60"/><w:outlineLvl w:val="2"/></w:pPr><w:rPr><w:b/><w:sz w:val="24"/></w:rPr></w:style>
                  <w:style w:type="paragraph" w:styleId="Title"><w:name w:val="Title"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:qFormat/><w:rPr><w:sz w:val="52"/></w:rPr></w:style>
                  <w:style w:type="character" w:default="1" w:styleId="DefaultParagraphFont"><w:name w:val="Default Paragraph Font"/><w:uiPriority w:val="1"/><w:semiHidden/></w:style>
                  <w:style w:type="table" w:default="1" w:styleId="TableNormal"><w:name w:val="Normal Table"/><w:uiPriority w:val="99"/><w:semiHidden/><w:tblPr><w:tblInd w:w="0" w:type="dxa"/><w:tblCellMar><w:top w:w="0" w:type="dxa"/><w:left w:w="108" w:type="dxa"/><w:bottom w:w="0" w:type="dxa"/><w:right w:w="108" w:type="dxa"/></w:tblCellMar></w:tblPr></w:style>
                </w:styles>
                """);
            var settings = main.AddNewPart<DocumentSettingsPart>();
            settings.Settings = new W.Settings("""
                <w:settings xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:defaultTabStop w:val="709"/><w:characterSpacingControl w:val="doNotCompress"/>
                  <w:compat><w:compatSetting w:name="compatibilityMode" w:uri="http://schemas.microsoft.com/office/word" w:val="15"/></w:compat></w:settings>
                """);
        }

        return stream.ToArray();
    }

    /// <summary>Leere Arbeitsmappe mit einem Blatt.</summary>
    public static byte[] BlankXlsx()
    {
        using var stream = new MemoryStream();
        using (var doc = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook))
        {
            var workbook = doc.AddWorkbookPart();
            workbook.Workbook = new S.Workbook();
            var sheet = workbook.AddNewPart<WorksheetPart>();
            sheet.Worksheet = new S.Worksheet(new S.SheetData());
            var styles = workbook.AddNewPart<WorkbookStylesPart>();
            styles.Stylesheet = new S.Stylesheet(
                new S.Fonts(new S.Font(new S.FontSize { Val = 11 }, new S.FontName { Val = "Calibri" })) { Count = 1 },
                new S.Fills(new S.Fill(new S.PatternFill { PatternType = S.PatternValues.None }), new S.Fill(new S.PatternFill { PatternType = S.PatternValues.Gray125 })) { Count = 2 },
                new S.Borders(new S.Border(new S.LeftBorder(), new S.RightBorder(), new S.TopBorder(), new S.BottomBorder(), new S.DiagonalBorder())) { Count = 1 },
                new S.CellStyleFormats(new S.CellFormat { NumberFormatId = 0, FontId = 0, FillId = 0, BorderId = 0 }) { Count = 1 },
                new S.CellFormats(new S.CellFormat { NumberFormatId = 0, FontId = 0, FillId = 0, BorderId = 0, FormatId = 0 }) { Count = 1 });
            workbook.Workbook.AppendChild(new S.Sheets(new S.Sheet { Id = workbook.GetIdOfPart(sheet), SheetId = 1, Name = "Tabelle1" }));
        }

        return stream.ToArray();
    }
}

/// <summary>Legt die mitgelieferten Vorlagen beim Start an bzw. ergänzt eine Version, wenn der Code eine neuere Revision hat.</summary>
public static partial class TemplateSeeder
{
    public static async Task EnsureAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyDocsDbContext>();
        var blobs = scope.ServiceProvider.GetRequiredService<BlobStore>();
        var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();
        var existing = await db.Templates.Where(t => t.BuiltInKey != null).ToDictionaryAsync(t => t.BuiltInKey!, ct);
        foreach (var definition in BuiltInTemplates.All)
        {
            if (existing.TryGetValue(definition.Key, out var template) && template.BuiltInRevision >= definition.Revision)
            {
                continue;
            }

            // Eigener Inhalt bleibt (264); die Seite bietet den neuen Stand zum Zurücksetzen an.
            if (template is not null && await db.TemplateVersions.Where(v => v.TemplateId == template.Id).OrderByDescending(v => v.Number)
                    .Select(v => v.CreatedBy).FirstOrDefaultAsync(ct) != Guid.Empty)
            {
                continue;
            }

            var content = definition.Content();
            var (hash, size) = await blobs.StoreAsync(new MemoryStream(content), long.MaxValue, ct);
            if (template is null)
            {
                template = new DocTemplate
                {
                    Id = Guid.CreateVersion7(),
                    Kind = definition.Kind,
                    Name = Path.GetFileNameWithoutExtension(definition.FileName),
                    Format = definition.Format,
                    DocumentKind = definition.DocumentKind,
                    BuiltInKey = definition.Key,
                    CreatedAt = now,
                    UpdatedAt = now,
                };
                db.Templates.Add(template);
            }

            template.BuiltInRevision = definition.Revision;
            template.UpdatedAt = now;
            if (definition.LayoutKey is { } layoutKey && !template.Customized)
            {
                template.LayoutTemplateId = existing.GetValueOrDefault(layoutKey)?.Id
                    ?? db.Templates.Local.FirstOrDefault(t => t.BuiltInKey == layoutKey)?.Id;
            }

            var number = await db.TemplateVersions.Where(v => v.TemplateId == template.Id).Select(v => (int?)v.Number).MaxAsync(ct) ?? 0;
            db.TemplateVersions.Add(new DocTemplateVersion
            {
                Id = Guid.CreateVersion7(),
                TemplateId = template.Id,
                Number = number + 1,
                BlobHash = hash,
                FileName = definition.FileName,
                Size = size,
                Placeholders = [.. OfficeFiles.FindPlaceholders(content, definition.Format)],
                CreatedAt = now,
            });
            await db.SaveChangesAsync(ct);
            existing[definition.Key] = template;
        }
    }
}
