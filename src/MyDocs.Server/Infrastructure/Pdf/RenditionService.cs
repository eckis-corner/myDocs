using System.Text.Json;
using System.Xml.Linq;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Files;
using MyDocs.Server.Infrastructure.Processing;
using MyDocs.Server.Infrastructure.Templates;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Markdown;
using MyDocs.Shared.Templates;

namespace MyDocs.Server.Infrastructure.Pdf;

/// <summary>Angaben zur Fassung, die in Deckblatt und Platzhalter gehen.</summary>
public sealed record VersionInfo(int Number, DateOnly Date, string Author);

/// <summary>
/// PDF einer Fassung (197–200): Layoutvorlage in der gemerkten Version (189), Einstellungen global → Layout → Dokument
/// (199), Platzhalter aus Brief und Eintrag (201, 202), Bilder aus den Anlagen (194). Das DOCX entsteht hier, das PDF im
/// Worker (219).
/// </summary>
public sealed class RenditionService(MyDocsDbContext db, BlobStore blobs, IDocumentWorker worker)
{
    internal const string DefaultsKey = "documents:pdf";
    public const string StandardLayoutKey = "layout-standard";
    public const string LetterLayoutKey = "layout-letter";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<PdfDefaultsDto> DefaultsAsync(CancellationToken ct) =>
        await DocumentSettingsStore.ReadAsync<PdfDefaultsDto>(db, DefaultsKey, ct) ?? new PdfDefaultsDto();

    /// <summary>Layoutvorlage und Version: die gewählte bzw. Standardvorlage, in der gemerkten Version oder der neuesten.</summary>
    public async Task<(DocTemplate Template, DocTemplateVersion Version)> LayoutAsync(Guid? id, int? version, CancellationToken ct)
    {
        var template = id is { } wanted ? await db.Templates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == wanted && t.Kind == TemplateKinds.Layout, ct) : null;
        if (template is null && (await DefaultsAsync(ct)).DefaultLayoutId is { } defaultId)
        {
            template = await db.Templates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == defaultId && t.Kind == TemplateKinds.Layout && !t.IsDeleted, ct);
        }

        template ??= await db.Templates.AsNoTracking().FirstAsync(t => t.BuiltInKey == StandardLayoutKey, ct);
        var versions = db.TemplateVersions.AsNoTracking().Where(v => v.TemplateId == template.Id);
        var chosen = (version is { } number ? await versions.FirstOrDefaultAsync(v => v.Number == number, ct) : null)
            ?? await versions.OrderByDescending(v => v.Number).FirstAsync(ct);
        return (template, chosen);
    }

    public static PdfSettingsDto Effective(PdfDefaultsDto defaults, DocTemplate layout, PdfSettingsDto? document)
    {
        ArgumentNullException.ThrowIfNull(defaults);
        ArgumentNullException.ThrowIfNull(layout);
        var fromLayout = layout.PdfSettings is { } json ? JsonSerializer.Deserialize<PdfSettingsDto>(json, Json) : null;
        return PdfSettingsDto.Defaults.With(defaults.Settings).With(fromLayout).With(document);
    }

    /// <summary>DOCX einer Fassung oder des Arbeitsstands.</summary>
    public async Task<RenditionResult> BuildAsync(Guid documentId, ChapterFile file, VersionInfo version, bool watermark, bool currentLayout, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(version);
        var (layout, layoutVersion) = await LayoutAsync(file.Front.LayoutTemplateId, currentLayout ? null : file.Front.LayoutVersion, ct);
        var settings = Effective(await DefaultsAsync(ct), layout, file.Front.Settings);
        var values = await ValuesAsync(documentId, file, version, ct);
        var images = await ImagesAsync(documentId, ct);
        var input = new RenditionInput(file.Title, file.Front, file.Chapters, settings, values.Resolve, id => images.GetValueOrDefault(id))
        {
            Watermark = watermark && settings.DraftWatermark == true,
        };
        return DocxBuilder.Build(await ReadAsync(layoutVersion.BlobHash, ct), input);
    }

    /// <summary>PDF aus dem DOCX im Worker (219).</summary>
    public Task<T> PdfAsync<T>(byte[] docx, Func<Stream, Task<T>> consume, CancellationToken ct) =>
        worker.DocxToPdfAsync(new WorkerInput((stream, token) => stream.WriteAsync(docx, token).AsTask(), docx.Length), consume, ct);

    /// <summary>Dokument und Version zu einem Inhalt (für die Verarbeitung je Inhalt, 137).</summary>
    public async Task<(Document Document, DocumentVersion Version)?> ForBlobAsync(string hash, CancellationToken ct)
    {
        var version = await db.DocumentVersions.AsNoTracking().Where(v => v.BlobHash == hash).OrderByDescending(v => v.CreatedAt).FirstOrDefaultAsync(ct);
        if (version is null || await db.Documents.FirstOrDefaultAsync(d => d.Id == version.DocumentId, ct) is not { } document)
        {
            return null;
        }

        return (document, version);
    }

    public async Task<VersionInfo> VersionInfoAsync(DocumentVersion version, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(version);
        var author = await db.Users.Where(u => u.Id == version.CreatedBy).Select(u => u.DisplayName).FirstOrDefaultAsync(ct) ?? string.Empty;
        return new VersionInfo(version.Number, DateOnly.FromDateTime(version.CreatedAt.UtcDateTime), author);
    }

    private async Task<PlaceholderValues> ValuesAsync(Guid documentId, ChapterFile file, VersionInfo version, CancellationToken ct)
    {
        var values = new PlaceholderValues
        {
            ["Titel"] = file.Title,
            ["Untertitel"] = file.Front.Subtitle,
            ["Datum"] = PlaceholderValues.FormatDate(version.Date),
            ["Autor"] = version.Author,
            ["Fassung"] = version.Number.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["Dokumentnummer"] = await db.Documents.Where(d => d.Id == documentId).Select(d => (long?)d.Number).FirstOrDefaultAsync(ct) is { } number
                ? MyDocs.Shared.Documents.DocumentNumbers.Format(number) : null,
        };
        if (file.Front.Letter is { } letter)
        {
            values.SetSender(letter.SenderName, letter.SenderAddress);
            values.SetRecipient(letter.RecipientName, letter.RecipientAddress);
        }

        var objectId = await db.DocumentObjects.Where(l => l.DocumentId == documentId).Select(l => (Guid?)l.ObjectId).FirstOrDefaultAsync(ct);
        if (objectId is { } id && await db.Objects.AsNoTracking().FirstOrDefaultAsync(o => o.Id == id, ct) is { } item)
        {
            await values.SetEntryAsync(db, item, ct);
        }

        values["Betreff"] = OfficeFiles.ReplaceInText(file.Front.Letter?.Subject ?? file.Title, values.Resolve);
        return values;
    }

    private async Task<Dictionary<Guid, ImageData>> ImagesAsync(Guid documentId, CancellationToken ct)
    {
        var result = new Dictionary<Guid, ImageData>();
        foreach (var attachment in await db.DocumentAttachments.AsNoTracking().Where(a => a.DocumentId == documentId).ToListAsync(ct))
        {
            result[attachment.Id] = new ImageData(await ReadAsync(attachment.BlobHash, ct), attachment.ContentType == "image/png", attachment.Width, attachment.Height);
        }

        return result;
    }

    public async Task<byte[]> ReadAsync(string hash, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await blobs.CopyToAsync(hash, buffer, ct);
        return buffer.ToArray();
    }
}

