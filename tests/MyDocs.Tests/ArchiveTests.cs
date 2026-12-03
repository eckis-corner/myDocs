using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;
using MyDocs.Shared.Templates;

namespace MyDocs.Tests;

/// <summary>Archiv und Papierkorb der Listen (259): von Hand, von selbst über die Einträge, mit Rechten und Filtern.</summary>
public sealed class ArchiveTests(ServerFixture server) : IClassFixture<ServerFixture>, IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static int _counter;
    private HttpClient _admin = null!;
    private HttpClient _member = null!;
    private Guid _adminPerson;

    public async ValueTask InitializeAsync()
    {
        _admin = await TestAccounts.AdminAsync(server);
        var n = Interlocked.Increment(ref _counter);
        _member = await TestAccounts.CreateAsync(server, _admin, $"archive-bea{n}@example.test", $"Bea {n}", HouseholdRoles.Member);
        _adminPerson = (await TestAccounts.MeAsync(_admin)).PersonId!.Value;
    }

    public ValueTask DisposeAsync()
    {
        _admin.Dispose();
        _member.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task<ObjectDto> ObjectAsync(Guid? owner = null)
    {
        var data = new ObjectData { Title = "Haftpflicht", Fields = new() { ["insuranceKind"] = "liability", ["insurer"] = "HUK" } };
        var response = await _admin.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("insurance", data, owner, _adminPerson), Ct);
        return (await response.Content.ReadFromJsonAsync<ObjectDto>(Ct))!;
    }

    private async Task<DocumentDto> UploadAsync(Guid objectId, string name)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Guid.NewGuid().ToByteArray());
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "file", name + ".pdf");
        var response = await _admin.PostAsync(new Uri($"/api/objects/{objectId}/documents", UriKind.Relative), form, Ct);
        return (await response.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
    }

    private static async Task<List<ShelfDocumentDto>> ShelfAsync(HttpClient client, string query) =>
        (await client.GetFromJsonAsync<List<ShelfDocumentDto>>($"/api/documents/shelf?{query}", Ct))!;

    private Task<HttpResponseMessage> ArchiveAsync(Guid id, bool archived) =>
        _admin.PutAsJsonAsync($"/api/documents/{id}/archive", new DocumentArchiveRequest(archived), Ct);

    private async Task<ObjectDto> StateAsync(ObjectDto item, string state)
    {
        var response = await _admin.PostAsJsonAsync($"/api/objects/{item.Id}/lifecycle", new LifecycleChangeRequest(state, new DateOnly(2026, 1, 31), null, item.Version), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ObjectDto>(Ct))!;
    }

    [Fact]
    public async Task DocumentsAreArchivedAndTakenBackByHand()
    {
        var item = await ObjectAsync();
        var document = await UploadAsync(item.Id, "Alte Police");
        var other = await UploadAsync(item.Id, "Neue Police");

        Assert.Equal(HttpStatusCode.OK, (await ArchiveAsync(document.Id, true)).StatusCode);

        var shelf = Assert.Single(await ShelfAsync(_member, $"view=archive&objectId={item.Id}"));
        Assert.Equal((document.Id, true, true), (shelf.Id, shelf.ArchivedManually, shelf.CanEdit));
        var list = (await _admin.GetFromJsonAsync<List<DocumentDto>>($"/api/objects/{item.Id}/documents", Ct))!;
        Assert.True(list.Single(d => d.Id == document.Id).Archived);
        Assert.False(list.Single(d => d.Id == other.Id).Archived);
        Assert.Contains(await ShelfAsync(_admin, $"view=archive&area={MyDocsCatalog.Lookup("insurance")!.Area}&q=alte+pol"), d => d.Id == document.Id);
        Assert.Empty(await ShelfAsync(_admin, $"view=archive&objectId={item.Id}&q=Neue"));

        Assert.Equal(HttpStatusCode.OK, (await ArchiveAsync(document.Id, false)).StatusCode);
        Assert.Empty(await ShelfAsync(_admin, $"view=archive&objectId={item.Id}"));
    }

    [Fact]
    public async Task DocumentsFollowTheirEntriesIntoTheArchiveAndBack()
    {
        var item = await ObjectAsync();
        var running = await ObjectAsync();
        var document = await UploadAsync(item.Id, "Vertrag");
        var shared = await UploadAsync(item.Id, "Gemeinsam");
        await _admin.PutAsJsonAsync($"/api/documents/{shared.Id}/objects", new DocumentObjectsRequest([item.Id, running.Id]), Ct);

        var ended = await StateAsync(item, LifecycleStates.Ended);

        // Nur was an keinem laufenden Eintrag mehr hängt; von Hand lässt es sich nicht zurückholen.
        var shelf = Assert.Single(await ShelfAsync(_admin, $"view=archive&objectId={item.Id}"));
        Assert.Equal((document.Id, false), (shelf.Id, shelf.ArchivedManually));
        Assert.Contains(DocumentErrors.ArchivedByEntry, await (await ArchiveAsync(document.Id, false)).Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.True((await _admin.GetFromJsonAsync<DocumentDto>($"/api/documents/{document.Id}", Ct))!.Archived);

        await StateAsync(ended, LifecycleStates.Active);
        Assert.Empty(await ShelfAsync(_admin, $"view=archive&objectId={item.Id}"));
    }

    [Fact]
    public async Task TheTrashShowsDeletedDocumentsUntilTheyAreRestored()
    {
        var item = await ObjectAsync();
        var document = await UploadAsync(item.Id, "Weg damit");
        await _admin.PutAsJsonAsync($"/api/documents/{document.Id}", new DocumentUpdateRequest("Weg damit", null, null) { TaxYear = 2024, TaxCategory = TaxCategories.Other }, Ct);
        await _admin.DeleteAsync(new Uri($"/api/documents/{document.Id}", UriKind.Relative), Ct);

        Assert.NotNull(Assert.Single(await ShelfAsync(_admin, $"view=trash&objectId={item.Id}")).DeletedAt);
        Assert.Contains(await ShelfAsync(_admin, "view=trash&taxYear=2024"), d => d.Id == document.Id);
        Assert.DoesNotContain(await ShelfAsync(_admin, "view=trash&taxYear=2023"), d => d.Id == document.Id);
        Assert.Empty(await ShelfAsync(_admin, $"view=archive&objectId={item.Id}"));

        await _admin.PostAsync(new Uri($"/api/documents/{document.Id}/restore", UriKind.Relative), null, Ct);
        Assert.DoesNotContain(await ShelfAsync(_admin, "view=trash"), d => d.Id == document.Id);
    }

    [Fact]
    public async Task PrivateDocumentsStayPrivateInArchiveAndTrash()
    {
        var item = await ObjectAsync(_adminPerson);
        var archived = await UploadAsync(item.Id, "Privat archiviert");
        var deleted = await UploadAsync(item.Id, "Privat gelöscht");
        await ArchiveAsync(archived.Id, true);
        await _admin.DeleteAsync(new Uri($"/api/documents/{deleted.Id}", UriKind.Relative), Ct);

        Assert.DoesNotContain(await ShelfAsync(_member, "view=archive"), d => d.Id == archived.Id);
        Assert.DoesNotContain(await ShelfAsync(_member, "view=trash"), d => d.Id == deleted.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await _member.PutAsJsonAsync($"/api/documents/{archived.Id}/archive", new DocumentArchiveRequest(false), Ct)).StatusCode);
    }

    [Fact]
    public async Task DeletedTemplatesComeBack()
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent("Hallo"u8.ToArray()), "file", "Notiz.txt" } };
        var response = await _admin.PostAsync(new Uri($"/api/templates?kind={TemplateKinds.File}&household=true", UriKind.Relative), form, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var template = (await response.Content.ReadFromJsonAsync<TemplateDto>(Ct))!;
        await _admin.DeleteAsync(new Uri($"/api/templates/{template.Id}", UriKind.Relative), Ct);

        Assert.Contains((await _admin.GetFromJsonAsync<List<TemplateDto>>("/api/templates?deleted=true", Ct))!, t => t.Id == template.Id);
        Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsync(new Uri($"/api/templates/{template.Id}/restore", UriKind.Relative), null, Ct)).StatusCode);
        Assert.Contains((await _admin.GetFromJsonAsync<List<TemplateDto>>("/api/templates", Ct))!, t => t.Id == template.Id);
    }
}
