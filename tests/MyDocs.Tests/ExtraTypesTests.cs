using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyCommon.Catalog;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Tasks;
using MyDocs.Shared;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.MyLife;
using MyDocs.Shared.Objects;
using MyDocs.Shared.Search;
using MyDocs.Shared.Tasks;

namespace MyDocs.Tests;

/// <summary>
/// Zusatztypen nur für myDocs (7, 176–179): Anschaffungen und Rechnungen (Bereich 15), Gesundheit (Bereich 16). Sie gehen
/// nie nach myLife, erinnern vor dem Ende der Garantie und halten die Kaufbelege, solange man den Gegenstand hat.
/// </summary>
public sealed class ExtraTypesTests(ServerFixture server) : IClassFixture<ServerFixture>, IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static int _counter;
    private HttpClient _admin = null!;
    private HttpClient _bea = null!;
    private Guid _beaPerson;

    private DateOnly Today => DateOnly.FromDateTime(server.Clock.GetUtcNow().UtcDateTime);

    public async ValueTask InitializeAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        _admin = await TestAccounts.AdminAsync(server);
        _bea = await TestAccounts.CreateAsync(server, _admin, $"extra-bea{n}@example.test", $"Bea {n}", HouseholdRoles.Member);
        _beaPerson = (await TestAccounts.MeAsync(_bea)).PersonId!.Value;
    }

    public ValueTask DisposeAsync()
    {
        _admin.Dispose();
        _bea.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task<ObjectDto> CreateAsync(string type, string title, Dictionary<string, string> fields, DateOnly? expires = null)
    {
        var data = new ObjectData { Title = title, Fields = fields, ExpiresOn = expires };
        var response = await _bea.PostAsJsonAsync("/api/objects", new ObjectSaveRequest(type, data, _beaPerson, _beaPerson), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ObjectDto>(Ct))!;
    }

    private async Task<DocumentDto> UploadAsync(Guid objectId, string kind, DateOnly date)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF " + Guid.NewGuid())), "file", "beleg.pdf");
        var response = await _bea.PostAsync(new Uri($"/api/objects/{objectId}/documents", UriKind.Relative), form, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var document = (await response.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
        Assert.Equal(HttpStatusCode.OK, (await _bea.PutAsJsonAsync($"/api/documents/{document.Id}", new DocumentUpdateRequest(document.Title, date, null) { Kind = kind }, Ct)).StatusCode);
        return (await _bea.GetFromJsonAsync<DocumentDto>($"/api/documents/{document.Id}", Ct))!;
    }

    private async Task<T> InDbAsync<T>(Func<MyDocsDbContext, Task<T>> query)
    {
        using var scope = server.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<MyDocsDbContext>());
    }

    [Fact]
    public void TheAreasComeBeforeTheStoragePlaces()
    {
        var numbers = MyDocsCatalog.Areas.Select(a => a.Number).ToList();
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 13, 15, 16, 17, 14], numbers);
        Assert.Equal(["purchase", "invoice"], MyDocsCatalog.TypesIn(15).Select(t => t.Key));
        Assert.Equal(["healthProvider", "medicalBill"], MyDocsCatalog.TypesIn(16).Select(t => t.Key));
        Assert.Equal(["techDevice", "network", "service"], MyDocsCatalog.TypesIn(17).Select(t => t.Key));
    }

    [Fact]
    public void TechDevicesAreCheckedYearlyAndRemindBeforeTheWarrantyEnds()
    {
        // 249: Gerät wie eine Anschaffung (Bestand, Garantie, Kaufbeleg), dazu die jährliche Prüfung; das Netz nur mit Prüfung.
        Assert.False(MyDocsCatalog.GoesToMyLife("techDevice"));
        Assert.False(MyDocsCatalog.GoesToMyLife("network"));
        Assert.Equal(LifecycleStates.Present, Lifecycle.InitialState("techDevice"));
        Assert.Null(Lifecycle.InitialState("network"));
        Assert.Equal((12, 12), (ReviewRules.DefaultIntervalMonths("techDevice"), ReviewRules.DefaultIntervalMonths("network")));

        var today = new DateOnly(2026, 12, 1);
        var tv = new ObjectData { ExpiresOn = new DateOnly(2028, 3, 1), Fields = new() { ["statutoryWarrantyUntil"] = "2027-03-01" } };
        Assert.Equal(new ReviewRules.Deadline("warranty-end", new DateOnly(2027, 3, 1), ReviewRules.WarrantyLeadDays), ReviewRules.DeadlineFor("techDevice", tv, today));
        Assert.Null(ReviewRules.DeadlineFor("network", tv, today));
        Assert.Equal(new RetentionRule("invoice", 2, RetentionBasis.ObjectEnd), RetentionRules.For("invoice", ["techDevice"]));
    }

    [Fact]
    public async Task AServiceKnowsItsServerAndKeepsItsDocumentsWhileItRuns()
    {
        // 305: selbst betriebener Service, aktiv → beendet → archiviert, jährliche Prüfung, nie nach myLife.
        Assert.False(MyDocsCatalog.GoesToMyLife("service"));
        Assert.Equal(12, ReviewRules.DefaultIntervalMonths("service"));
        Assert.Equal([LifecycleStates.Ended], Lifecycle.NextStates("service", LifecycleStates.Active));
        Assert.Contains(LifecycleStates.Active, Lifecycle.NextStates("service", LifecycleStates.Ended));
        Assert.All("installation configuration update whitePaper".Split(' '), k => Assert.Equal(new RetentionRule(k, 0, RetentionBasis.ObjectEnd), RetentionRules.For(k)));

        var nas = await CreateAsync("techDevice", "Server Plex", new() { ["techDeviceKind"] = "server" });
        var plex = await CreateAsync("service", "Plex", new()
        {
            ["server"] = nas.Id.ToString(), ["ports"] = "32400", ["installKind"] = "dockerCompose", ["accessKind"] = "reverseProxy",
            ["serviceAddress"] = "plex.zebra.example", ["initialLogin"] = "Claim-Token",
        });
        Assert.Equal(LifecycleStates.Active, plex.LifecycleState);
        var hits = (await _bea.GetFromJsonAsync<List<SearchHitDto>>("/api/search?q=plex.zebra.example", Ct))!;
        Assert.Contains(hits, h => h.Id == plex.Id);
    }

    [Fact]
    public async Task ATechDeviceIsFoundByItsAddressAndStaysInItsArea()
    {
        var network = await CreateAsync("network", "Heimnetz", new() { ["networkKind"] = "home", ["subnet"] = "10.9.8.0/24" });
        var nas = await CreateAsync("techDevice", "NAS", new()
        {
            ["techDeviceKind"] = "server", ["makeModel"] = "Synology DS920+", ["connectionKind"] = "lan", ["network"] = network.Id.ToString(),
            ["ipAddress"] = "10.9.8.77", ["installedSoftware"] = "Paperless-Zebra (Docker)",
        });
        Assert.Equal(LifecycleStates.Present, nas.LifecycleState);
        Assert.Equal(12, nas.Review!.IntervalMonths);
        Assert.Contains((await _bea.GetFromJsonAsync<List<ObjectSummaryDto>>("/api/objects?area=17", Ct))!, o => o.Id == nas.Id);

        var hits = (await _bea.GetFromJsonAsync<List<SearchHitDto>>($"/api/search?q={Uri.EscapeDataString("Paperless-Zebra")}", Ct))!;
        Assert.Contains(hits, h => h.Id == nas.Id);

        // Die Art ist Pflicht.
        var invalid = await _bea.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("techDevice", new ObjectData { Title = "Gerät" }, _beaPerson, _beaPerson), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Contains("techDeviceKind", await invalid.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public void CorrespondenceAndEducationSitInSharedAreasAndStayInMyDocs()
    {
        // 236, 237: Korrespondenz bei den Urkunden, Schule / Ausbildung bei „Über mich“, jeweils hinter den gemeinsamen Typen.
        Assert.Equal("correspondence", MyDocsCatalog.TypesIn(6).Last().Key);
        Assert.Equal("education", MyDocsCatalog.TypesIn(0).Last().Key);
        Assert.False(MyDocsCatalog.GoesToMyLife("correspondence"));
        Assert.False(MyDocsCatalog.GoesToMyLife("education"));
        Assert.Null(Lifecycle.InitialState("education"));
    }

    [Fact]
    public void AMatterIsOpenUntilItIsDoneAndCanOpenAgain()
    {
        Assert.Equal(LifecycleStates.Open, Lifecycle.InitialState("correspondence"));
        Assert.Equal([LifecycleStates.Done], Lifecycle.NextStates("correspondence", LifecycleStates.Open));
        Assert.Equal([LifecycleStates.Archived, LifecycleStates.Open], Lifecycle.NextStates("correspondence", LifecycleStates.Done));
        Assert.True(Lifecycle.NeedsDate(LifecycleStates.Done));
        Assert.Contains(LifecycleStates.Done, LifecycleStates.Inactive);
        Assert.DoesNotContain(LifecycleStates.Open, LifecycleStates.Inactive);
    }

    [Fact]
    public async Task ACorrespondenceIsSuggestedByItsCaseNumberAndGetsDone()
    {
        var matter = await CreateAsync("correspondence", "Nebenkosten 2025", new() { ["caseNumber"] = "NK-2025/4711" });
        Assert.Equal(LifecycleStates.Open, matter.LifecycleState);
        Assert.Contains((await _bea.GetFromJsonAsync<List<ObjectSummaryDto>>("/api/objects?area=6", Ct))!, o => o.Id == matter.Id);

        var item = await InDbAsync(db => db.Objects.SingleAsync(o => o.Id == matter.Id, Ct));
        var suggestion = Assert.Single(MyDocs.Server.Infrastructure.Inbox.Suggestions.For("Unser Zeichen: NK 2025 4711, Ihre Nebenkostenabrechnung", [item]));
        Assert.Equal(["caseNumber"], suggestion.Fields);

        var done = await _bea.PostAsJsonAsync($"/api/objects/{matter.Id}/lifecycle", new LifecycleChangeRequest(LifecycleStates.Done, null, null, matter.Version), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, done.StatusCode);
        done = await _bea.PostAsJsonAsync($"/api/objects/{matter.Id}/lifecycle", new LifecycleChangeRequest(LifecycleStates.Done, Today, null, matter.Version), Ct);
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        var after = (await _bea.GetFromJsonAsync<ObjectDto>($"/api/objects/{matter.Id}", Ct))!;
        Assert.Equal((LifecycleStates.Done, (DateOnly?)Today), (after.LifecycleState, after.LifecycleDate));

        var school = await CreateAsync("education", "Lena – Gymnasium", new() { ["educationKind"] = "school", ["student"] = "Lena" });
        Assert.False(school.MyLife);
        Assert.Contains((await _bea.GetFromJsonAsync<List<ObjectSummaryDto>>("/api/objects?area=0", Ct))!, o => o.Id == school.Id);
        var missingKind = await _bea.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("education", new ObjectData { Title = "Kurs" }, _beaPerson, _beaPerson), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, missingKind.StatusCode);
    }

    [Fact]
    public void OnlyTheSharedTypesGoToMyLife()
    {
        Assert.False(MyDocsCatalog.GoesToMyLife("purchase"));
        Assert.False(MyDocsCatalog.GoesToMyLife("medicalBill"));
        Assert.True(MyDocsCatalog.GoesToMyLife("insurance"));
        Assert.False(MyDocsCatalog.GoesToMyLife("profile"));
        Assert.False(MyDocsCatalog.GoesToMyLife("unknown"));
        Assert.NotNull(MyDocsCatalog.Lookup("profile"));
        Assert.Null(MyDocsCatalog.Find("profile"));
        Assert.Null(ObjectCatalog.Find("purchase"));
        Assert.Equal(LifecycleStates.Present, Lifecycle.InitialState("purchase"));
        Assert.Null(Lifecycle.InitialState("medicalBill"));
    }

    [Fact]
    public void TheWarrantyDeadlineIsWhicheverEndComesNext()
    {
        var today = new DateOnly(2026, 11, 29);
        var both = new ObjectData { ExpiresOn = new DateOnly(2028, 3, 1), Fields = new() { ["statutoryWarrantyUntil"] = "2027-03-01" } };
        Assert.Equal(new ReviewRules.Deadline("warranty-end", new DateOnly(2027, 3, 1), ReviewRules.WarrantyLeadDays), ReviewRules.DeadlineFor("purchase", both, today));

        // Ist die Gewährleistung vorbei, zählt die Garantie.
        var statutoryOver = new ObjectData { ExpiresOn = new DateOnly(2028, 3, 1), Fields = new() { ["statutoryWarrantyUntil"] = "2026-01-01" } };
        Assert.Equal(new DateOnly(2028, 3, 1), ReviewRules.DeadlineFor("purchase", statutoryOver, today)!.Date);

        Assert.Null(ReviewRules.DeadlineFor("purchase", new ObjectData(), today));
        Assert.Null(ReviewRules.DeadlineFor("purchase", new ObjectData { ExpiresOn = new DateOnly(2025, 1, 1) }, today));
    }

    [Fact]
    public void InvoicesOnAPurchaseCountFromItsEnd()
    {
        Assert.Equal(new RetentionRule("invoice", 2, RetentionBasis.ObjectEnd), RetentionRules.For("invoice", ["purchase"]));
        Assert.Equal(new RetentionRule("receipt", 2, RetentionBasis.ObjectEnd), RetentionRules.For("receipt", ["insurance", "purchase"]));
        Assert.Equal(RetentionBasis.EndOfYear, RetentionRules.For("invoice", ["insurance"])!.Basis);
        Assert.Equal(RetentionBasis.Forever, RetentionRules.For("payslip", ["purchase"])!.Basis);
        Assert.Equal(RetentionBasis.Forever, RetentionRules.For("medicalReport", [])!.Basis);
        Assert.Null(RetentionRules.For("other", ["purchase"]));
        Assert.All(DocumentKinds.BuiltIn.Where(k => k != "other"), k => Assert.NotNull(RetentionRules.For(k)));
    }

    [Fact]
    public async Task APurchaseStaysInMyDocsEvenIfItsFlagWasSetBefore()
    {
        var washer = await CreateAsync("purchase", "Waschmaschine", new() { ["purchaseKind"] = "appliance", ["retailer"] = "Elektro Huber" });
        Assert.False(washer.MyLife);
        var refused = await _bea.PutAsJsonAsync($"/api/objects/{washer.Id}/mylife", new MyLifeFlagRequest(true), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains(MyLifeErrors.NotForMyLife, await refused.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NoContent, (await _bea.PutAsJsonAsync($"/api/objects/{washer.Id}/mylife", new MyLifeFlagRequest(false), Ct)).StatusCode);

        // Auch ein Schalter, der in der Datenbank an ist, bringt den Eintrag nicht in den Export.
        await InDbAsync(async db =>
        {
            await db.Objects.Where(o => o.Id == washer.Id).ExecuteUpdateAsync(s => s.SetProperty(o => o.MyLifeSync, true), Ct);
            return 0;
        });
        var policy = await CreateAsync("insurance", "Hausrat", new() { ["insuranceKind"] = "household", ["insurer"] = "HUK" });
        Assert.True(policy.MyLife);

        var connect = await _bea.PostAsync(new Uri("/api/account/mylife", UriKind.Relative), null, Ct);
        var token = (await connect.Content.ReadFromJsonAsync<MyLifeConnectResult>(Ct))!.Token;
        using var bridge = server.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        bridge.DefaultRequestHeaders.Add(ApiHeaders.Csrf, ApiHeaders.CsrfValue);
        bridge.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var export = (await bridge.GetFromJsonAsync<BridgeExport>("/api/mylife/export", Ct))!;
        Assert.Contains(export.Objects, o => o.Id == policy.Id);
        Assert.DoesNotContain(export.Objects, o => o.Id == washer.Id);
    }

    [Fact]
    public async Task TheAreaListAndTheSearchShowTheNewTypes()
    {
        var bill = await CreateAsync("medicalBill", "Zahnreinigung", new() { ["patient"] = "Bea", ["amount"] = "120.00", ["taxRelevant"] = "true", ["taxYear"] = "2026" });
        var list = (await _bea.GetFromJsonAsync<List<ObjectSummaryDto>>("/api/objects?area=16", Ct))!;
        Assert.Contains(list, o => o.Id == bill.Id);
        Assert.DoesNotContain((await _bea.GetFromJsonAsync<List<ObjectSummaryDto>>("/api/objects?area=15", Ct))!, o => o.Id == bill.Id);

        var shelf = await CreateAsync("purchase", "Regal", new() { ["purchaseKind"] = "furniture", ["retailer"] = "Kranich GmbH" });
        var hits = (await _bea.GetFromJsonAsync<List<SearchHitDto>>($"/api/search?q={Uri.EscapeDataString("Kranich")}", Ct))!;
        Assert.Contains(hits, h => h.Id == shelf.Id);
        // Auswahlwerte werden in der Sprache gefunden, nicht nur als Schlüssel.
        hits = (await _bea.GetFromJsonAsync<List<SearchHitDto>>($"/api/search?q={Uri.EscapeDataString("Möbel")}", Ct))!;
        Assert.Contains(hits, h => h.Id == shelf.Id);

        // Pflichtfelder gelten wie bei jedem Typ.
        var invalid = await _bea.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("invoice", new ObjectData { Title = "Rechnung", Fields = new() { ["invoiceKind"] = "craftsman" } }, _beaPerson, _beaPerson), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Contains("issuer", await invalid.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheWarrantyEndGivesATaskAndTheReceiptStaysUntilTheItemIsGone()
    {
        var ends = Today.AddDays(20);
        var fridge = await CreateAsync("purchase", "Kühlschrank", new()
        {
            ["purchaseKind"] = "appliance",
            ["purchaseDate"] = Today.AddYears(-2).AddDays(20).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        }, ends);
        Assert.Equal((ends, "warranty-end"), (fridge.Review!.DeadlineOn!.Value, fridge.Review.DeadlineKey));

        using (var scope = server.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ReviewEngine>().RunAsync(Ct);
        }

        var tasks = await InDbAsync(db => db.Tasks.Where(t => db.TaskObjects.Any(l => l.TaskId == t.Id && l.ObjectId == fridge.Id)).ToListAsync(Ct));
        var task = Assert.Single(tasks, t => t.Kind == TaskKinds.Deadline);
        Assert.Equal((ends, "warranty-end"), (task.DueOn!.Value, task.TitleKey));

        // Der Kaufbeleg ist Jahre alt, bleibt aber, solange der Kühlschrank da ist; danach noch 2 Jahre.
        var receipt = await UploadAsync(fridge.Id, "invoice", new DateOnly(2019, 5, 1));
        Assert.Null(receipt.RetainUntil);
        var gone = new DateOnly(2026, 6, 30);
        var current = (await _bea.GetFromJsonAsync<ObjectDto>($"/api/objects/{fridge.Id}", Ct))!;
        await new MyDocs.ApiClient.TaskClient(_bea).ChangeLifecycleAsync(fridge.Id, new LifecycleChangeRequest(LifecycleStates.Disposed, gone, null, current.Version), Ct);
        Assert.Equal(gone.AddYears(2), (await _bea.GetFromJsonAsync<DocumentDto>($"/api/documents/{receipt.Id}", Ct))!.RetainUntil);
    }
}
