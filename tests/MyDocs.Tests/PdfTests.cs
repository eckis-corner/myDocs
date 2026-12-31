using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.ApiClient;
using MyDocs.Server.Infrastructure.Pdf;
using MyDocs.Server.Infrastructure.Processing;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;
using MyDocs.Shared.Templates;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace MyDocs.Tests;

/// <summary>DOCX aus Fassung und Layoutvorlage (M7.3, 197–200, 219–223), ohne Server.</summary>
public sealed class DocxBuilderTests
{
    private static RenditionInput Input(PdfSettingsDto settings, ChapterFrontDto? front = null, params ChapterDto[] chapters) =>
        new("Haus-Doku", front ?? new ChapterFrontDto { Subtitle = "Technik", History = [new(1, new DateOnly(2026, 11, 29), "Anna", "Erste")] },
            chapters.Length > 0 ? chapters : [new("heizung", "Heizung", 1, "Siehe [[kapitel:wasser]] und {{Eintrag.policyNumber}}."), new("wasser", "Wasser", 1, "Text.")],
            PdfSettingsDto.Defaults.With(settings), name => name switch { "Eintrag.policyNumber" => "PHV-1", "Datum" => "29.11.2026", "Autor" => "Anna", "Fassung" => "2", "Titel" => "Haus-Doku", _ => null },
            _ => null);

    /// <summary>Farben der Oberfläche (301): Menühintergrund für Überschriften und Kopflinie, Tabellen wie die Listen.</summary>
    [Fact]
    public void LayoutsUseTheColorsOfTheApp()
    {
        var palette = MyCommon.Ui.Theme.EckisTheme.Create(MyCommon.Ui.Theme.AppAccent.MyLife).PaletteLight;
        static string Hex(MudBlazor.Utilities.MudColor color) => color.ToString(MudBlazor.Utilities.MudColorOutputFormats.Hex).TrimStart('#').ToUpperInvariant();

        Assert.Equal(BuiltInLayouts.Menu, Hex(palette.DrawerBackground));
        Assert.Equal(BuiltInLayouts.TableHead, Hex(palette.BackgroundGray));
        Assert.Equal(BuiltInLayouts.TableHeadText, Hex(palette.TextSecondary));
        Assert.Equal(BuiltInLayouts.TableBand, Hex(palette.TableStriped));
        Assert.Equal(BuiltInLayouts.TableLine, Hex(palette.TableLines));

        foreach (var layout in new[] { BuiltInLayouts.Standard(), BuiltInLayouts.Letter() })
        {
            using var doc = WordprocessingDocument.Open(new MemoryStream(layout), false);
            var styles = doc.MainDocumentPart!.StyleDefinitionsPart!.Styles!.Elements<W.Style>().ToDictionary(s => s.StyleId!.Value!);
            foreach (var id in new[] { "Heading1", "Heading2", "Heading3", "Heading4", "Title" })
            {
                Assert.Equal(BuiltInLayouts.Menu, styles[id].StyleRunProperties!.Color!.Val!.Value);
                Assert.Null(styles[id].StyleParagraphProperties!.ParagraphBorders);
            }

            var fills = styles["myDocsTable"].Elements<W.TableStyleProperties>().ToDictionary(t => t.Type!.InnerText!, t => t.Descendants<W.Shading>().Single().Fill!.Value);
            Assert.Equal(BuiltInLayouts.TableHead, fills["firstRow"]);
            Assert.Equal(BuiltInLayouts.TableBand, fills["band1Horz"]);
        }

        using var standard = WordprocessingDocument.Open(new MemoryStream(BuiltInLayouts.Standard()), false);
        Assert.Equal(BuiltInLayouts.Menu, standard.MainDocumentPart!.HeaderParts.SelectMany(h => h.Header!.Descendants<W.BottomBorder>()).Single().Color!.Value);
    }

