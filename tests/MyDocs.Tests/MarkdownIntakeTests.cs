using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.Server.Infrastructure.Processing;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;
using MyDocs.Shared.Templates;

namespace MyDocs.Tests;

/// <summary>Jede .md wird ein Kapiteldokument (M7.5, 204), Mitgeltende Dokumente (196).</summary>
public sealed class MarkdownIntakeTests(ServerFixture server) : IClassFixture<ServerFixture>, IAsyncLifetime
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
        _member = await TestAccounts.CreateAsync(server, _admin, $"md-bea{n}@example.test", $"Bea {n}", HouseholdRoles.Member);
        _memberPerson = (await TestAccounts.MeAsync(_member)).PersonId!.Value;
    }

    public ValueTask DisposeAsync()
    {
        _admin.Dispose();
        _member.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task AnUploadedMarkdownFileBecomesAChapterDocumentAndKeepsTheOriginal()
    {
        var png = Convert.ToBase64String(PngOneByOne());
        var markdown = $"---\nauthor: jemand\n---\n# Reiseplanung\n\nVorab <b>wichtig</b>.\n\n## Anreise\n\nZug.\n\n![Karte](karte.png)\n\n![Logo](https://example.com/logo.png)\n\n![Skizze](data:image/png;base64,{png})\n\n## Unterkunft\n\nHotel.\n";
        var objectId = await ObjectAsync("Urlaub");
        var document = await UploadAsync(objectId, Encoding.UTF8.GetBytes(markdown), "reise.md");
        Assert.Equal(EditModes.Chapters, document.EditMode);

        var read = (await _member.GetFromJsonAsync<ChapterDocumentDto>($"/api/documents/{document.Id}/chapters", Ct))!;
        Assert.Equal("Reiseplanung", read.Title);
        Assert.Equal(["Einleitung", "Anreise", "Unterkunft"], read.Chapters.Select(c => c.Title));
        Assert.Contains("front-matter", read.Warnings);
        Assert.Contains("html", read.Warnings);
        Assert.Contains("image-relative", read.Warnings);
        Assert.Contains("image-external", read.Warnings);
        Assert.Contains("Vorab wichtig.", read.Chapters[0].Body, StringComparison.Ordinal);

        // PDF schon für Version 1, mit dem eingebetteten Bild (Standard-Layoutvorlage)
        await server.Services.GetRequiredService<ProcessingService>().RunOnceAsync(Ct);
        var pdf = await _member.GetStringAsync($"/api/documents/{document.Id}/preview", Ct);
        Assert.Contains("Reiseplanung", pdf, StringComparison.Ordinal);
        Assert.Contains("Abbildung 1: Skizze", pdf, StringComparison.Ordinal);

        // Im Editor wird das Bild eine Anlage; die Hinweise stehen dabei.
        await _member.PostAsync($"/api/documents/{document.Id}/editor", null, Ct);
        var draft = (await _member.GetFromJsonAsync<ChapterDocumentDto>($"/api/documents/{document.Id}/chapters", Ct))!;
        var attachment = Assert.Single(draft.Attachments);
        Assert.Contains($"anlage:{attachment.Id}", draft.Chapters[1].Body, StringComparison.Ordinal);
        Assert.Contains("html", draft.Warnings);

        // Freigeben und neue Fassung lassen die Datei von außen, wie sie ist; erst „Speichern“ schreibt das eigene Format.
        Assert.Equal(HttpStatusCode.OK, (await _member.PostAsJsonAsync($"/api/documents/{document.Id}/release", new ReleaseRequest("übernommen"), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _member.PostAsync($"/api/documents/{document.Id}/draft", null, Ct)).StatusCode);
        Assert.Equal(markdown, await _member.GetStringAsync($"/api/documents/{document.Id}/content?download=true", Ct));
        Assert.Equal(HttpStatusCode.OK, (await _member.PostAsync($"/api/documents/{document.Id}/editor", null, Ct)).StatusCode);
        await _member.GetFromJsonAsync<ChapterDocumentDto>($"/api/documents/{document.Id}/chapters", Ct);
        Assert.Equal(HttpStatusCode.OK, (await _member.PostAsJsonAsync($"/api/documents/{document.Id}/chapters/commit", new ChapterCommitRequest(null), Ct)).StatusCode);
        Assert.Equal(markdown, await _member.GetStringAsync($"/api/documents/{document.Id}/content?version=1&download=true", Ct));
        Assert.StartsWith("---\nmydocs: 1\n", await _member.GetStringAsync($"/api/documents/{document.Id}/content?download=true", Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task LinkedDocumentsAreListedAtTheEndOfThePdf()
    {
        var objectId = await ObjectAsync("Heizung");
        var contract = await UploadAsync(objectId, Encoding.UTF8.GetBytes("%PDF-1.7 Wartung"), "Wartungsvertrag.pdf");
        var templates = (await _member.GetFromJsonAsync<List<TemplateDto>>("/api/templates", Ct))!;
        var created = await _member.PostAsJsonAsync("/api/documents/new", new NewDocumentRequest(templates.Single(t => t.BuiltInKey == "blank-md").Id, "Heizungsdoku") { ObjectId = objectId }, Ct);
        var document = (await created.Content.ReadFromJsonAsync<DocumentDto>(Ct))!.Id;
        await _member.PostAsync($"/api/documents/{document}/editor", null, Ct);
        var draft = (await _member.GetFromJsonAsync<ChapterDocumentDto>($"/api/documents/{document}/chapters", Ct))!;
        await _member.PutAsJsonAsync($"/api/documents/{document}/chapters",
            new ChapterSaveRequest("Heizungsdoku", draft.Front, [new("wartung", "Wartung", 1, $"Siehe [[dokument:{contract.Id}|Vertrag]] und [[dokument:{Guid.NewGuid()}|Unbekannt]].")]), Ct);
        await _member.PostAsJsonAsync($"/api/documents/{document}/chapters/commit", new ChapterCommitRequest(null), Ct);

        var markdown = await _member.GetStringAsync($"/api/documents/{document}/content?download=true", Ct);
        Assert.Contains("mitgeltende:", markdown, StringComparison.Ordinal);
        Assert.Contains("titel: \"Wartungsvertrag\"", markdown, StringComparison.Ordinal);
        Assert.Contains("titel: \"Unbekannt\"", markdown, StringComparison.Ordinal);

        await server.Services.GetRequiredService<ProcessingService>().RunOnceAsync(Ct);
        var pdf = await _member.GetStringAsync($"/api/documents/{document}/preview", Ct);
        Assert.Contains("Mitgeltende Dokumente", pdf, StringComparison.Ordinal);
        Assert.Contains("Wartungsvertrag", pdf, StringComparison.Ordinal);
    }

    [Fact]
    public void MarkdownMailAttachmentsAreAccepted()
    {
        Assert.True(MyDocs.Server.Infrastructure.Inbox.MailAttachments.Accept("notizen.md", "# Titel\n"u8));
        Assert.False(MyDocs.Server.Infrastructure.Inbox.MailAttachments.Accept("notizen.md", new byte[] { 0x4D, 0x5A, 0x00, 0x01 }));
    }

    private async Task<Guid> ObjectAsync(string title)
    {
        var response = await _member.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("contact", new ObjectData { Title = title, Fields = new() { ["name"] = title } }, null, _memberPerson), Ct);
        return (await response.Content.ReadFromJsonAsync<ObjectDto>(Ct))!.Id;
    }

    private async Task<DocumentDto> UploadAsync(Guid objectId, byte[] content, string fileName)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", fileName);
        var response = await _member.PostAsync(new Uri($"/api/objects/{objectId}/documents", UriKind.Relative), form, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
    }

    /// <summary>Kleinstes gültiges PNG (1×1, weiß).</summary>
    private static byte[] PngOneByOne() => Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGP4//8/AAX+Av4N70a4AAAAAElFTkSuQmCC");
}