/// <summary>
/// Prüfung einer Layoutvorlage beim Hochladen (203, 223): Probe-PDF im Worker, Schriften im PDF gegen die der Vorlage,
/// fehlende Formatvorlagen, fehlendes <c>{{Inhalt}}</c> und Rahmen am Ende einer Kopfzeile.
/// </summary>
public static class LayoutCheck
{
    /// <summary>Maßgleiche Ersatzschriften im Worker; die zählen nicht als fehlend.</summary>
    private static readonly Dictionary<string, string> Substitutes = new(StringComparer.Ordinal)
    {
        ["calibri"] = "carlito", ["cambria"] = "caladea", ["arial"] = "liberationsans", ["helvetica"] = "liberationsans",
        ["timesnewroman"] = "liberationserif", ["couriernew"] = "liberationmono", ["liberationsans"] = "liberationsans",
    };

    private static readonly HashSet<string> Ignored = new(StringComparer.Ordinal) { "symbol", "wingdings", "webdings", "opensymbol" };

    private static readonly string[] ThemeFonts = ["majorFont", "minorFont"];

    private static readonly JsonSerializerOptions CheckJson = new(JsonSerializerDefaults.Web);

    public static async Task<TemplateCheckDto> RunAsync(byte[] layout, IDocumentWorker worker, BlobStore blobs, DateTimeOffset now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(worker);
        ArgumentNullException.ThrowIfNull(blobs);
        var warnings = new List<string>();
        var sample = Sample();
        RenditionResult result;
        try
        {
            result = DocxBuilder.Build(layout, sample);
        }
        catch (Exception exception) when (exception is OpenXmlPackageException or InvalidDataException or System.Xml.XmlException)
        {
            return new TemplateCheckDto { Warnings = ["invalid-file"], CheckedAt = now };
        }

        warnings.AddRange(result.AddedStyles.Select(s => "missing-style:" + s));
        if (!result.HasContentAnchor)
        {
            warnings.Add("no-content-anchor");
        }

        if (HeaderEndsWithFrame(layout))
        {
            warnings.Add("header-frame-last");
        }

        string? probe = null;
        if (worker.IsConfigured)
        {
            try
            {
                var stored = await worker.DocxToPdfAsync(new WorkerInput((s, t) => s.WriteAsync(result.Docx, t).AsTask(), result.Docx.Length),
                    stream => blobs.StoreAsync(stream, long.MaxValue, ct), ct);
                probe = stored.Hash;
                var fonts = await worker.FontsAsync(new WorkerInput((s, t) => blobs.CopyToAsync(stored.Hash, s, t), stored.Size), ct);
                var used = fonts.Select(Normalize).ToList();
                foreach (var font in FontsOf(layout))
                {
                    var name = Normalize(font);
                    var wanted = Substitutes.GetValueOrDefault(name, name);
                    if (!Ignored.Contains(name) && !used.Any(u => u.StartsWith(wanted, StringComparison.Ordinal) || u.StartsWith(name, StringComparison.Ordinal)))
                    {
                        warnings.Add("font-substituted:" + font);
                    }
                }
            }
            catch (Exception exception) when (exception is WorkerUnavailableException or WorkerRejectedException)
            {
                warnings.Add("worker-unavailable");
            }
        }
        else
        {
            warnings.Add("worker-unavailable");
        }

        return new TemplateCheckDto { Warnings = warnings, ProbeHash = probe, CheckedAt = now };
    }