    [Fact]
    public void StandardLayoutGetsCoverTocChangeLogAndChaptersOnNewPages()
    {
        var result = DocxBuilder.Build(BuiltInLayouts.Standard(), Input(new PdfSettingsDto()));
        var text = FakeWorker.DocxText(result.Docx);

        Assert.True(result.HasContentAnchor);
        Assert.Contains("Haus-Doku", text, StringComparison.Ordinal);
        Assert.Contains("Änderungsverzeichnis", text, StringComparison.Ordinal);
        Assert.Contains("1 Heizung", text, StringComparison.Ordinal);
        // Platzhalter im Text und Verweis mit Nummer
        Assert.Contains("Kapitel 2 „Wasser“ und PHV-1.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("{{", text, StringComparison.Ordinal);

        using var doc = WordprocessingDocument.Open(new MemoryStream(result.Docx), false);
        Assert.Equal(DocumentFormat.OpenXml.WordprocessingDocumentType.Document, doc.DocumentType);
        Assert.Contains(doc.MainDocumentPart!.Document!.Descendants<W.FieldCode>(), f => f.Text.Contains("TOC", StringComparison.Ordinal));
        var headings = doc.MainDocumentPart.Document.Descendants<W.Paragraph>().Where(p => p.ParagraphProperties?.ParagraphStyleId?.Val == "Heading1").ToList();
        Assert.All(headings, h => Assert.NotNull(h.ParagraphProperties!.PageBreakBefore));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void TheTableOfContentsHasTheChosenDepth(int depth)
    {
        var result = DocxBuilder.Build(BuiltInLayouts.Standard(), Input(new PdfSettingsDto { TocDepth = depth }));
        using var doc = WordprocessingDocument.Open(new MemoryStream(result.Docx), false);
        Assert.Contains(doc.MainDocumentPart!.Document!.Descendants<W.FieldCode>(), f => f.Text.Contains($"TOC \\o \"1-{depth}\"", StringComparison.Ordinal));
    }

    [Fact]
    public void SettingsOverruleTheTemplateExplicitly()
    {
        var result = DocxBuilder.Build(BuiltInLayouts.Standard(), Input(new PdfSettingsDto { Cover = false, TocDepth = 0, ChangeLog = false, ChapterOnNewPage = false, Numbering = false }));
        using var doc = WordprocessingDocument.Open(new MemoryStream(result.Docx), false);
        var body = doc.MainDocumentPart!.Document!.Body!;
        Assert.DoesNotContain(body.Descendants<W.FieldCode>(), f => f.Text.Contains("TOC", StringComparison.Ordinal));
        Assert.DoesNotContain("Änderungsverzeichnis", FakeWorker.DocxText(result.Docx), StringComparison.Ordinal);
        // Kapitel nicht auf neuer Seite: ausdrücklich false am Absatz (222)
        var headings = body.Descendants<W.Paragraph>().Where(p => p.ParagraphProperties?.ParagraphStyleId?.Val == "Heading1").ToList();
        Assert.Equal(2, headings.Count);
        Assert.All(headings, h => Assert.False(h.ParagraphProperties!.PageBreakBefore!.Val!.Value));
        Assert.Contains("Heizung", headings[0].InnerText, StringComparison.Ordinal);
        Assert.DoesNotContain("1 ", headings[0].InnerText, StringComparison.Ordinal);
    }

    [Fact]
    public void LetterModeFillsTheAddressFieldAndKeepsTheLetterhead()
    {
        var values = new MyDocs.Server.Infrastructure.Templates.PlaceholderValues { ["Datum"] = "29.11.2026", ["Titel"] = "Kündigung" };
        values.SetSender("Anna Muster", "Weg 1\n12345 Ort");
        values.SetRecipient("Versicherung AG", "Postfach 1\n80333 München");
        values["Betreff"] = "Kündigung PHV-1";
        var input = new RenditionInput("Kündigung", new ChapterFrontDto(), [new("text", "Brief", 1, "Sehr geehrte Damen und Herren,\n\nhiermit kündige ich.")],
            PdfSettingsDto.Defaults.With(new PdfSettingsDto { LetterMode = true }), values.Resolve, _ => null);

        var result = DocxBuilder.Build(BuiltInLayouts.Letter(), input);
        var text = FakeWorker.DocxText(result.Docx);
        Assert.Contains("Anna Muster · Weg 1 · 12345 Ort", text, StringComparison.Ordinal);
        Assert.Contains("Versicherung AG", text, StringComparison.Ordinal);
        Assert.Contains("Kündigung PHV-1", text, StringComparison.Ordinal);
        Assert.Contains("hiermit kündige ich.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Inhalt", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Änderungsverzeichnis", text, StringComparison.Ordinal);
    }

    [Fact]
    public void WordFieldsOfTheTemplateAreFrozenAndMissingStylesAdded()
    {
        // Vorlage mit FILENAME in der Fußzeile und ohne Formatvorlagen
        using var stream = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(stream, DocumentFormat.OpenXml.WordprocessingDocumentType.Template))
        {
            var main = doc.AddMainDocumentPart();
            main.Document = new W.Document(new W.Body(new W.Paragraph(new W.Run(new W.Text("{{Inhalt}}")))));
            var footer = main.AddNewPart<FooterPart>();
            footer.Footer = new W.Footer(new W.Paragraph(
                new W.Run(new W.FieldChar { FieldCharType = W.FieldCharValues.Begin }),
                new W.Run(new W.FieldCode(" FILENAME \\* MERGEFORMAT ")),
                new W.Run(new W.FieldChar { FieldCharType = W.FieldCharValues.Separate }),
                new W.Run(new W.Text("arbeitsdatei.docx")),
                new W.Run(new W.FieldChar { FieldCharType = W.FieldCharValues.End })));
            main.Document.Body!.Append(new W.SectionProperties(new W.FooterReference { Type = W.HeaderFooterValues.Default, Id = main.GetIdOfPart(footer) }));
        }

        var result = DocxBuilder.Build(stream.ToArray(), Input(new PdfSettingsDto { Cover = false }));
        var text = FakeWorker.DocxText(result.Docx);
        Assert.DoesNotContain("arbeitsdatei.docx", text, StringComparison.Ordinal);
        Assert.Contains("caption", result.AddedStyles);
        Assert.Contains("heading 1", result.AddedStyles);
    }
}

/// <summary>PDF der Kapiteldokumente über die API (M7.3).</summary>
public sealed class PdfTests(ServerFixture server) : IClassFixture<ServerFixture>, IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static int _counter;
    private HttpClient _admin = null!;
    private HttpClient _member = null!;
    private Guid _memberPerson;

    public async ValueTask InitializeAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        _admin = await TestAccounts.AdminAsync(server);
        _member = await TestAccounts.CreateAsync(server, _admin, $"pdf-bea{n}@example.test", $"Bea {n}", HouseholdRoles.Member);
        _memberPerson = (await TestAccounts.MeAsync(_member)).PersonId!.Value;
    }

    public ValueTask DisposeAsync()
    {
        _admin.Dispose();
        _member.Dispose();
        return ValueTask.CompletedTask;
    }

    private Task<int> ProcessAsync() => server.Services.GetRequiredService<ProcessingService>().RunOnceAsync(Ct);

    [Fact]
    public async Task AFassungGetsItsPdfFromTheLayoutTemplate()
    {
        var document = await ChapterDocumentAsync("Gartenhaus", "Der Schuppen hat **zwei** Türen.");
        await ProcessAsync();

        Assert.Contains("docx-pdf", server.Worker.Calls);
        var dto = (await _member.GetFromJsonAsync<DocumentDto>($"/api/documents/{document}", Ct))!;
        Assert.Equal("application/pdf", dto.Current.PreviewType);
        var preview = await _member.GetStringAsync($"/api/documents/{document}/preview", Ct);
        Assert.StartsWith(FakeWorker.OcrMarker, preview, StringComparison.Ordinal);
        Assert.Contains("Der Schuppen hat zwei Türen.", preview, StringComparison.Ordinal);
        // Nicht freigegeben: Vorschau, PDF und Word tragen den Stempel (311).
        Assert.EndsWith(FakeWorker.StampMarker, preview, StringComparison.Ordinal);
        Assert.EndsWith(FakeWorker.StampMarker, await _member.GetStringAsync($"/api/documents/{document}/pdf", Ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Conflict, (await _member.PostAsync($"/api/documents/{document}/pdf/freeze", null, Ct)).StatusCode);
        // Freigegeben mit Notiz: neu gesetzt, weil sie im Änderungsverzeichnis steht, und ohne Stempel.
        Assert.Equal(HttpStatusCode.OK, (await _member.PostAsJsonAsync($"/api/documents/{document}/release", new ReleaseRequest("Erste Fassung"), Ct)).StatusCode);
        await ProcessAsync();
        preview = await _member.GetStringAsync($"/api/documents/{document}/preview", Ct);
        Assert.DoesNotContain(FakeWorker.StampMarker, preview, StringComparison.Ordinal);
        // Platzhalter und Deckblatt aus der Layoutvorlage „myDocs Standard“
        Assert.Contains("Gartenhaus", preview, StringComparison.Ordinal);

        using var pdf = await _member.GetAsync($"/api/documents/{document}/pdf", Ct);
        Assert.Equal("attachment", pdf.Content.Headers.ContentDisposition?.DispositionType);
        // Downloads bleiben ohne Rahmen.
        Assert.Equal("DENY", Assert.Single(pdf.Headers.GetValues("X-Frame-Options")));
        using var docx = await _member.GetAsync($"/api/documents/{document}/docx", Ct);
        Assert.Contains("Der Schuppen hat", FakeWorker.DocxText(await docx.Content.ReadAsByteArrayAsync(Ct)), StringComparison.Ordinal);

        // Die Fassung hat sich Layoutvorlage und Version gemerkt (189).
        var markdown = await _member.GetStringAsync($"/api/documents/{document}/content?download=true", Ct);
        Assert.Contains("layoutVersion: 1", markdown, StringComparison.Ordinal);

        // Als eigenes Dokument ablegen: ein festes PDF an denselben Einträgen
        var frozen = await _member.PostAsync($"/api/documents/{document}/pdf/freeze", null, Ct);
        Assert.Equal(HttpStatusCode.OK, frozen.StatusCode);
        var copy = (await frozen.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
        Assert.Equal("application/pdf", copy.Current.ContentType);
        Assert.Equal(dto.ObjectIds, copy.ObjectIds);
        Assert.StartsWith("Gartenhaus (PDF, Fassung 1)", copy.Title, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheDraftPreviewCarriesAWatermarkAndGlobalSettingsApply()
    {
        var document = await ChapterDocumentAsync("Vorschau", "Arbeitsstand.", commit: false);
        Assert.Equal(HttpStatusCode.OK, (await _admin.PutAsJsonAsync("/api/admin/pdf", new PdfDefaultsDto { Settings = new PdfSettingsDto { TocDepth = 0 } }, Ct)).StatusCode);
        try
        {
            using var preview = await _member.GetAsync($"/api/documents/{document}/chapters/preview", Ct);
            Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
            Assert.Equal("application/pdf", preview.Content.Headers.ContentType?.MediaType);
            // Nur die eigene Seite darf die Vorschau im Rahmen zeigen (Vorschaudialog).
            Assert.Equal("SAMEORIGIN", Assert.Single(preview.Headers.GetValues("X-Frame-Options")));
            Assert.Contains("frame-ancestors 'self'", Assert.Single(preview.Headers.GetValues("Content-Security-Policy")), StringComparison.Ordinal);
            var docx = server.Worker.LastDocx!;
            using var package = WordprocessingDocument.Open(new MemoryStream(docx), false);
            Assert.Contains(package.MainDocumentPart!.HeaderParts, h => h.Header!.OuterXml.Contains("ENTWURF", StringComparison.Ordinal));
            Assert.DoesNotContain(package.MainDocumentPart.Document!.Descendants<W.FieldCode>(), f => f.Text.Contains("TOC", StringComparison.Ordinal));
        }
        finally
        {
            await _admin.PutAsJsonAsync("/api/admin/pdf", new PdfDefaultsDto(), Ct);
        }
    }

    [Fact]
    public async Task TheDraftPreviewIsCreatedFirstAndThenShownFromItsOwnAddress()
    {
        var document = await ChapterDocumentAsync("Vorschau mit Adresse", "Arbeitsstand.", commit: false);
        var chapters = new ChapterClient(_member);
        var token = await chapters.CreateDraftPreviewAsync(document, Ct);

        // Im Rahmen der eigenen Seite, wie die übrige Vorschau (Safari zeigt kein Blob-PDF unter der CSP der App).
        using var inline = await _member.GetAsync(ChapterClient.DraftPreviewUrl(document, token), Ct);
        Assert.Equal(HttpStatusCode.OK, inline.StatusCode);
        Assert.Equal("application/pdf", inline.Content.Headers.ContentType?.MediaType);
        Assert.Equal("inline", inline.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("SAMEORIGIN", Assert.Single(inline.Headers.GetValues("X-Frame-Options")));

        using var download = await _member.GetAsync(ChapterClient.DraftPreviewUrl(document, token, download: true), Ct);
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Matches("^Vorschau mit Adresse - \\d{4}-\\d{2}-\\d{2} \\(Entwurf\\)\\.pdf$", download.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.Equal("DENY", Assert.Single(download.Headers.GetValues("X-Frame-Options")));

        // Nur für die Person, die den Entwurf erzeugt hat; ein neuer Entwurf ersetzt den alten.
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.GetAsync(ChapterClient.DraftPreviewUrl(document, token), Ct)).StatusCode);
        var next = await chapters.CreateDraftPreviewAsync(document, Ct);
        Assert.Equal(HttpStatusCode.NotFound, (await _member.GetAsync(ChapterClient.DraftPreviewUrl(document, token), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _member.GetAsync(ChapterClient.DraftPreviewUrl(document, next), Ct)).StatusCode);
    }

    [Fact]
    public async Task TheDraftPreviewReportsAnUnreachableWorkerAsAnError()
    {
        var document = await ChapterDocumentAsync("Vorschau ohne Worker", "Arbeitsstand.", commit: false);
        var chapters = new ChapterClient(_member);

        server.Worker.Unavailable = true;
        try
        {
            // Der Editor zeigt dazu eine Meldung statt eines leeren Dialogs.
            var error = await Assert.ThrowsAsync<ApiException>(() => chapters.CreateDraftPreviewAsync(document, Ct));
            Assert.Equal(TemplateErrors.WorkerUnavailable, error.Code);
        }
        finally
        {
            server.Worker.Unavailable = false;
        }
    }

    [Fact]
    public async Task ATerminationLetterGetsAddressSubjectAndEntryFromTheLetterLayout()
    {
        var broker = await _member.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("contact", new ObjectData
        { Title = "Makler", Fields = new() { ["name"] = "Hans Huber", ["company"] = "Maklerbüro Huber", ["address"] = "Hauptstraße 1\n80331 München" } }, null, _memberPerson), Ct);
        var brokerId = (await broker.Content.ReadFromJsonAsync<ObjectDto>(Ct))!.Id;
        var policy = await _member.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("insurance", new ObjectData
        { Title = "Privathaftpflicht", Fields = new() { ["insuranceKind"] = "liability", ["insurer"] = "HUK", ["broker"] = brokerId.ToString() } }, null, _memberPerson), Ct);
        var policyId = (await policy.Content.ReadFromJsonAsync<ObjectDto>(Ct))!.Id;
        var templates = (await _member.GetFromJsonAsync<List<TemplateDto>>("/api/templates?kind=chapter", Ct))!;
        var termination = templates.Single(t => t.BuiltInKey == "chapter-termination");
        Assert.Contains("Absender.Name", termination.Placeholders);

        var created = await _member.PostAsJsonAsync("/api/documents/new", new NewDocumentRequest(termination.Id, "Kündigung Haftpflicht")
        { ObjectId = policyId, RecipientObjectId = brokerId }, Ct);
        var document = (await created.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
        Assert.Equal("cancellation", document.Kind);
        var chapters = (await _member.GetFromJsonAsync<ChapterDocumentDto>($"/api/documents/{document.Id}/chapters", Ct))!;
        Assert.Equal("Maklerbüro Huber, Hans Huber", chapters.Front.Letter?.RecipientName);
        Assert.Equal(true, chapters.Front.Settings?.LetterMode);

        await ProcessAsync();
        var pdf = await _member.GetStringAsync($"/api/documents/{document.Id}/preview", Ct);
        Assert.Contains("Maklerbüro Huber, Hans Huber", pdf, StringComparison.Ordinal);
        Assert.Contains("Hauptstraße 1", pdf, StringComparison.Ordinal);
        Assert.Contains("Kündigung: Privathaftpflicht", pdf, StringComparison.Ordinal);
        Assert.Contains("hiermit kündige ich den Vertrag „Privathaftpflicht“", pdf, StringComparison.Ordinal);
        // Briefe ohne Überschriften, Verzeichnis und Deckblatt
        Assert.DoesNotContain("Anschreiben", pdf, StringComparison.Ordinal);
        Assert.DoesNotContain("Inhalt\n", pdf, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LayoutTemplatesAreCheckedWhenUploaded()
    {
        server.Worker.Fonts.Clear();
        server.Worker.Fonts.AddRange(["DejaVuSans", "LiberationMono"]);
        try
        {
            using var form = new MultipartFormDataContent();
            var file = new ByteArrayContent(LayoutWithFont("Titillium Web"));
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(file, "file", "Firma.dotx");
            var response = await _member.PostAsync(new Uri("/api/templates?kind=layout", UriKind.Relative), form, Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var template = (await response.Content.ReadFromJsonAsync<TemplateDto>(Ct))!;
            Assert.NotNull(template.Check);
            Assert.Contains("font-substituted:Titillium Web", template.Check!.Warnings);
            Assert.Contains("no-content-anchor", template.Check.Warnings);
            Assert.Contains(template.Check.Warnings, w => w.StartsWith("missing-style:", StringComparison.Ordinal));
            using var probe = await _member.GetAsync($"/api/templates/{template.Id}/probe", Ct);
            Assert.Equal(HttpStatusCode.OK, probe.StatusCode);
            Assert.Equal("SAMEORIGIN", Assert.Single(probe.Headers.GetValues("X-Frame-Options")));

            // Einstellungen der Layoutvorlage, auch bei mitgelieferten (264)
            var settings = await _member.PutAsJsonAsync($"/api/templates/{template.Id}/pdf-settings", new PdfSettingsDto { Cover = false }, Ct);
            Assert.Equal(HttpStatusCode.OK, settings.StatusCode);
            Assert.Equal(false, (await _member.GetFromJsonAsync<TemplateDto>($"/api/templates/{template.Id}", Ct))!.PdfSettings?.Cover);
            var standard = (await _member.GetFromJsonAsync<List<TemplateDto>>("/api/templates?kind=layout", Ct))!.Single(t => t.BuiltInKey == "layout-standard");
            Assert.True(standard.IsDefaultLayout);
            Assert.Equal(HttpStatusCode.OK, (await _member.PutAsJsonAsync($"/api/templates/{standard.Id}/pdf-settings", new PdfSettingsDto(), Ct)).StatusCode);
        }
        finally
        {
            server.Worker.Fonts.Clear();
            server.Worker.Fonts.AddRange(["Carlito", "Carlito-Bold", "LiberationMono"]);
        }
    }

    // ----- Hilfen -----

    private async Task<Guid> ChapterDocumentAsync(string title, string body, bool commit = true)
    {
        var item = await _member.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("contact", new ObjectData { Title = title, Fields = new() { ["name"] = title } }, null, _memberPerson), Ct);
        var objectId = (await item.Content.ReadFromJsonAsync<ObjectDto>(Ct))!.Id;
        var templates = (await _member.GetFromJsonAsync<List<TemplateDto>>("/api/templates", Ct))!;
        var created = await _member.PostAsJsonAsync("/api/documents/new", new NewDocumentRequest(templates.Single(t => t.BuiltInKey == "chapter-documentation").Id, title) { ObjectId = objectId }, Ct);
        var document = (await created.Content.ReadFromJsonAsync<DocumentDto>(Ct))!.Id;
        Assert.Equal(HttpStatusCode.OK, (await _member.PostAsync($"/api/documents/{document}/editor", null, Ct)).StatusCode);
        var draft = (await _member.GetFromJsonAsync<ChapterDocumentDto>($"/api/documents/{document}/chapters", Ct))!;
        var saved = await _member.PutAsJsonAsync($"/api/documents/{document}/chapters", new ChapterSaveRequest(title, draft.Front, [new("inhalt", "Inhaltliches", 1, body)]), Ct);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        if (commit)
        {
            Assert.Equal(HttpStatusCode.OK, (await _member.PostAsJsonAsync($"/api/documents/{document}/chapters/commit", new ChapterCommitRequest("Test"), Ct)).StatusCode);
        }

        return document;
    }

    private static byte[] LayoutWithFont(string font)
    {
        using var stream = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(stream, DocumentFormat.OpenXml.WordprocessingDocumentType.Template))
        {
            var main = doc.AddMainDocumentPart();
            main.Document = new W.Document(new W.Body(new W.Paragraph(new W.Run(new W.Text("Briefkopf")))));
            var styles = main.AddNewPart<StyleDefinitionsPart>();
            styles.Styles = new W.Styles(new W.DocDefaults(new W.RunPropertiesDefault(new W.RunPropertiesBaseStyle(new W.RunFonts { Ascii = font, HighAnsi = font }))));
        }

        return stream.ToArray();
    }
}
