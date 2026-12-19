using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Templates;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;
using MyDocs.Shared.Templates;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace MyDocs.Tests;

/// <summary>Vorlagen, Formatkatalog und „Neues Dokument“ (M7.1, 184–190, 201, 202).</summary>
public sealed class TemplateTests(ServerFixture server) : IClassFixture<ServerFixture>, IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static int _counter;
    private HttpClient _admin = null!;
    private HttpClient _member = null!;
    private HttpClient _guest = null!;
    private Guid _memberPerson;

    public async ValueTask InitializeAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        _admin = await TestAccounts.AdminAsync(server);
        _member = await TestAccounts.CreateAsync(server, _admin, $"tpl-bea{n}@example.test", $"Bea {n}", HouseholdRoles.Member);
        _guest = await TestAccounts.CreateAsync(server, _admin, $"tpl-opa{n}@example.test", $"Opa {n}", HouseholdRoles.Guest);
        _memberPerson = (await TestAccounts.MeAsync(_member)).PersonId!.Value;
    }

    public ValueTask DisposeAsync()
    {
        _admin.Dispose();
        _member.Dispose();
        _guest.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task BuiltInTemplatesExistForEveryFormatButApple()
    {
        var templates = await _member.GetFromJsonAsync<List<TemplateDto>>("/api/templates", Ct);
        var builtIn = templates!.Where(t => t.BuiltIn).ToList();
        foreach (var format in new[] { "docx", "xlsx", "pptx", "odt", "ods", "odp", "md", "txt" })
        {
            Assert.Contains(builtIn, t => t.Format == format);
        }

        Assert.DoesNotContain(builtIn, t => t.Format is "pages" or "numbers" or "key");
        Assert.All(builtIn, t => Assert.True(t is { CanEdit: true, CanDelete: false }));

        // Mitgelieferte lassen sich ändern und ausblenden, aber nicht löschen.
        var docx = builtIn.First(t => t.BuiltInKey == "blank-docx");
        var delete = await _member.DeleteAsync($"/api/templates/{docx.Id}", Ct);
        Assert.Equal(HttpStatusCode.BadRequest, delete.StatusCode);
        Assert.Equal(TemplateErrors.BuiltIn, await ApiError(delete));
    }

    [Fact]
    public async Task FormatsShowMicrosoftAndTextButHideLibreOfficeAndAppleByDefault()
    {
        var formats = (await _member.GetFromJsonAsync<List<FormatDto>>("/api/formats", Ct))!;
        Assert.True(formats.Single(f => f.Extension == "docx").Visible);
        Assert.True(formats.Single(f => f.Extension == "md").Visible);
        Assert.False(formats.Single(f => f.Extension == "odt").Visible);
        Assert.False(formats.Single(f => f.Extension == "pages").Visible);
        Assert.True(formats.Single(f => f.Extension == "docx").Templates >= 1);
        Assert.Equal(EditModes.Chapters, formats.Single(f => f.Extension == "md").EditMode);
    }

    [Fact]
    public async Task AdminChangesVisibilityAndAddsCustomFormats()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await _member.PutAsJsonAsync("/api/admin/formats", new FormatSettingsDto(), Ct)).StatusCode);

        var settings = new FormatSettingsDto
        {
            Visible = new() { ["odt"] = true, ["pptx"] = false },
            Custom = [new CustomFormatDto(".DRAWIO", "Diagramm", "application/xml")],
        };
        var saved = await _admin.PutAsJsonAsync("/api/admin/formats", settings, Ct);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var formats = (await _member.GetFromJsonAsync<List<FormatDto>>("/api/formats", Ct))!;
        Assert.True(formats.Single(f => f.Extension == "odt").Visible);
        Assert.False(formats.Single(f => f.Extension == "pptx").Visible);
        var custom = formats.Single(f => f.Extension == "drawio");
        Assert.True(custom.Custom);
        Assert.Equal("Diagramm", custom.Name);
        Assert.Equal(EditModes.Checkout, custom.EditMode);

        // Endungen des Grundbestands und Makro-Formate sind keine eigenen Formate.
        foreach (var bad in new[] { "dotx", "docm", "a.b", "" })
        {
            var rejected = await _admin.PutAsJsonAsync("/api/admin/formats", new FormatSettingsDto { Custom = [new CustomFormatDto(bad, "X", null)] }, Ct);
            Assert.Equal(TemplateErrors.InvalidExtension, await ApiError(rejected));
        }

        // Eine Vorlage im eigenen Format verhindert, dass es verschwindet.
        var template = await UploadTemplateAsync(_member, Encoding.UTF8.GetBytes("<mxfile/>"), "Ablauf.drawio");
        Assert.Equal("drawio", template.Format);
        var remove = await _admin.PutAsJsonAsync("/api/admin/formats", new FormatSettingsDto(), Ct);
        Assert.Equal(TemplateErrors.FormatInUse, await ApiError(remove));
        Assert.Equal(HttpStatusCode.NoContent, (await _member.DeleteAsync($"/api/templates/{template.Id}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _admin.PutAsJsonAsync("/api/admin/formats", new FormatSettingsDto(), Ct)).StatusCode);
    }

    [Fact]
    public async Task NewWordDocumentAtAnEntryFillsPlaceholdersFromEntrySenderAndRecipient()
    {
        // Absender mit Anschrift, Empfänger als Kontakt, auf den der Eintrag verweist (202)
        var me = (await _member.GetFromJsonAsync<List<PersonDto>>("/api/persons", Ct))!.Single(p => p.Id == _memberPerson);
        Assert.Equal(HttpStatusCode.OK, (await _member.PutAsJsonAsync($"/api/persons/{me.Id}", new PersonRequest(me.DisplayName, null, null) { Address = "Gartenstraße 12\n85521 Ottobrunn" }, Ct)).StatusCode);
        var broker = await ObjectAsync(_member, "contact", "Maklerbüro Huber", new() { ["name"] = "Hans Huber", ["company"] = "Maklerbüro Huber", ["address"] = "Hauptstraße 1\n80331 München" });
        var policy = await ObjectAsync(_member, "insurance", "Haftpflicht", new() { ["insuranceKind"] = "liability", ["insurer"] = "HUK", ["policyNumber"] = "PHV-55443", ["broker"] = broker.ToString() });

        var recipients = (await _member.GetFromJsonAsync<List<RecipientDto>>($"/api/templates/recipients?objectId={policy}", Ct))!;
        var suggested = Assert.Single(recipients, r => r.Suggested);
        Assert.Equal(broker, suggested.ObjectId);
        Assert.Equal("Maklerbüro Huber, Hans Huber", suggested.Name);

        // Eigene Vorlage mit Platzhaltern, in Word üblich auf mehrere Läufe verteilt
        var template = await UploadTemplateAsync(_member, Docx(["{{Absender.Zeile}}", "{{Empfänger.Adresse}}", "Betreff: {{Betreff}}", "Datum: {{Datum}}", "Nr. {{Dokumentnummer}}", "{{Unbekannt}}"], splitFirst: true), "Kündigung.dotx");
        Assert.Equal("docx", template.Format);
        Assert.Contains("Empfänger.Adresse", template.Placeholders);
        Assert.Equal(["Unbekannt"], template.UnknownPlaceholders);
        Assert.Equal(HttpStatusCode.OK, (await _member.PutAsJsonAsync($"/api/templates/{template.Id}", new TemplateUpdateRequest("Kündigung", "Brief", DocumentKinds.BuiltIn[6], true), Ct)).StatusCode);

        var created = await _member.PostAsJsonAsync("/api/documents/new", new NewDocumentRequest(template.Id, "Kündigung Haftpflicht")
        {
            ObjectId = policy,
            RecipientObjectId = broker,
            Subject = "Kündigung Versicherungsnummer {{Eintrag.policyNumber}}",
            DocumentDate = new DateOnly(2026, 11, 29),
        }, Ct);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var document = (await created.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
        Assert.Equal("Kündigung Haftpflicht - 2026-11-29.docx", document.Current.FileName);
        Assert.Equal("cancellation", document.Kind);
        Assert.Equal([policy], document.ObjectIds);

        var text = WordText(await _member.GetByteArrayAsync($"/api/documents/{document.Id}/content?download=true", Ct));
        Assert.Contains($"{me.DisplayName} · Gartenstraße 12 · 85521 Ottobrunn", text, StringComparison.Ordinal);
        Assert.Contains("Maklerbüro Huber, Hans Huber|Hauptstraße 1|80331 München", text, StringComparison.Ordinal);
        Assert.Contains("Betreff: Kündigung Versicherungsnummer PHV-55443", text, StringComparison.Ordinal);
        Assert.Contains("Datum: 29.11.2026", text, StringComparison.Ordinal);
        // Die Nummer (234) steht schon in der Datei und ist die des neuen Dokuments.
        Assert.Contains($"Nr. {document.Number}", text, StringComparison.Ordinal);
        Assert.Contains("{{Unbekannt}}", text, StringComparison.Ordinal);

        // Aus einer .dotx wird ein normales Dokument.
        using var package = WordprocessingDocument.Open(new MemoryStream(await _member.GetByteArrayAsync($"/api/documents/{document.Id}/content?download=true", Ct)), false);
        Assert.Equal(DocumentFormat.OpenXml.WordprocessingDocumentType.Document, package.DocumentType);
    }

    [Fact]
    public async Task NewDocumentWithoutEntryLandsInOwnInbox()
    {
        var templates = (await _member.GetFromJsonAsync<List<TemplateDto>>("/api/templates", Ct))!;
        var xlsx = templates.Single(t => t.BuiltInKey == "blank-xlsx");
        var created = await _member.PostAsJsonAsync("/api/documents/new", new NewDocumentRequest(xlsx.Id, "Haushaltsbuch 2027"), Ct);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var document = (await created.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
        Assert.Empty(document.ObjectIds);
        Assert.Matches("^Haushaltsbuch 2027 - \\d{4}-\\d{2}-\\d{2}\\.xlsx$", document.Current.FileName);
        Assert.Null(document.Current.OriginalName);
        Assert.StartsWith("application/vnd.openxmlformats-officedocument.spreadsheetml", document.Current.ContentType, StringComparison.Ordinal);

        var inbox = (await _member.GetFromJsonAsync<List<InboxItemDto>>("/api/inbox", Ct))!;
        var item = Assert.Single(inbox, i => i.Id == document.Id);
        Assert.Equal(DocumentSources.Template, item.Source);
        Assert.False(item.Household);
        // Andere sehen den privaten Posteingang nicht.
        Assert.DoesNotContain((await _admin.GetFromJsonAsync<List<InboxItemDto>>("/api/inbox", Ct))!, i => i.Id == document.Id);
    }

    [Fact]
    public async Task OdtTemplatesGetPlaceholdersFilledAndOdfTemplatesBecomeDocuments()
    {
        var template = await UploadTemplateAsync(_member, Odf("application/vnd.oasis.opendocument.text-template",
            "<text:p>Hallo <text:span>{{Ti</text:span>tel}}</text:p><text:p>{{Empfänger.Adresse}}</text:p>"), "Brief.ott");
        Assert.Equal("odt", template.Format);
        var created = await _member.PostAsJsonAsync("/api/documents/new", new NewDocumentRequest(template.Id, "Mein Brief")
        {
            RecipientName = "Frau Muster",
            RecipientAddress = "Weg 1\n12345 Ort",
        }, Ct);
        var document = (await created.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
        Assert.Matches("^Mein Brief - \\d{4}-\\d{2}-\\d{2}\\.odt$", document.Current.FileName);
        using var zip = new ZipArchive(new MemoryStream(await _member.GetByteArrayAsync($"/api/documents/{document.Id}/content?download=true", Ct)));
        Assert.Equal("application/vnd.oasis.opendocument.text", new StreamReader(zip.GetEntry("mimetype")!.Open()).ReadToEnd());
        var content = new StreamReader(zip.GetEntry("content.xml")!.Open()).ReadToEnd();
        Assert.Contains("Hallo <text:span>Mein Brief</text:span>", content, StringComparison.Ordinal);
        Assert.Contains("Frau Muster<text:line-break />Weg 1<text:line-break />12345 Ort", content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BuiltInTemplatesCanBeRenamedEditedAndReset()
    {
        var template = (await _member.GetFromJsonAsync<List<TemplateDto>>("/api/templates", Ct))!.Single(t => t.BuiltInKey == "blank-txt");
        Assert.Equal((EditModes.Text, false), (template.EditMode, template.Customized));
        var url = $"/api/templates/{template.Id}";

        // Nur gespeichert, ohne Änderung: weiter der übersetzte Name.
        var update = new TemplateUpdateRequest("Leere Textdatei", null, null, true) { KeepBuiltInName = true };
        var same = (await (await _member.PutAsJsonAsync(url, update, Ct)).Content.ReadFromJsonAsync<TemplateDto>(Ct))!;
        Assert.Equal(("blank-txt", false), (same.BuiltInKey, same.Customized));

        var renamed = (await (await _member.PutAsJsonAsync(url, new TemplateUpdateRequest("Notizzettel", "Für unterwegs", null, false), Ct)).Content.ReadFromJsonAsync<TemplateDto>(Ct))!;
        Assert.Equal(("Notizzettel", null, true, true, true), (renamed.Name, renamed.BuiltInKey, renamed.BuiltIn, renamed.Customized, renamed.Household));

        var content = (await _member.GetFromJsonAsync<TemplateContentDto>($"{url}/editor", Ct))!;
        var saved = (await (await _member.PutAsJsonAsync($"{url}/editor", content with { Text = "Notiz vom {{Datum}}" }, Ct)).Content.ReadFromJsonAsync<TemplateContentDto>(Ct))!;
        Assert.Equal((content.Version + 1, "Notiz vom {{Datum}}"), (saved.Version, saved.Text));

        // Der alte Stand der Seite überschreibt nichts unbemerkt.
        var stale = await _member.PutAsJsonAsync($"{url}/editor", content with { Text = "Anders" }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(TemplateErrors.Changed, await ApiError(stale));
        Assert.Equal(HttpStatusCode.Forbidden, (await _guest.PostAsync(new Uri($"{url}/reset", UriKind.Relative), null, Ct)).StatusCode);

        // Ein Neustart mit neuerer Revision lässt den eigenen Inhalt stehen.
        await using (var scope = server.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MyDocsDbContext>();
            await db.Templates.Where(t => t.Id == template.Id).ExecuteUpdateAsync(s => s.SetProperty(t => t.BuiltInRevision, 0), Ct);
        }

        await TemplateSeeder.EnsureAsync(server.Services, Ct);
        var pending = (await _member.GetFromJsonAsync<TemplateDto>(url, Ct))!;
        Assert.Equal((saved.Version, true), (pending.Version, pending.UpdateAvailable));

        var reset = (await (await _member.PostAsync(new Uri($"{url}/reset", UriKind.Relative), null, Ct)).Content.ReadFromJsonAsync<TemplateDto>(Ct))!;
        Assert.Equal(("blank-txt", false, false, null), (reset.BuiltInKey, reset.Customized, reset.UpdateAvailable, reset.Description));
        Assert.Equal(string.Empty, await _member.GetStringAsync($"{url}/content", Ct));
        Assert.Equal("Notiz vom {{Datum}}", await _member.GetStringAsync($"{url}/content?version={saved.Version}", Ct));
    }

    [Fact]
    public async Task EarlierVersionsOfATemplateCanBeRestored()
    {
        var mine = await UploadTemplateAsync(_member, Encoding.UTF8.GetBytes("Eins"), "Liste.txt", household: false);
        await UploadAsync(_member, $"/api/templates/{mine.Id}/versions", Encoding.UTF8.GetBytes("Zwei"), "Liste 2.txt");
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.GetAsync(new Uri($"/api/templates/{mine.Id}/versions", UriKind.Relative), Ct)).StatusCode);

        var restored = await _member.PostAsync(new Uri($"/api/templates/{mine.Id}/versions/1/restore", UriKind.Relative), null, Ct);
        Assert.Equal(3, (await restored.Content.ReadFromJsonAsync<TemplateDto>(Ct))!.Version);
        Assert.Equal("Eins", await _member.GetStringAsync($"/api/templates/{mine.Id}/content", Ct));
        var versions = (await _member.GetFromJsonAsync<List<TemplateVersionDto>>($"/api/templates/{mine.Id}/versions", Ct))!;
        Assert.Equal([3, 2, 1], versions.Select(v => v.Number));
        Assert.All(versions, v => Assert.NotNull(v.Person));
    }

    [Fact]
    public async Task ChapterTemplatesAreEditedAsChapters()
    {
        var source = (await _member.GetFromJsonAsync<List<TemplateDto>>("/api/templates?kind=chapter", Ct))!.Single(t => t.BuiltInKey == "chapter-protocol");
        var mine = await UploadAsync(_member, "/api/templates?kind=chapter&household=false", await _member.GetByteArrayAsync($"/api/templates/{source.Id}/content", Ct), "Mein Protokoll.md");
        var id = (await mine.Content.ReadFromJsonAsync<TemplateDto>(Ct))!.Id;
        var content = (await _member.GetFromJsonAsync<TemplateContentDto>($"/api/templates/{id}/editor", Ct))!;
        Assert.NotEmpty(content.Chapters!);

        // Unverändert speichern: keine neue Version.
        var same = (await (await _member.PutAsJsonAsync($"/api/templates/{id}/editor", content, Ct)).Content.ReadFromJsonAsync<TemplateContentDto>(Ct))!;
        var changed = same with { Chapters = [.. same.Chapters!, new ChapterDto("nachtrag", "Nachtrag", 1, "Für {{Titel}}")] };
        Assert.Equal(HttpStatusCode.OK, (await _member.PutAsJsonAsync($"/api/templates/{id}/editor", changed, Ct)).StatusCode);
        var created = await _member.PostAsJsonAsync("/api/documents/new", new NewDocumentRequest(id, "Sitzung"), Ct);
        var document = (await created.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
        Assert.Contains("Nachtrag", await _member.GetStringAsync($"/api/documents/{document.Id}/content?download=true", Ct), StringComparison.Ordinal);

        var empty = await _member.PutAsJsonAsync($"/api/templates/{id}/editor", changed with { Version = changed.Version + 1, Chapters = [] }, Ct);
        Assert.Equal(ChapterErrors.InvalidStructure, await ApiError(empty));
    }

    [Fact]
    public async Task TemplatesWithMacrosOrUnknownFormatsAreRejected()
    {
        var macro = await UploadAsync(_member, "/api/templates?kind=file", Docx(["x"]), "Makro.dotm");
        Assert.Equal(TemplateErrors.Macros, await ApiError(macro));
        var hidden = await UploadAsync(_member, "/api/templates?kind=file", ZipWith("word/vbaProject.bin"), "Harmlos.docx");
        Assert.Equal(TemplateErrors.Macros, await ApiError(hidden));
        var unknown = await UploadAsync(_member, "/api/templates?kind=file", [1, 2, 3], "Bild.xyz");
        Assert.Equal(TemplateErrors.UnknownFormat, await ApiError(unknown));
        var layout = await UploadAsync(_member, "/api/templates?kind=layout", [1, 2, 3], "Liste.xlsx");
        Assert.Equal(TemplateErrors.WrongFormat, await ApiError(layout));
    }

    [Fact]
    public async Task PrivateTemplatesBelongToTheirOwnerAndGuestsCannotChangeAnything()
    {
        var mine = await UploadTemplateAsync(_member, Docx(["Privat"]), "Meine Vorlage.docx", household: false);
        Assert.False(mine.Household);
        Assert.DoesNotContain((await _admin.GetFromJsonAsync<List<TemplateDto>>("/api/templates", Ct))!, t => t.Id == mine.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.PostAsJsonAsync("/api/documents/new", new NewDocumentRequest(mine.Id, "X"), Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(_guest, "/api/templates", Docx(["x"]), "Gast.docx")).StatusCode);
        var shared = (await _guest.GetFromJsonAsync<List<TemplateDto>>("/api/templates", Ct))!.First(t => t.BuiltInKey == "blank-docx");
        Assert.Equal(HttpStatusCode.Forbidden, (await _guest.PostAsJsonAsync("/api/documents/new", new NewDocumentRequest(shared.Id, "X"), Ct)).StatusCode);

        // Neue Version: gleiches Format, Nummer steigt.
        var v2 = await UploadAsync(_member, $"/api/templates/{mine.Id}/versions", Docx(["Neu"]), "Meine Vorlage v2.docx");
        Assert.Equal(HttpStatusCode.OK, v2.StatusCode);
        Assert.Equal(2, (await v2.Content.ReadFromJsonAsync<TemplateDto>(Ct))!.Version);
        var wrong = await UploadAsync(_member, $"/api/templates/{mine.Id}/versions", [1], "Tabelle.xlsx");
        Assert.Equal(TemplateErrors.WrongFormat, await ApiError(wrong));
    }

    [Fact]
    public async Task HiddenTemplatesStayInTheListButCountNoLongerForFormats()
    {
        var mine = await UploadTemplateAsync(_member, Encoding.UTF8.GetBytes("Notiz vom {{Datum}}"), "Notiz.txt");
        var before = (await _member.GetFromJsonAsync<List<FormatDto>>("/api/formats", Ct))!.Single(f => f.Extension == "txt").Templates;
        var hidden = await _member.PutAsJsonAsync($"/api/templates/{mine.Id}/hidden", new TemplateHiddenRequest(true), Ct);
        Assert.True((await hidden.Content.ReadFromJsonAsync<TemplateDto>(Ct))!.Hidden);
        var after = (await _member.GetFromJsonAsync<List<FormatDto>>("/api/formats", Ct))!.Single(f => f.Extension == "txt").Templates;
        Assert.Equal(before - 1, after);

        // Text-Vorlagen füllen Platzhalter ebenso.
        var created = await _member.PostAsJsonAsync("/api/documents/new", new NewDocumentRequest(mine.Id, "Notiz") { DocumentDate = new DateOnly(2026, 1, 2) }, Ct);
        var document = (await created.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
        Assert.Equal("Notiz vom 02.01.2026", await _member.GetStringAsync($"/api/documents/{document.Id}/content?download=true", Ct));
    }

    // ----- Hilfen -----

    private async Task<Guid> ObjectAsync(HttpClient client, string type, string title, Dictionary<string, string> fields)
    {
        var response = await client.PostAsJsonAsync("/api/objects", new ObjectSaveRequest(type, new ObjectData { Title = title, Fields = fields }, null, _memberPerson), Ct);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<ObjectDto>(Ct))!.Id;
    }

    private static async Task<TemplateDto> UploadTemplateAsync(HttpClient client, byte[] content, string fileName, bool household = true)
    {
        var response = await UploadAsync(client, $"/api/templates?kind=file&household={(household ? "true" : "false")}", content, fileName);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TemplateDto>(Ct))!;
    }

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, string path, byte[] content, string fileName)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", fileName);
        return await client.PostAsync(new Uri(path, UriKind.Relative), form, Ct);
    }

    private static async Task<string?> ApiError(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(Ct)).TryGetProperty("title", out var title) ? title.GetString() : null;

    /// <summary>Word-Datei mit je einem Absatz; auf Wunsch den ersten Platzhalter auf zwei Läufe verteilt wie Word es tut.</summary>
    internal static byte[] Docx(IReadOnlyList<string> paragraphs, bool splitFirst = false)
    {
        using var stream = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(stream, DocumentFormat.OpenXml.WordprocessingDocumentType.Template))
        {
            var main = doc.AddMainDocumentPart();
            var body = new W.Body();
            for (var i = 0; i < paragraphs.Count; i++)
            {
                var text = paragraphs[i];
                if (i == 0 && splitFirst && text.Length > 4)
                {
                    body.Append(new W.Paragraph(new W.Run(new W.Text(text[..4])), new W.Run(new W.RunProperties(new W.Bold()), new W.Text(text[4..]))));
                }
                else
                {
                    body.Append(new W.Paragraph(new W.Run(new W.Text(text) { Space = DocumentFormat.OpenXml.SpaceProcessingModeValues.Preserve })));
                }
            }

            main.Document = new W.Document(body);
        }

        return stream.ToArray();
    }

    /// <summary>Text aller Absätze, Absätze mit Zeilenvorschub, Zeilenumbrüche als |.</summary>
    internal static string WordText(byte[] docx)
    {
        using var doc = WordprocessingDocument.Open(new MemoryStream(docx), false);
        return string.Join("\n", doc.MainDocumentPart!.Document!.Body!.Elements<W.Paragraph>().Select(p =>
            string.Concat(p.Descendants().Select(e => e switch { W.Text t => t.Text, W.Break => "|", _ => string.Empty }))));
    }

    private static byte[] Odf(string mimeType, string bodyXml)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            Write(zip, "mimetype", mimeType, CompressionLevel.NoCompression);
            Write(zip, "META-INF/manifest.xml", $"""<?xml version="1.0" encoding="UTF-8"?><manifest:manifest xmlns:manifest="urn:oasis:names:tc:opendocument:xmlns:manifest:1.0" manifest:version="1.3"><manifest:file-entry manifest:full-path="/" manifest:media-type="{mimeType}"/><manifest:file-entry manifest:full-path="content.xml" manifest:media-type="text/xml"/></manifest:manifest>""");
            Write(zip, "content.xml", $"""<?xml version="1.0" encoding="UTF-8"?><office:document-content xmlns:office="urn:oasis:names:tc:opendocument:xmlns:office:1.0" xmlns:text="urn:oasis:names:tc:opendocument:xmlns:text:1.0" office:version="1.3"><office:body><office:text>{bodyXml}</office:text></office:body></office:document-content>""");
        }

        return stream.ToArray();
    }

    private static byte[] ZipWith(string entry)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            Write(zip, "[Content_Types].xml", "<Types/>");
            Write(zip, entry, "x");
        }

        return stream.ToArray();
    }

    private static void Write(ZipArchive zip, string name, string content, CompressionLevel level = CompressionLevel.Optimal)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name, level).Open());
        writer.Write(content);
    }
}