    private static string Normalize(string font) =>
        new string([.. font.ToLowerInvariant().Split('-')[0].Where(char.IsLetterOrDigit)]);

    /// <summary>Probetext: Überschriften auf allen Ebenen, Tabelle, Liste, Fußnote.</summary>
    private static RenditionInput Sample()
    {
        ChapterDto[] chapters =
        [
            new("einleitung", "Einleitung", 1, "Probetext mit **fett**, *kursiv* und einer Fußnote[^1].\n\n- Punkt eins\n- Punkt zwei\n\n[^1]: Eine Fußnote."),
            new("abschnitt", "Abschnitt", 2, "| Spalte | Wert |\n|---|---:|\n| A | 1 |\n| B | 2 |"),
            new("unterabschnitt", "Unterabschnitt", 3, "Text."),
            new("detail", "Detail", 4, "Text."),
            new("zweites", "Zweites Kapitel", 1, "Ende."),
        ];
        var values = new PlaceholderValues { ["Titel"] = "Probe", ["Datum"] = "01.01.2026", ["Autor"] = "myDocs", ["Fassung"] = "1", ["Dokumentnummer"] = "D-000001" };
        values.SetSender("Absender", "Straße 1\n12345 Ort");
        values.SetRecipient("Empfänger", "Weg 2\n54321 Stadt");
        return new RenditionInput("Probe", new ChapterFrontDto { Subtitle = "Prüfung der Layoutvorlage" }, chapters, PdfSettingsDto.Defaults, values.Resolve, _ => null);
    }

    /// <summary>Schriften, die der Text nutzt: Grundeinstellung, Normal, Überschriften, Titel und das Design der Vorlage.</summary>
    internal static IReadOnlyList<string> FontsOf(byte[] layout)
    {
        var names = new List<string>();
        try
        {
            using var doc = WordprocessingDocument.Open(new MemoryStream(layout, false), false);
            var main = doc.MainDocumentPart!;
            XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
            XNamespace a = "http://schemas.openxmlformats.org/drawingml/2006/main";
            if (main.StyleDefinitionsPart is { } stylesPart)
            {
                using var stream = stylesPart.GetStream();
                var styles = XDocument.Load(stream);
                var relevant = styles.Descendants(w + "docDefaults").Concat(styles.Descendants(w + "style").Where(s =>
                    (string?)s.Element(w + "name")?.Attribute(w + "val") is { } n && (n is "Normal" or "Title" || n.StartsWith("heading ", StringComparison.Ordinal))));
                names.AddRange(relevant.Descendants(w + "rFonts").Select(f => (string?)f.Attribute(w + "ascii")).OfType<string>());
            }

            if (main.ThemePart is { } themePart)
            {
                using var stream = themePart.GetStream();
                var theme = XDocument.Load(stream);
                names.AddRange(ThemeFonts.Select(k => (string?)theme.Descendants(a + k).Elements(a + "latin").FirstOrDefault()?.Attribute("typeface")).OfType<string>());
            }
        }
        catch (Exception exception) when (exception is OpenXmlPackageException or InvalidDataException or System.Xml.XmlException)
        {
        }

        return [.. names.Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>LibreOffice verankert einen Rahmen am folgenden Absatz; als letzter Absatz einer Kopfzeile fällt er in den Text (Spike M7.0).</summary>
    private static bool HeaderEndsWithFrame(byte[] layout)
    {
        try
        {
            using var doc = WordprocessingDocument.Open(new MemoryStream(layout, false), false);
            return doc.MainDocumentPart!.HeaderParts.Any(h =>
                h.Header?.Elements<DocumentFormat.OpenXml.Wordprocessing.Paragraph>().LastOrDefault()?.ParagraphProperties?.FrameProperties is not null);
        }
        catch (Exception exception) when (exception is OpenXmlPackageException or InvalidDataException or System.Xml.XmlException)
        {
            return false;
        }
    }

    public static string Serialize(TemplateCheckDto check) => JsonSerializer.Serialize(check, CheckJson);

    public static TemplateCheckDto? Deserialize(string? json) =>
        json is null ? null : JsonSerializer.Deserialize<TemplateCheckDto>(json, CheckJson);
}
