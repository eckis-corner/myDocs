using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.Server.Api;
using MyDocs.Server.Data;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;

namespace MyDocs.Tests;

/// <summary>Bearbeiten in Office und LibreOffice über WebDAV (17, 252).</summary>
public sealed class WebDavTests(ServerFixture server) : IClassFixture<ServerFixture>, IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static int _counter;
    private HttpClient _admin = null!;
    private HttpClient _bea = null!;
    private HttpClient _carl = null!;
    private HttpClient _office = null!;
    private Guid _object;

    public async ValueTask InitializeAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        _admin = await TestAccounts.AdminAsync(server);
        _bea = await TestAccounts.CreateAsync(server, _admin, $"dav-bea{n}@example.test", $"Bea {n}", HouseholdRoles.Member);
        _carl = await TestAccounts.CreateAsync(server, _admin, $"dav-carl{n}@example.test", $"Carl {n}", HouseholdRoles.Member);
        var person = (await TestAccounts.MeAsync(_bea)).PersonId!.Value;
        var data = new ObjectData { Title = "Mietvertrag " + n, Fields = new() { ["insuranceKind"] = "liability", ["insurer"] = "HUK" } };
        var created = await _bea.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("insurance", data, null, person), Ct);
        _object = (await created.Content.ReadFromJsonAsync<ObjectDto>(Ct))!.Id;
        // Office meldet sich nicht an: kein Cookie, kein CSRF-Header.
        _office = server.CreateClient();
    }

    public ValueTask DisposeAsync()
    {
        _admin.Dispose();
        _bea.Dispose();
        _carl.Dispose();
        _office.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task OfficeSavesATemplateAsANewVersion()
    {
        var bytes = MyDocs.Server.Infrastructure.Templates.BuiltInTemplates.BlankDocx();
        using var form = new MultipartFormDataContent { { new ByteArrayContent(bytes), "file", "Brief.dotx" } };
        var uploaded = await _bea.PostAsync(new Uri("/api/templates?kind=file&household=false", UriKind.Relative), form, Ct);
        var template = (await uploaded.Content.ReadFromJsonAsync<MyDocs.Shared.Templates.TemplateDto>(Ct))!;
        Assert.Equal(HttpStatusCode.NotFound, (await _carl.PostAsync(new Uri($"/api/templates/{template.Id}/webdav", UriKind.Relative), null, Ct)).StatusCode);

        var started = await _bea.PostAsync(new Uri($"/api/templates/{template.Id}/webdav", UriKind.Relative), null, Ct);
        var file = new Uri((await started.Content.ReadFromJsonAsync<WebDavLinkDto>(Ct))!.Url).AbsolutePath;
        Assert.Equal(HttpStatusCode.MultiStatus, (await SendAsync("PROPFIND", file, depth: "0")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync("LOCK", file, body: "<x/>")).StatusCode);
        Assert.Equal(bytes, await (await SendAsync("GET", file)).Content.ReadAsByteArrayAsync(Ct));

        Assert.Equal(HttpStatusCode.NoContent, await PutAsync(MyDocs.Server.Infrastructure.Templates.BuiltInTemplates.BlankXlsx()));
        Assert.Equal(2, (await _bea.GetFromJsonAsync<MyDocs.Shared.Templates.TemplateDto>($"/api/templates/{template.Id}", Ct))!.Version);

        // Makros bleiben draußen (189), auch über Office.
        using var zip = new MemoryStream();
        using (var archive = new System.IO.Compression.ZipArchive(zip, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            archive.CreateEntry("word/vbaProject.bin");
        }

        Assert.Equal(HttpStatusCode.Forbidden, await PutAsync(zip.ToArray()));
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync("UNLOCK", file)).StatusCode);

        async Task<HttpStatusCode> PutAsync(byte[] content)
        {
            using var response = await _office.PutAsync(new Uri(file, UriKind.Relative), new ByteArrayContent(content), Ct);
            return response.StatusCode;
        }
    }

    [Fact]
    public async Task OfficeOpensLocksSavesAndClosesADocument()
    {
        var document = await UploadAsync("Fassung 1", "Brief.docx");
        var link = await StartAsync(_bea, document);
        // Der Name wie beim Herunterladen: Eintrag, Titel, Datum.
        Assert.Matches("^Mietvertrag .+ - Brief - \\d{4}-\\d{2}-\\d{2}\\.docx$", link.FileName);
        Assert.EndsWith("/" + Uri.EscapeDataString(link.FileName), link.Url, StringComparison.Ordinal);
        Assert.StartsWith("ms-word:ofe|u|", WebDavApps.OfficeLink(link), StringComparison.Ordinal);
        Assert.StartsWith("vnd.libreoffice.command:ofe|u|", WebDavApps.LibreOfficeLink(link), StringComparison.Ordinal);
        var file = new Uri(link.Url).AbsolutePath;
        var folder = file[..(file.LastIndexOf('/') + 1)];

        Assert.Equal(HttpStatusCode.OK, (await SendAsync("OPTIONS", "/")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync("OPTIONS", "/dav")).StatusCode);
        var options = await SendAsync("OPTIONS", file);
        Assert.Equal(HttpStatusCode.OK, options.StatusCode);
        Assert.Contains("2", options.Headers.GetValues("DAV").Single(), StringComparison.Ordinal);

        var listing = await SendAsync("PROPFIND", folder, depth: "1");
        Assert.Equal(HttpStatusCode.MultiStatus, listing.StatusCode);
        var xml = await listing.Content.ReadAsStringAsync(Ct);
        Assert.Contains("<D:collection", xml, StringComparison.Ordinal);
        Assert.Contains(link.FileName, xml, StringComparison.Ordinal);
        Assert.Contains("<D:getcontentlength>9</D:getcontentlength>", xml, StringComparison.Ordinal);

        Assert.Equal("Fassung 1", await (await SendAsync("GET", file)).Content.ReadAsStringAsync(Ct));
        var locked = await SendAsync("LOCK", file, body: "<?xml version=\"1.0\"?><D:lockinfo xmlns:D=\"DAV:\"><D:lockscope><D:exclusive/></D:lockscope><D:locktype><D:write/></D:locktype></D:lockinfo>");
        Assert.Equal(HttpStatusCode.OK, locked.StatusCode);
        Assert.StartsWith("<opaquelocktoken:", locked.Headers.GetValues("Lock-Token").Single(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.MultiStatus, (await SendAsync("PROPPATCH", file,
            body: "<?xml version=\"1.0\"?><D:propertyupdate xmlns:D=\"DAV:\" xmlns:Z=\"urn:schemas-microsoft-com:\"><D:set><D:prop><Z:Win32LastModifiedTime>x</Z:Win32LastModifiedTime></D:prop></D:set></D:propertyupdate>")).StatusCode);

        // Andere sehen „in Bearbeitung“ und können weder hochladen noch selbst über WebDAV öffnen.
        var dto = await _carl.GetFromJsonAsync<DocumentDto>($"/api/documents/{document}", Ct);
        Assert.NotNull(dto!.LockedByName);
        Assert.Equal(HttpStatusCode.Conflict, (await _carl.PostAsync(new Uri($"/api/documents/{document}/webdav", UriKind.Relative), null, Ct)).StatusCode);

        // Ein neuer Titel benennt das Dokument um, nicht die offene Adresse.
        Assert.Equal(HttpStatusCode.OK, (await _bea.PutAsJsonAsync($"/api/documents/{document}", new DocumentUpdateRequest("Schreiben", null, null), Ct)).StatusCode);
        // Speichern überschreibt den Entwurf (310), unverändert nochmal: nichts.
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync("PUT", file, body: "Fassung 2")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync("PUT", file, body: "Fassung 2")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync("PUT", file, body: "Fassung 3")).StatusCode);
        Assert.Equal("Fassung 3", await (await SendAsync("GET", file)).Content.ReadAsStringAsync(Ct));
        dto = await _bea.GetFromJsonAsync<DocumentDto>($"/api/documents/{document}", Ct);
        Assert.Equal((1, 2), (Assert.Single(dto!.Versions).Number, dto.Current.Revision));
        Assert.StartsWith("Schreiben - ", dto.Current.FileName, StringComparison.Ordinal);
        Assert.Equal("Brief.docx", dto.Current.OriginalName);

        // Nur das eine Dokument: Hilfsdateien, Löschen und Verschieben gibt es nicht.
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync("GET", folder + "desktop.ini")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync("PUT", folder + "~$Brief.docx", body: "x")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync("DELETE", file)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync("MOVE", file)).StatusCode);

        // Schließen hebt die Sperre auf; der Link bleibt bis zum Ablauf.
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync("UNLOCK", file)).StatusCode);
        dto = await _bea.GetFromJsonAsync<DocumentDto>($"/api/documents/{document}", Ct);
        Assert.Null(dto!.LockedByName);

        using var scope = server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MyDocsDbContext>();
        Assert.True(await db.AuditLog.AnyAsync(a => a.Action == AuditActions.DocumentSaved && a.DocumentId == document && a.Details!.EndsWith("(WebDAV)"), Ct));
        Assert.True(await db.AuditLog.AnyAsync(a => a.Action == AuditActions.DocumentCheckedOut && a.DocumentId == document && a.Details == "WebDAV", Ct));
        // Der Schlüssel steht nur als Hash in der Datenbank.
        var token = file.Split('/')[2];
        Assert.False(await db.WebDavSessions.AnyAsync(s => s.TokenHash == token, Ct));
    }

    [Fact]
    public async Task ReleasingTheLockOrWaitingADayEndsTheLink()
    {
        var document = await UploadAsync("Tabelle", "Liste.xlsx");
        var file = new Uri((await StartAsync(_bea, document)).Url).AbsolutePath;
        Assert.Equal(HttpStatusCode.OK, (await SendAsync("GET", file)).StatusCode);

        // Aufheben im Browser beendet den Link sofort.
        Assert.Equal(HttpStatusCode.NoContent, (await _bea.DeleteAsync(new Uri($"/api/documents/{document}/checkout", UriKind.Relative), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync("GET", file)).StatusCode);

        // Ein neuer Link gilt 24 Stunden ab der letzten Anfrage.
        file = new Uri((await StartAsync(_bea, document)).Url).AbsolutePath;
        server.Clock.Advance(TimeSpan.FromHours(20));
        Assert.Equal(HttpStatusCode.MultiStatus, (await SendAsync("PROPFIND", file, depth: "0")).StatusCode);
        server.Clock.Advance(TimeSpan.FromHours(20));
        Assert.Equal(HttpStatusCode.OK, (await SendAsync("GET", file)).StatusCode);
        server.Clock.Advance(TimeSpan.FromHours(25));
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync("GET", file)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync("GET", "/dav/unbekannt/Liste.xlsx")).StatusCode);
    }

    [Fact]
    public async Task ASaveAfterSomeoneElseChangedTheDocumentBecomesAConflict()
    {
        var document = await UploadAsync("Original", "Plan.docx");
        var file = new Uri((await StartAsync(_bea, document)).Url).AbsolutePath;

        // Der Administrator hebt die Sperre auf, Carl lädt eine neue Version hoch.
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync(new Uri($"/api/documents/{document}/checkout", UriKind.Relative), Ct)).StatusCode);
        file = new Uri((await StartAsync(_bea, document)).Url).AbsolutePath;
        using (var scope = server.Services.CreateScope())
        {
            // Sperre abgelaufen, ohne dass der Link endet: so kann Carl dazwischen hochladen.
            var db = scope.ServiceProvider.GetRequiredService<MyDocsDbContext>();
            var row = await db.Documents.SingleAsync(d => d.Id == document, Ct);
            row.LockExpiresAt = server.Clock.GetUtcNow().AddMinutes(-1);
            await db.SaveChangesAsync(Ct);
        }

        using (var form = new MultipartFormDataContent())
        {
            form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("Carl war schneller")), "file", "Plan.docx");
            Assert.Equal(HttpStatusCode.OK, (await _carl.PostAsync(new Uri($"/api/documents/{document}/versions", UriKind.Relative), form, Ct)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync("PUT", file, body: "Beas Fassung")).StatusCode);
        var list = (await _bea.GetFromJsonAsync<List<DocumentDto>>($"/api/objects/{_object}/documents", Ct))!;
        var original = list.Single(d => d.Id == document);
        Assert.Equal((1, 1), (original.Current.Number, original.Current.Revision));
        var conflict = list.Single(d => d.Title.StartsWith("Plan (Konflikt", StringComparison.Ordinal));
        Assert.True(conflict.LockedByMe);
        // Weitere Speicherungen gehen ins Konfliktdokument.
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync("PUT", file, body: "Beas zweite Fassung")).StatusCode);
        Assert.Equal(1, (await _bea.GetFromJsonAsync<DocumentDto>($"/api/documents/{conflict.Id}", Ct))!.Current.Revision);
    }

    [Fact]
    public async Task OnlyOfficeFilesAndEditableDocumentsGetALink()
    {
        var pdf = await UploadAsync("%PDF-1.7 nur lesen", "Scan.pdf", "application/pdf");
        var response = await _bea.PostAsync(new Uri($"/api/documents/{pdf}/webdav", UriKind.Relative), null, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(DocumentErrors.WebDavType, await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);

        Assert.Equal("/dav/…/Brief.docx", WebDavEndpoints.MaskPath("/dav/geheimerSchluessel/Brief.docx"));
        Assert.Equal("/dav/…", WebDavEndpoints.MaskPath("/dav/geheimerSchluessel"));
        Assert.Equal("/api/info", WebDavEndpoints.MaskPath("/api/info"));
    }

    private async Task<Guid> UploadAsync(string content, string fileName, string type = "application/octet-stream")
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(content));
        file.Headers.ContentType = new MediaTypeHeaderValue(type);
        form.Add(file, "file", fileName);
        var response = await _bea.PostAsync(new Uri($"/api/objects/{_object}/documents", UriKind.Relative), form, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DocumentDto>(Ct))!.Id;
    }

    private static async Task<WebDavLinkDto> StartAsync(HttpClient client, Guid document)
    {
        var response = await client.PostAsync(new Uri($"/api/documents/{document}/webdav", UriKind.Relative), null, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<WebDavLinkDto>(Ct))!;
    }

    private async Task<HttpResponseMessage> SendAsync(string method, string path, string? body = null, string? depth = null)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(path, UriKind.Relative));
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, body.StartsWith("<?xml", StringComparison.Ordinal) ? "application/xml" : "application/octet-stream");
        }

        if (depth is not null)
        {
            request.Headers.Add("Depth", depth);
        }

        var response = await _office.SendAsync(request, Ct);
        await response.Content.LoadIntoBufferAsync(Ct);
        return response;
    }
}
