using System.Net;
using System.Net.Http.Json;
using System.Text;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;
using MyDocs.Shared.Search;

namespace MyDocs.Tests;

/// <summary>Dokumentarten in der Verwaltung (253): Name, Frist, aktiv, eigene Arten.</summary>
public sealed class DocumentKindTests(ServerFixture server) : IClassFixture<ServerFixture>, IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static int _counter;
    private HttpClient _admin = null!;
    private HttpClient _bea = null!;
    private Guid _beaPerson;

    public async ValueTask InitializeAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        _admin = await TestAccounts.AdminAsync(server);
        _bea = await TestAccounts.CreateAsync(server, _admin, $"kinds-bea{n}@example.test", $"Bea {n}", HouseholdRoles.Member);
        _beaPerson = (await TestAccounts.MeAsync(_bea)).PersonId!.Value;
    }

    public ValueTask DisposeAsync()
    {
        _admin.Dispose();
        _bea.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task<ObjectDto> EntryAsync(string title)
    {
        var response = await _bea.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("insurance", new ObjectData { Title = title, Fields = new() { ["insuranceKind"] = "liability", ["insurer"] = "HUK" } },
            _beaPerson, _beaPerson), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ObjectDto>(Ct))!;
    }

    private async Task<DocumentDto> UploadAsync(Guid objectId, string title)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF " + Guid.NewGuid())), "file", $"{title}.pdf");
        var response = await _bea.PostAsync(new Uri($"/api/objects/{objectId}/documents", UriKind.Relative), form, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
    }

    private Task<HttpResponseMessage> SetKindAsync(DocumentDto document, string? kind, DateOnly date) =>
        _bea.PutAsJsonAsync($"/api/documents/{document.Id}", new DocumentUpdateRequest(document.Title, date, null) { Kind = kind }, Ct);

    private async Task<DocumentDto> GetAsync(Guid id) => (await _bea.GetFromJsonAsync<DocumentDto>($"/api/documents/{id}", Ct))!;

    private async Task<List<DocumentKindDto>> AdminKindsAsync() => (await _admin.GetFromJsonAsync<List<DocumentKindDto>>("/api/admin/document-kinds", Ct))!;

    private async Task<DocumentKindDto> SaveAsync(string key, DocumentKindRequest request)
    {
        var response = await _admin.PutAsJsonAsync($"/api/admin/document-kinds/{key}", request, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DocumentKindDto>(Ct))!;
    }

    private static async Task<string?> ProblemAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(Ct)).GetProperty("title").GetString();

    [Fact]
    public async Task OnlyAdminsManageAndEveryoneReadsTheList()
    {
        var kinds = (await _bea.GetFromJsonAsync<List<DocumentKindDto>>("/api/document-kinds", Ct))!;
        Assert.Equal(DocumentKinds.BuiltIn.Order(), kinds.Where(k => k.BuiltIn).Select(k => k.Key).Order());
        Assert.Equal(HttpStatusCode.Forbidden, (await _bea.GetAsync(new Uri("/api/admin/document-kinds", UriKind.Relative), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _bea.PutAsJsonAsync("/api/admin/document-kinds/letter", new DocumentKindRequest(null, false, null, 0), Ct)).StatusCode);

        var invoice = (await AdminKindsAsync()).Single(k => k.Key == "invoice");
        Assert.Equal(RetentionBasis.EndOfYear, invoice.Basis);
        Assert.Equal(2, invoice.Years);
        Assert.False(invoice.Customized);
    }

    [Fact]
    public async Task ShorterRetentionAppliesBackwardsAndSaysHowManyBecomeDue()
    {
        var entry = await EntryAsync("Hausrat");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var old = await UploadAsync(entry.Id, "Brief alt");
        Assert.Equal(HttpStatusCode.OK, (await SetKindAsync(old, "statement", today.AddYears(-4))).StatusCode);
        var kept = await UploadAsync(entry.Id, "Brief behalten");
        Assert.Equal(HttpStatusCode.OK, (await SetKindAsync(kept, "statement", today.AddYears(-4))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _bea.PutAsJsonAsync($"/api/documents/{kept.Id}/retention", new RetentionRequest(null, true), Ct)).StatusCode);

        // Kontoauszug: 10 Jahre ab Jahresende → 2 Jahre ab Dokumentdatum. Die Frist von Hand bleibt.
        var request = new DocumentKindRequest(null, true, RetentionBasis.DocumentDate, 2);
        var impact = await (await _admin.PostAsJsonAsync("/api/admin/document-kinds/statement/impact", request, Ct)).Content.ReadFromJsonAsync<DocumentKindImpactDto>(Ct);
        Assert.Equal(1, impact!.DueNow);
        var saved = await SaveAsync("statement", request);
        Assert.True(saved.Customized);
        Assert.Equal(2, saved.Documents);

        Assert.Equal(today.AddYears(-2), (await GetAsync(old.Id)).RetainUntil);
        Assert.Equal(RetentionRules.Forever, (await GetAsync(kept.Id)).RetainUntil);
        Assert.Contains((await _bea.GetFromJsonAsync<List<CleanupItemDto>>("/api/cleanup", Ct))!, c => c.Id == old.Id && c.Basis == RetentionBasis.DocumentDate && c.Years == 2);

        // Zurücksetzen stellt den Grundbestand wieder her.
        Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsync(new Uri("/api/admin/document-kinds/statement/reset", UriKind.Relative), null, Ct)).StatusCode);
        Assert.False((await AdminKindsAsync()).Single(k => k.Key == "statement").Customized);
        Assert.Equal(new DateOnly(today.Year - 4 + 10, 12, 31), (await GetAsync(old.Id)).RetainUntil);
        Assert.Equal(HttpStatusCode.BadRequest, (await _admin.PutAsJsonAsync("/api/admin/document-kinds/statement", new DocumentKindRequest(null, true, RetentionBasis.DocumentDate, 31), Ct)).StatusCode);
    }

    [Fact]
    public async Task DeactivatedKindsStayOnTheirDocumentsButAreNotAssignedAnew()
    {
        var entry = await EntryAsync("Kfz");
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        var first = await UploadAsync(entry.Id, "Gutachten");
        Assert.Equal(HttpStatusCode.OK, (await SetKindAsync(first, "manual", date)).StatusCode);

        await SaveAsync("manual", new DocumentKindRequest(null, false, RetentionBasis.ObjectEnd, 0));
        try
        {
            // Bleibt am Dokument, auch beim erneuten Speichern; ein anderes Dokument bekommt sie nicht.
            Assert.Equal(HttpStatusCode.OK, (await SetKindAsync(first, "manual", date)).StatusCode);
            var second = await UploadAsync(entry.Id, "Anleitung");
            var refused = await SetKindAsync(second, "manual", date);
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(DocumentErrors.InvalidKind, await ProblemAsync(refused));

            // Im Suchfilter bleibt sie, solange Dokumente sie haben.
            var listed = (await _bea.GetFromJsonAsync<List<DocumentKindDto>>("/api/document-kinds", Ct))!.Single(k => k.Key == "manual");
            Assert.False(listed.Active);
            Assert.True(listed.Documents > 0);
        }
        finally
        {
            Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsync(new Uri("/api/admin/document-kinds/manual/reset", UriKind.Relative), null, Ct)).StatusCode);
        }
    }

    [Fact]
    public async Task OwnKindsAreNamedSearchableRenamedAndDeletedWhenUnused()
    {
        var n = Interlocked.Increment(ref _counter);
        var taken = await _admin.PostAsJsonAsync("/api/admin/document-kinds", new DocumentKindRequest("Rechnung", true, null, 0), Ct);
        Assert.Equal(DocumentKindErrors.NameTaken, await ProblemAsync(taken));
        Assert.Equal(DocumentKindErrors.NameTaken, await ProblemAsync(await _admin.PostAsJsonAsync("/api/admin/document-kinds", new DocumentKindRequest("invoice", true, null, 0), Ct)));
        Assert.Equal(DocumentKindErrors.NameRequired, await ProblemAsync(await _admin.PostAsJsonAsync("/api/admin/document-kinds", new DocumentKindRequest(" ", true, null, 0), Ct)));

        var created = await _admin.PostAsJsonAsync("/api/admin/document-kinds", new DocumentKindRequest($"Mahnungszettel{n}", true, RetentionBasis.DocumentDate, 1), Ct);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var kind = (await created.Content.ReadFromJsonAsync<DocumentKindDto>(Ct))!;
        Assert.StartsWith(DocumentKinds.CustomPrefix, kind.Key, StringComparison.Ordinal);
        Assert.False(kind.BuiltIn);

        var entry = await EntryAsync("Strom");
        var document = await UploadAsync(entry.Id, "Schreiben");
        var date = new DateOnly(2024, 5, 1);
        Assert.Equal(HttpStatusCode.OK, (await SetKindAsync(document, kind.Key, date)).StatusCode);
        Assert.Equal(new DateOnly(2025, 5, 1), (await GetAsync(document.Id)).RetainUntil);
        Assert.Contains(await SearchAsync($"Mahnungszettel{n}"), h => h.Id == document.Id);

        // Umbenennen: Der Suchtext folgt dem neuen Namen.
        await SaveAsync(kind.Key, new DocumentKindRequest($"Zahlungserinnerung{n}", true, RetentionBasis.DocumentDate, 1));
        Assert.Contains(await SearchAsync($"Zahlungserinnerung{n}"), h => h.Id == document.Id);
        Assert.DoesNotContain(await SearchAsync($"Mahnungszettel{n}"), h => h.Id == document.Id);

        // In Gebrauch: nicht löschbar; eingebaute nie.
        var inUse = await _admin.DeleteAsync(new Uri($"/api/admin/document-kinds/{kind.Key}", UriKind.Relative), Ct);
        Assert.Equal(DocumentKindErrors.InUse, await ProblemAsync(inUse));
        Assert.Equal(DocumentKindErrors.BuiltIn, await ProblemAsync(await _admin.DeleteAsync(new Uri("/api/admin/document-kinds/letter", UriKind.Relative), Ct)));

        Assert.Equal(HttpStatusCode.OK, (await SetKindAsync(document, null, date)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync(new Uri($"/api/admin/document-kinds/{kind.Key}", UriKind.Relative), Ct)).StatusCode);
        Assert.DoesNotContain(await AdminKindsAsync(), k => k.Key == kind.Key);
    }

    [Fact]
    public async Task RenamingABuiltInKindReplacesBothTranslationsInTheSearch()
    {
        var entry = await EntryAsync("Arzt");
        var document = await UploadAsync(entry.Id, "Laborwerte");
        Assert.Equal(HttpStatusCode.OK, (await SetKindAsync(document, "medicalReport", DateOnly.FromDateTime(DateTime.UtcNow))).StatusCode);
        Assert.Contains(await SearchAsync("Arztbrief"), h => h.Id == document.Id);

        await SaveAsync("medicalReport", new DocumentKindRequest("Laborbefundbogen", true, RetentionBasis.Forever, 0));
        try
        {
            Assert.Contains(await SearchAsync("Laborbefundbogen"), h => h.Id == document.Id);
            Assert.DoesNotContain(await SearchAsync("Arztbrief"), h => h.Id == document.Id);
        }
        finally
        {
            Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsync(new Uri("/api/admin/document-kinds/medicalReport/reset", UriKind.Relative), null, Ct)).StatusCode);
        }

        Assert.Contains(await SearchAsync("Arztbrief"), h => h.Id == document.Id);
    }

    private async Task<List<SearchHitDto>> SearchAsync(string query) =>
        (await _bea.GetFromJsonAsync<List<SearchHitDto>>($"/api/search?q={Uri.EscapeDataString(query)}", Ct))!;
}
