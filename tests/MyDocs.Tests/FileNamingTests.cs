using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Documents;
using MyDocs.Shared.Admin;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;
using MyDocs.Shared.Search;

namespace MyDocs.Tests;

/// <summary>Dateinamen nach dem Format des Administrators (299) und schon vorhandene Dokumente (300).</summary>
public sealed class FileNamingTests(ServerFixture server) : IClassFixture<ServerFixture>, IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static int _counter;
    private HttpClient _admin = null!;
    private HttpClient _bea = null!;
    private HttpClient _carl = null!;
    private Guid _beaPerson;

    public async ValueTask InitializeAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        _admin = await TestAccounts.AdminAsync(server);
        _bea = await TestAccounts.CreateAsync(server, _admin, $"names-bea{n}@example.test", $"Bea {n}", HouseholdRoles.Member);
        _carl = await TestAccounts.CreateAsync(server, _admin, $"names-carl{n}@example.test", $"Carl {n}", HouseholdRoles.Member);
        _beaPerson = (await TestAccounts.MeAsync(_bea)).PersonId!.Value;
    }

    public async ValueTask DisposeAsync()
    {
        await SaveFormatsAsync(new FileNameSettingsDto());
        _admin.Dispose();
        _bea.Dispose();
        _carl.Dispose();
    }

    private async Task<HttpResponseMessage> SaveFormatsAsync(FileNameSettingsDto formats)
    {
        var settings = (await _admin.GetFromJsonAsync<AdminSettingsDto>("/api/admin/settings", Ct))!;
        return await _admin.PutAsJsonAsync("/api/admin/settings", settings with { FileNames = formats }, Ct);
    }

    private async Task<Guid> ObjectAsync(string title, bool isPrivate = false)
    {
        var data = new ObjectData { Title = title, Fields = new() { ["insuranceKind"] = "liability", ["insurer"] = "HUK" } };
        var response = await _bea.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("insurance", data, isPrivate ? _beaPerson : null, _beaPerson), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ObjectDto>(Ct))!.Id;
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string path, string content, string fileName)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(content));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "file", fileName);
        return await client.PostAsync(new Uri(path, UriKind.Relative), form, Ct);
    }

    private async Task<DocumentDto> UploadAsync(Guid objectId, string content, string fileName)
    {
        var response = await SendAsync(_bea, $"/api/objects/{objectId}/documents", content, fileName);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
    }

    private async Task<DocumentDto> UpdateAsync(Guid id, string title, DateOnly? date, string? kind = null)
    {
        var response = await _bea.PutAsJsonAsync($"/api/documents/{id}", new DocumentUpdateRequest(title, date, null) { Kind = kind }, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
    }

    private async Task<string?> DownloadNameAsync(Guid id, string query = "")
    {
        using var response = await _bea.GetAsync(new Uri($"/api/documents/{id}/content?download=true{query}", UriKind.Relative), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return response.Content.Headers.ContentDisposition!.FileNameStar;
    }

    [Fact]
    public async Task NamesFollowTitleDateAndTheOpenedEntry()
    {
        var flat = await ObjectAsync("Wohnung Müller");
        var contents = await ObjectAsync("Hausrat");
        var uploaded = await UploadAsync(flat, "Namen eins", "Scan_0815.PDF");
        Assert.EndsWith(".pdf", uploaded.Current.FileName, StringComparison.Ordinal);
        Assert.StartsWith("Scan 0815 - 20", uploaded.Current.FileName, StringComparison.Ordinal);
        Assert.Equal("Scan_0815.PDF", uploaded.Current.OriginalName);

        var document = await UpdateAsync(uploaded.Id, "Police", new DateOnly(2026, 3, 9));
        Assert.Equal("Police - 2026-03-09.pdf", document.Current.FileName);
        Assert.Equal("Scan_0815.PDF", document.Current.OriginalName);
        Assert.Equal("Wohnung Müller - Police - 2026-03-09.pdf", document.Current.DownloadName);

        var linked = await _bea.PutAsJsonAsync($"/api/documents/{document.Id}/objects", new DocumentObjectsRequest([flat, contents]), Ct);
        Assert.Equal(HttpStatusCode.OK, linked.StatusCode);
        // Der geöffnete Eintrag, ohne Angabe oder mit einem fremden der alphabetisch erste.
        Assert.Equal("Wohnung Müller - Police - 2026-03-09.pdf", await DownloadNameAsync(document.Id, $"&entry={flat}"));
        Assert.Equal("Hausrat - Police - 2026-03-09.pdf", await DownloadNameAsync(document.Id, $"&entry={contents}"));
        Assert.Equal("Hausrat - Police - 2026-03-09.pdf", await DownloadNameAsync(document.Id));
        Assert.Equal("Hausrat - Police - 2026-03-09.pdf", await DownloadNameAsync(document.Id, $"&entry={await ObjectAsync("Anderes")}"));
        var list = await _bea.GetFromJsonAsync<List<DocumentDto>>($"/api/objects/{flat}/documents", Ct);
        Assert.Equal("Wohnung Müller - Police - 2026-03-09.pdf", list!.Single().Current.DownloadName);

        // Ältere Versionen tragen ihre Nummer.
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(_bea, $"/api/documents/{document.Id}/versions", "Namen zwei", "neu.pdf")).StatusCode);
        Assert.Equal("Hausrat - Police - 2026-03-09 (Version 1).pdf", await DownloadNameAsync(document.Id, "&version=1"));
        Assert.Equal("Hausrat - Police - 2026-03-09.pdf", await DownloadNameAsync(document.Id, "&version=2"));

        // Der Name vom Hochladen bleibt suchbar.
        var hits = await _bea.GetFromJsonAsync<List<SearchHitDto>>("/api/search?q=Scan_0815", Ct);
        Assert.Contains(hits!, h => h.Id == document.Id);
    }

    /// <summary>Einen privaten Eintrag, den die Person nicht sieht, verrät auch der Dateiname nicht.</summary>
    [Fact]
    public async Task HiddenEntriesStayOutOfTheName()
    {
        var shared = await ObjectAsync("Gemeinsam");
        var secret = await ObjectAsync("Geheim", isPrivate: true);
        var document = await UploadAsync(secret, "Geheimer Inhalt", "geheim.pdf");
        Assert.Equal(HttpStatusCode.OK, (await _bea.PutAsJsonAsync($"/api/documents/{document.Id}/objects", new DocumentObjectsRequest([secret, shared]), Ct)).StatusCode);

        using var response = await _carl.GetAsync(new Uri($"/api/documents/{document.Id}/content?download=true&entry={secret}", UriKind.Relative), Ct);

        Assert.StartsWith("Gemeinsam - geheim - ", response.Content.Headers.ContentDisposition!.FileNameStar, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANewFormatRenamesEverything()
    {
        var entry = await ObjectAsync("Kfz");
        var document = await UploadAsync(entry, "Umbenennen", "RE-4711.pdf");
        document = await UpdateAsync(document.Id, "Beitrag", new DateOnly(2026, 1, 2), "invoice");
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(_bea, $"/api/documents/{document.Id}/versions", "Umbenennen 2", "RE-4712.pdf")).StatusCode);

        var saved = await SaveFormatsAsync(new FileNameSettingsDto { Stored = " {Datum:TT.MM.JJ} {Titel:GROSS} {Dokumentart} {Nummer} {Originalname} ", Download = "{Bereich}_{Objektart}_{Objekt}_{Datum:JJJJ}" });

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal("{Datum:TT.MM.JJ} {Titel:GROSS} {Dokumentart} {Nummer} {Originalname}", (await saved.Content.ReadFromJsonAsync<AdminSettingsDto>(Ct))!.FileNames.Stored);
        document = (await _bea.GetFromJsonAsync<DocumentDto>($"/api/documents/{document.Id}", Ct))!;
        Assert.Equal([$"02.01.26 BEITRAG Rechnung {document.Number} RE-4712.pdf", $"02.01.26 BEITRAG Rechnung {document.Number} RE-4711.pdf"], document.Versions.Select(v => v.FileName));
        Assert.Matches("^.+_Versicherung_Kfz_2026\\.pdf$", document.Current.DownloadName);

        // Auch ein neues Dokument trägt gleich seine Nummer.
        var next = await UploadAsync(entry, "Umbenennen 3", "ganz_neu.pdf");
        Assert.Contains($" {next.Number} ganz_neu.pdf", next.Current.FileName, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{Objekt} {Titel}", FileNameSettingsDto.DefaultDownload, "fileNames.stored", FileNameErrors.EntryNotAllowed)]
    [InlineData(FileNameSettingsDto.DefaultStored, "{Titel", "fileNames.download", FileNameErrors.Syntax)]
    public async Task WrongFormatsAreRejected(string stored, string download, string field, string code)
    {
        var response = await SaveFormatsAsync(new FileNameSettingsDto { Stored = stored, Download = download });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadAsStringAsync(Ct);
        Assert.Contains(field, problem, StringComparison.Ordinal);
        Assert.Contains(code, problem, StringComparison.Ordinal);
    }

    /// <summary>Erster Start nach dem Update: Dort steht noch der Name vom Hochladen, und kein Format ist vermerkt.</summary>
    [Fact]
    public async Task TheFirstStartRenamesExistingDocuments()
    {
        var document = await UploadAsync(await ObjectAsync("Altbestand"), "Altbestand", "alt_1.pdf");
        using var scope = server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MyDocsDbContext>();
        await db.DocumentVersions.Where(v => v.DocumentId == document.Id).ExecuteUpdateAsync(s => s.SetProperty(v => v.FileName, "alt_1.pdf"), Ct);
        await db.SystemSettings.Where(s => s.Key == "documents:file-names").ExecuteDeleteAsync(Ct);

        await FileNaming.RenameAllAsync(server.Services, Ct);

        var version = await db.DocumentVersions.AsNoTracking().SingleAsync(v => v.DocumentId == document.Id, Ct);
        Assert.StartsWith("alt 1 - ", version.FileName, StringComparison.Ordinal);
        Assert.Equal("alt_1.pdf", version.OriginalName);
        Assert.Equal(0, await FileNaming.RenameAllAsync(db, DateTimeOffset.UtcNow, Ct));
    }

    [Fact]
    public async Task UploadsAskWhenTheFileIsAlreadyThere()
    {
        var entry = await ObjectAsync("Doppelt");
        var first = await UploadAsync(entry, "Doppelter Inhalt", "Rechnung_100%.pdf");
        var path = $"/api/objects/{entry}/documents";

        var same = await DuplicatesAsync(await SendAsync(_bea, path + "?check=true", "Doppelter Inhalt", "ganz anders.pdf"));
        Assert.Equal((first.Id, true, entry, "Rechnung_100%.pdf"), (same.Id, same.SameContent, same.Entry!.Id, same.OriginalName));
        var named = await DuplicatesAsync(await SendAsync(_bea, "/api/inbox?check=true", "Neuer Inhalt", "rechnung_100%.PDF"));
        Assert.Equal((first.Id, false, true), (named.Id, named.SameContent, named.CanAddVersion));
        // % und _ sind hier gewöhnliche Zeichen.
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(_bea, path + "?check=true", "Dritter Inhalt", "RechnungX100 und mehr.pdf")).StatusCode);

        // Abgelehntes hinterlässt nichts, ohne Prüfung geht es trotzdem.
        Assert.Equal(2, (await _bea.GetFromJsonAsync<List<DocumentDto>>(path, Ct))!.Count);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(_bea, path, "Doppelter Inhalt", "ganz anders.pdf")).StatusCode);
        using var content = await _bea.GetAsync(new Uri($"/api/documents/{first.Id}/content", UriKind.Relative), Ct);
        Assert.Equal("Doppelter Inhalt", await content.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task TheInboxMarksDuplicatesOnlyForThoseWhoSeeThem()
    {
        var secret = await ObjectAsync("Privates", isPrivate: true);
        var first = await UploadAsync(secret, "Privater Inhalt", "privat.pdf");

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(_bea, "/api/inbox", "Privater Inhalt", "scan.pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(_carl, "/api/inbox?check=true", "Privater Inhalt", "privat.pdf")).StatusCode);

        var mine = (await _bea.GetFromJsonAsync<List<InboxItemDto>>("/api/inbox", Ct))!.Single();
        Assert.Equal((first.Id, true), (mine.Duplicates.Single().Id, mine.Duplicates.Single().SameContent));
        Assert.Empty((await _carl.GetFromJsonAsync<List<InboxItemDto>>("/api/inbox", Ct))!.Single().Duplicates);

        // Im Papierkorb zählt nicht mehr.
        Assert.Equal(HttpStatusCode.NoContent, (await _bea.DeleteAsync(new Uri($"/api/documents/{first.Id}", UriKind.Relative), Ct)).StatusCode);
        Assert.Empty((await _bea.GetFromJsonAsync<List<InboxItemDto>>("/api/inbox", Ct))!.Single().Duplicates);
    }

    private static async Task<DuplicateDto> DuplicatesAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<Problem>(Ct))!;
        Assert.Equal(DocumentErrors.Duplicate, problem.Title);
        return Assert.Single(problem.Duplicates);
    }

    private sealed record Problem(string Title, List<DuplicateDto> Duplicates);
}
