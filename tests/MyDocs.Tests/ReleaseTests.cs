using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.Server.Data;
using MyDocs.Shared;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.MyLife;
using MyDocs.Shared.Objects;
using MyDocs.Shared.Templates;

namespace MyDocs.Tests;

/// <summary>Freigabe (310): Status, neue Fassung, Zurücknehmen, Verwerfen, und was in welchem Zustand noch geht.</summary>
public sealed class ReleaseTests(ServerFixture server) : IClassFixture<ServerFixture>, IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static int _counter;
    private HttpClient _bea = null!;
    private HttpClient _carl = null!;
    private Guid _person;
    private Guid _object;

    public async ValueTask InitializeAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        using var admin = await TestAccounts.AdminAsync(server);
        _bea = await TestAccounts.CreateAsync(server, admin, $"rel-bea{n}@example.test", $"Bea {n}", HouseholdRoles.Member);
        _carl = await TestAccounts.CreateAsync(server, admin, $"rel-carl{n}@example.test", $"Carl {n}", HouseholdRoles.Member);
        _person = (await TestAccounts.MeAsync(_bea)).PersonId!.Value;
        _object = await ObjectAsync(null);
    }

    public ValueTask DisposeAsync()
    {
        _bea.Dispose();
        _carl.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task<Guid> ObjectAsync(Guid? owner)
    {
        var data = new ObjectData { Title = "Haftpflicht", Fields = new() { ["insuranceKind"] = "liability", ["insurer"] = "HUK" } };
        var response = await _bea.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("insurance", data, owner, _person), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ObjectDto>(Ct))!.Id;
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string path, string text, string fileName)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(text));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", fileName);
        return await client.PostAsync(new Uri(path, UriKind.Relative), form, Ct);
    }

    private async Task<DocumentDto> UploadAsync(string text, string fileName, Guid? objectId = null) =>
        await DtoAsync(await SendAsync(_bea, $"/api/objects/{objectId ?? _object}/documents", text, fileName));

    private static async Task<DocumentDto> DtoAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
    }

    private static Task<HttpResponseMessage> StepAsync(HttpClient client, Guid id, string step, string? note = null) =>
        step == "release"
            ? client.PostAsJsonAsync($"/api/documents/{id}/release", new ReleaseRequest(note), Ct)
            : client.PostAsync(new Uri($"/api/documents/{id}/{step}", UriKind.Relative), null, Ct);

    private static async Task RefusedAsync(string code, HttpStatusCode status, Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.Equal((status, true), (response.StatusCode, (await response.Content.ReadAsStringAsync(Ct)).Contains($"\"{code}\"", StringComparison.Ordinal)));
    }

    private Task<string> ContentAsync(Guid id, int? version = null) =>
        _bea.GetStringAsync($"/api/documents/{id}/content?download=true{(version is null ? null : $"&version={version}")}", Ct);

    [Fact]
    public async Task ADocumentGoesFromDraftToReleasedToANewFassungAndBack()
    {
        var document = await UploadAsync("eins", "Liste.xlsx");
        Assert.Equal((ReleaseStates.Draft, false), (document.Status, document.IsReleased));
        await RefusedAsync(DocumentErrors.NotReleased, HttpStatusCode.Conflict, StepAsync(_bea, document.Id, "release/withdraw"));
        await RefusedAsync(DocumentErrors.NotReleased, HttpStatusCode.Conflict, StepAsync(_bea, document.Id, "draft"));
        await RefusedAsync(DocumentErrors.OnlyVersion, HttpStatusCode.Conflict, StepAsync(_bea, document.Id, "draft/discard"));

        // Im Entwurf überschreibt ein erneutes Hochladen den Stand.
        var saved = await DtoAsync(await SendAsync(_bea, $"/api/documents/{document.Id}/versions", "zwei", "Liste.xlsx"));
        Assert.Equal((1, "zwei"), (Assert.Single(saved.Versions).Number, await ContentAsync(document.Id)));

        var released = await DtoAsync(await StepAsync(_bea, document.Id, "release", "  Erste Ausgabe "));
        Assert.Equal((ReleaseStates.Released, "Erste Ausgabe"), (released.Status, released.Current.Note));
        Assert.NotNull(released.Current.ReleasedAt);
        Assert.StartsWith("Bea", released.Current.ReleasedByName, StringComparison.Ordinal);
        await RefusedAsync(DocumentErrors.Released, HttpStatusCode.Conflict, StepAsync(_bea, document.Id, "release"));
        await RefusedAsync(DocumentErrors.Released, HttpStatusCode.Conflict, StepAsync(_bea, document.Id, "draft/discard"));

        // Zurücknehmen macht dieselbe Fassung wieder zum Entwurf.
        var withdrawn = await DtoAsync(await StepAsync(_bea, document.Id, "release/withdraw"));
        Assert.Equal((ReleaseStates.Draft, 1), (withdrawn.Status, Assert.Single(withdrawn.Versions).Number));
        Assert.Null(withdrawn.Current.ReleasedAt);
        await DtoAsync(await StepAsync(_bea, document.Id, "release", "Erste Ausgabe"));

        // Die neue Fassung beginnt mit demselben Inhalt und lässt die freigegebene in Ruhe.
        var draft = await DtoAsync(await StepAsync(_bea, document.Id, "draft"));
        Assert.Equal([(2, ReleaseStates.Draft), (1, ReleaseStates.Released)], draft.Versions.Select(v => (v.Number, v.Status!)));
        await DtoAsync(await SendAsync(_bea, $"/api/documents/{document.Id}/versions", "drei", "Liste.xlsx"));
        Assert.Equal(("drei", "zwei"), (await ContentAsync(document.Id), await ContentAsync(document.Id, 1)));

        var back = await DtoAsync(await StepAsync(_bea, document.Id, "draft/discard"));
        Assert.Equal((1, ReleaseStates.Released), (Assert.Single(back.Versions).Number, back.Status));
        Assert.Equal("zwei", await ContentAsync(document.Id));

        using var scope = server.Services.CreateScope();
        var actions = await scope.ServiceProvider.GetRequiredService<MyDocsDbContext>().AuditLog.Where(a => a.DocumentId == document.Id).Select(a => a.Action).ToListAsync(Ct);
        Assert.Equal(2, actions.Count(a => a == AuditActions.DocumentReleased));
        Assert.Contains(AuditActions.DocumentReleaseWithdrawn, actions);
        Assert.Contains(AuditActions.DocumentDraftCreated, actions);
        Assert.Contains(AuditActions.DocumentDraftDiscarded, actions);
    }

    [Fact]
    public async Task ReleasedDocumentsAreReadOnlyEverywhere()
    {
        var text = await UploadAsync("eins", "Notiz.txt");
        var office = await UploadAsync("eins", "Liste.xlsx");
        // Solange Word die Datei offen hat, geht keine Freigabe; ist die Sperre weg, hilft der alte Link nicht mehr.
        var link = (await (await _bea.PostAsync(new Uri($"/api/documents/{office.Id}/webdav", UriKind.Relative), null, Ct)).Content.ReadFromJsonAsync<WebDavLinkDto>(Ct))!;
        await RefusedAsync(DocumentErrors.Locked, HttpStatusCode.Conflict, StepAsync(_bea, office.Id, "release"));
        Assert.Equal(HttpStatusCode.NoContent, (await _bea.DeleteAsync($"/api/documents/{office.Id}/checkout", Ct)).StatusCode);
        await DtoAsync(await StepAsync(_bea, text.Id, "release"));
        await DtoAsync(await StepAsync(_bea, office.Id, "release"));

        await RefusedAsync(DocumentErrors.Released, HttpStatusCode.Conflict, _bea.PostAsync($"/api/documents/{text.Id}/editor", null, Ct));
        await RefusedAsync(ChapterErrors.NotLocked, HttpStatusCode.Conflict, _bea.PutAsJsonAsync($"/api/documents/{text.Id}/text", new TextSaveRequest("neu", 1), Ct));
        await RefusedAsync(DocumentErrors.Released, HttpStatusCode.Conflict, _bea.PostAsync($"/api/documents/{office.Id}/webdav", null, Ct));
        await RefusedAsync(DocumentErrors.Released, HttpStatusCode.Conflict,
            _bea.PostAsync($"/api/documents/{office.Id}/checkout", null, Ct));
        using var word = server.CreateClient();
        using var put = await word.PutAsync(new Uri(new Uri(link.Url).AbsolutePath, UriKind.Relative), new ByteArrayContent("neu"u8.ToArray()), Ct);
        Assert.False(put.IsSuccessStatusCode);

        Assert.Equal(("eins", "eins"), (await ContentAsync(text.Id), await ContentAsync(office.Id)));
        Assert.Equal((1, 1), (Assert.Single((await _bea.GetFromJsonAsync<DocumentDto>($"/api/documents/{text.Id}", Ct))!.Versions).Number,
            Assert.Single((await _bea.GetFromJsonAsync<DocumentDto>($"/api/documents/{office.Id}", Ct))!.Versions).Number));
    }

    [Fact]
    public async Task OnlyThoseWhoMayEditChangeTheStatusAndNotWhileSomeoneElseWorksOnIt()
    {
        var secret = await UploadAsync("geheim", "Privat.txt", await ObjectAsync(_person));
        foreach (var step in new[] { "release", "release/withdraw", "draft", "draft/discard" })
        {
            await RefusedAsync(DocumentErrors.NotFound, HttpStatusCode.NotFound, StepAsync(_carl, secret.Id, step));
        }

        var shared = await UploadAsync("eins", "Notiz.txt");
        Assert.Equal(HttpStatusCode.OK, (await _bea.PostAsync($"/api/documents/{shared.Id}/editor", null, Ct)).StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, (await StepAsync(_carl, shared.Id, "release")).StatusCode);
        // Wer den Editor selbst offen hat, darf freigeben; die Sperre ist danach weg.
        Assert.Null((await DtoAsync(await StepAsync(_bea, shared.Id, "release"))).LockedByName);
    }

    [Fact]
    public async Task ScansAndPdfsHaveNoStatusAndKeepEveryVersion()
    {
        var scan = await UploadAsync("%PDF eins", "Rechnung.pdf");
        Assert.Null(scan.Status);
        await RefusedAsync(DocumentErrors.NoRelease, HttpStatusCode.BadRequest, StepAsync(_bea, scan.Id, "release"));
        Assert.Equal(2, (await DtoAsync(await SendAsync(_bea, $"/api/documents/{scan.Id}/versions", "%PDF zwei", "Rechnung.pdf"))).Versions.Count);
    }

    [Fact]
    public async Task TheNoteOfAReleaseAppearsInTheChangeLogOfAMarkdownDocument()
    {
        var templates = (await _bea.GetFromJsonAsync<List<TemplateDto>>("/api/templates", Ct))!;
        var id = (await DtoAsync(await _bea.PostAsJsonAsync("/api/documents/new",
            new NewDocumentRequest(templates.Single(t => t.BuiltInKey == "blank-md").Id, "Hausordnung") { ObjectId = _object }, Ct))).Id;
        await DtoAsync(await StepAsync(_bea, id, "release", "Beschlossen"));
        await DtoAsync(await StepAsync(_bea, id, "draft"));

        var open = (await _bea.GetFromJsonAsync<ChapterDocumentDto>($"/api/documents/{id}/chapters", Ct))!;
        Assert.Equal([(1, "Beschlossen"), (2, null)], open.Front.History.Select(h => (h.Number, h.Note)));

        await DtoAsync(await StepAsync(_bea, id, "draft/discard"));
        open = (await _bea.GetFromJsonAsync<ChapterDocumentDto>($"/api/documents/{id}/chapters", Ct))!;
        Assert.Equal((1, ReleaseStates.Released, "Beschlossen"), (open.BaseVersion, open.Status, Assert.Single(open.Front.History).Note));
    }

    [Fact]
    public async Task MyLifeGetsTheLastReleasedFassungOnly()
    {
        var entry = await ObjectAsync(_person);
        var document = await UploadAsync("freigegeben", "Vollmacht.txt", entry);
        Assert.Equal(HttpStatusCode.NoContent, (await _bea.PutAsJsonAsync($"/api/documents/{document.Id}/mylife", new MyLifeFlagRequest(true), Ct)).StatusCode);
        var connected = await _bea.PostAsync(new Uri("/api/account/mylife", UriKind.Relative), null, Ct);
        var token = (await connected.Content.ReadFromJsonAsync<MyLifeConnectResult>(Ct))!.Token;
        using var bridge = server.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        bridge.DefaultRequestHeaders.Add(ApiHeaders.Csrf, ApiHeaders.CsrfValue);
        bridge.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        Assert.Empty(await DocumentsAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await bridge.GetAsync(new Uri($"/api/mylife/documents/{document.Id}/content", UriKind.Relative), Ct)).StatusCode);

        await DtoAsync(await StepAsync(_bea, document.Id, "release"));
        var hash = Assert.Single(await DocumentsAsync()).Hash;
        await DtoAsync(await StepAsync(_bea, document.Id, "draft"));
        await DtoAsync(await SendAsync(_bea, $"/api/documents/{document.Id}/versions", "in Arbeit", "Vollmacht.txt"));

        Assert.Equal(hash, Assert.Single(await DocumentsAsync()).Hash);
        Assert.Equal("freigegeben", await bridge.GetStringAsync($"/api/mylife/documents/{document.Id}/content", Ct));

        async Task<IReadOnlyList<BridgeDocument>> DocumentsAsync() =>
            (await bridge.GetFromJsonAsync<BridgeExport>("/api/mylife/export", Ct))!.Objects.Single(o => o.Id == entry).Documents;
    }
}
