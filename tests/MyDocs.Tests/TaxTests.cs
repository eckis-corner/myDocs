using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Tasks;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;
using MyDocs.Shared.Search;
using MyDocs.Shared.Tasks;

namespace MyDocs.Tests;

/// <summary>
/// Steuerlich relevante Dokumente (180): Steuerjahr und Steuerkategorie am Dokument, die Seite „Steuern“ über alle
/// Bereiche, der Eintrag „Steuerjahr“ mit Lebenszyklus und Fristen, Filter in der Suche.
/// </summary>
public sealed class TaxTests(ServerFixture server) : IClassFixture<ServerFixture>, IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static int _counter;
    private HttpClient _admin = null!;
    private HttpClient _bea = null!;
    private HttpClient _carl = null!;
    private Guid _beaPerson;
    private Guid _carlPerson;

    private DateOnly Today => DateOnly.FromDateTime(server.Clock.GetUtcNow().UtcDateTime);

    public async ValueTask InitializeAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        _admin = await TestAccounts.AdminAsync(server);
        _bea = await TestAccounts.CreateAsync(server, _admin, $"tax-bea{n}@example.test", $"Bea {n}", HouseholdRoles.Member);
        _carl = await TestAccounts.CreateAsync(server, _admin, $"tax-carl{n}@example.test", $"Carl {n}", HouseholdRoles.Member);
        _beaPerson = (await TestAccounts.MeAsync(_bea)).PersonId!.Value;
        _carlPerson = (await TestAccounts.MeAsync(_carl)).PersonId!.Value;
    }

    public ValueTask DisposeAsync()
    {
        _admin.Dispose();
        _bea.Dispose();
        _carl.Dispose();
        return ValueTask.CompletedTask;
    }

    private static async Task<ObjectDto> CreateAsync(HttpClient client, Guid person, string type, string title, Dictionary<string, string> fields)
    {
        var data = new ObjectData { Title = title, Fields = fields };
        var response = await client.PostAsJsonAsync("/api/objects", new ObjectSaveRequest(type, data, person, person), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ObjectDto>(Ct))!;
    }

    private static async Task<DocumentDto> UploadAsync(HttpClient client, Guid objectId, string fileName, string text = "")
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF " + text + Guid.NewGuid())), "file", fileName);
        var response = await client.PostAsync(new Uri($"/api/objects/{objectId}/documents", UriKind.Relative), form, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
    }

    private static Task<HttpResponseMessage> TagAsync(HttpClient client, DocumentDto document, int? year, string? category, string? kind = null, DateOnly? date = null) =>
        client.PutAsJsonAsync($"/api/documents/{document.Id}", new DocumentUpdateRequest(document.Title, date, null) { Kind = kind, TaxYear = year, TaxCategory = category }, Ct);

    private static async Task<TaxOverviewDto> OverviewAsync(HttpClient client, int year) =>
        (await client.GetFromJsonAsync<TaxOverviewDto>($"/api/taxes?year={year}", Ct))!;

    private static async Task<List<SearchHitDto>> SearchAsync(HttpClient client, string query) =>
        (await client.GetFromJsonAsync<List<SearchHitDto>>($"/api/search?{query}", Ct))!;

    [Fact]
    public async Task DocumentsKeepTheirTaxYearAndCategory()
    {
        var account = await CreateAsync(_bea, _beaPerson, "employment", "Arbeitgeber Nord", []);
        var document = await UploadAsync(_bea, account.Id, "lohnsteuer.pdf");

        Assert.Equal(HttpStatusCode.OK, (await TagAsync(_bea, document, 2025, TaxCategories.Employment)).StatusCode);

        var saved = (await _bea.GetFromJsonAsync<DocumentDto>($"/api/documents/{document.Id}", Ct))!;
        Assert.Equal((2025, TaxCategories.Employment), (saved.TaxYear, saved.TaxCategory));

        // Ausschalten entfernt beides.
        Assert.Equal(HttpStatusCode.OK, (await TagAsync(_bea, document, null, null)).StatusCode);
        saved = (await _bea.GetFromJsonAsync<DocumentDto>($"/api/documents/{document.Id}", Ct))!;
        Assert.Equal((null, null), (saved.TaxYear, saved.TaxCategory));
    }

    [Theory]
    [InlineData(1989, null, DocumentErrors.InvalidTaxYear)]
    [InlineData(null, TaxCategories.Health, DocumentErrors.InvalidTaxYear)]
    [InlineData(2025, "lottery", DocumentErrors.InvalidTaxCategory)]
    public async Task InvalidTaxDetailsAreRejected(int? year, string? category, string code)
    {
        var account = await CreateAsync(_bea, _beaPerson, "bankAccount", "Girokonto", new() { ["bank"] = "Bank" });
        var document = await UploadAsync(_bea, account.Id, "auszug.pdf");

        var response = await TagAsync(_bea, document, year, category);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(code, await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public void NextYearIsTheLatestValidTaxYear()
    {
        var today = new DateOnly(2026, 11, 29);
        Assert.True(TaxYears.IsValid(2027, today));
        Assert.False(TaxYears.IsValid(2028, today));
        Assert.Equal(2026, TaxYears.Suggest(new DateOnly(2026, 2, 1), today));
        Assert.Equal(2025, TaxYears.Suggest(null, today));
    }

    [Fact]
    public async Task TheTaxPageCollectsDocumentsFromAllAreasByCategory()
    {
        var job = await CreateAsync(_bea, _beaPerson, "employment", "Arbeitgeber Süd", []);
        var insurance = await CreateAsync(_bea, _beaPerson, "insurance", "Krankenversicherung", new() { ["insuranceKind"] = "health", ["insurer"] = "KV" });
        var payslip = await UploadAsync(_bea, job.Id, "lohnsteuerbescheinigung.pdf");
        var premiums = await UploadAsync(_bea, insurance.Id, "beitragsbescheinigung.pdf");
        var other = await UploadAsync(_bea, insurance.Id, "police.pdf");
        await TagAsync(_bea, payslip, 2025, TaxCategories.Employment);
        await TagAsync(_bea, premiums, 2025, TaxCategories.Provision);
        await TagAsync(_bea, other, 2024, null);

        var overview = await OverviewAsync(_bea, 2025);

        Assert.Equal(2025, overview.Year);
        Assert.Equal([payslip.Id, premiums.Id], overview.Documents.Select(d => d.Id));
        Assert.Equal([TaxCategories.Employment, TaxCategories.Provision], overview.Documents.Select(d => d.Category));
        Assert.Equal([job.Id, insurance.Id], overview.Documents.Select(d => d.ObjectId!.Value));
        Assert.Contains(2024, overview.Years);
        Assert.Contains(2025, overview.Years);

        // Ohne Kategorie zählt ein Dokument unter „Sonstiges“.
        Assert.Equal(TaxCategories.Other, Assert.Single((await OverviewAsync(_bea, 2024)).Documents).Category);
    }

    [Fact]
    public async Task OthersSeeNoPrivateTaxDocuments()
    {
        var job = await CreateAsync(_bea, _beaPerson, "employment", "Arbeitgeber West", []);
        var payslip = await UploadAsync(_bea, job.Id, "lohn.pdf");
        await TagAsync(_bea, payslip, 2025, TaxCategories.Employment);

        Assert.DoesNotContain((await OverviewAsync(_carl, 2025)).Documents, d => d.Id == payslip.Id);
        Assert.DoesNotContain(await SearchAsync(_carl, "taxYear=2025"), h => h.Id == payslip.Id);
    }

    [Fact]
    public async Task DocumentsOfTaxRelevantEntriesCountWithoutTheirOwnYear()
    {
        var craftsman = await CreateAsync(_carl, _carlPerson, "invoice", "Malerarbeiten", new()
        {
            ["invoiceKind"] = "craftsman", ["issuer"] = "Maler Klein", ["amount"] = "1200.00", ["taxRelevant"] = "true", ["taxYear"] = "2025",
        });
        var bill = await CreateAsync(_carl, _carlPerson, "medicalBill", "Zahnarzt", new() { ["amount"] = "300.00", ["taxRelevant"] = "true", ["taxYear"] = "2025" });
        var notRelevant = await CreateAsync(_carl, _carlPerson, "invoice", "Fahrrad", new() { ["invoiceKind"] = "purchase", ["issuer"] = "Laden", ["taxYear"] = "2025" });
        var invoice = await UploadAsync(_carl, craftsman.Id, "rechnung-maler.pdf");
        var dentist = await UploadAsync(_carl, bill.Id, "zahnarzt.pdf");
        await UploadAsync(_carl, notRelevant.Id, "fahrrad.pdf");

        var overview = await OverviewAsync(_carl, 2025);

        Assert.Equal([(dentist.Id, TaxCategories.Health), (invoice.Id, TaxCategories.Household)], overview.Documents.Select(d => (d.Id, d.Category)));
        Assert.All(overview.Documents, d => Assert.True(d.ViaEntry));
        Assert.Equal([(bill.Id, 300m), (craftsman.Id, 1200m)], overview.Entries.Select(e => (e.Id, e.Amount!.Value)));

        // Ein eigenes Steuerjahr am Dokument geht vor.
        await TagAsync(_carl, invoice, 2024, TaxCategories.Household);
        Assert.DoesNotContain((await OverviewAsync(_carl, 2025)).Documents, d => d.Id == invoice.Id);
        Assert.False(Assert.Single((await OverviewAsync(_carl, 2024)).Documents).ViaEntry);
    }

    [Fact]
    public async Task TheTaxYearEntryRunsThroughItsLifecycle()
    {
        var year = await CreateAsync(_bea, _beaPerson, "taxYear", "Steuer 2025", new() { ["year"] = "2025" });
        Assert.Equal(LifecycleStates.InProgress, year.LifecycleState);
        Assert.False(year.Data.Get("year").Length == 0);

        foreach (var state in new[] { LifecycleStates.Filed, LifecycleStates.Assessed, LifecycleStates.Final })
        {
            var current = (await _bea.GetFromJsonAsync<ObjectDto>($"/api/objects/{year.Id}", Ct))!;
            var response = await _bea.PostAsJsonAsync($"/api/objects/{year.Id}/lifecycle", new LifecycleChangeRequest(state, null, null, current.Version), Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var final = (await _bea.GetFromJsonAsync<ObjectDto>($"/api/objects/{year.Id}", Ct))!;
        Assert.Equal(LifecycleStates.Final, final.LifecycleState);
        Assert.Contains(LifecycleStates.Final, LifecycleStates.Inactive);
        Assert.False(MyDocsCatalog.GoesToMyLife("taxYear"));
    }

    [Fact]
    public async Task TheFilingDeadlineAndThenTheObjectionDeadlineGiveTasks()
    {
        var filing = Today.AddDays(30);
        var year = await CreateAsync(_bea, _beaPerson, "taxYear", "Steuer 2025 Fristen", new()
        {
            ["year"] = "2025", ["filingDeadline"] = filing.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        });
        Assert.Equal((filing, "tax-filing"), (year.Review!.DeadlineOn!.Value, year.Review.DeadlineKey));

        using (var scope = server.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ReviewEngine>().RunAsync(Ct);
        }

        using (var scope = server.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MyDocsDbContext>();
            var task = await db.Tasks.SingleAsync(t => t.Kind == TaskKinds.Deadline && db.TaskObjects.Any(l => l.TaskId == t.Id && l.ObjectId == year.Id), Ct);
            Assert.Equal((filing, "tax-filing"), (task.DueOn!.Value, task.TitleKey));
        }

        // Nach der Abgabe zählt die Einspruchsfrist.
        var objection = Today.AddDays(10);
        var data = new ObjectData { Fields = new() { ["filedOn"] = "2026-05-01", ["objectionDeadline"] = objection.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) } };
        Assert.Equal(new ReviewRules.Deadline("tax-objection", objection, ReviewRules.TaxObjectionLeadDays), ReviewRules.DeadlineFor("taxYear", data, Today));
        Assert.Null(ReviewRules.DeadlineFor("taxYear", new ObjectData { Fields = new() { ["filedOn"] = "2026-05-01" } }, Today));
    }

    [Fact]
    public async Task TheTaxYearEntryShowsTheDocumentsOfItsYear()
    {
        var year = await CreateAsync(_bea, _beaPerson, "taxYear", "Steuer 2023", new() { ["year"] = "2023" });
        var notice = await UploadAsync(_bea, year.Id, "bescheid.pdf");

        // Am Eintrag selbst: ohne eigenes Steuerjahr unter „Erklärung & Bescheid“.
        var overview = await OverviewAsync(_bea, 2023);
        Assert.Equal((notice.Id, TaxCategories.Assessment, true), (Assert.Single(overview.Documents).Id, overview.Documents[0].Category, overview.Documents[0].ViaEntry));
        Assert.Equal(year.Id, Assert.Single(overview.Entries).Id);
    }

    [Fact]
    public async Task SearchFindsDocumentsByKindTaxDetailsAndArea()
    {
        var job = await CreateAsync(_bea, _beaPerson, "employment", "Arbeitgeber Ost", []);
        var account = await CreateAsync(_bea, _beaPerson, "bankAccount", "Tagesgeld", new() { ["bank"] = "Bank" });
        var payslip = await UploadAsync(_bea, job.Id, "gehalt.pdf");
        var statement = await UploadAsync(_bea, account.Id, "jahressteuer.pdf");
        await TagAsync(_bea, payslip, 2022, TaxCategories.Employment, "payslip", new DateOnly(2022, 12, 31));
        await TagAsync(_bea, statement, 2022, TaxCategories.Capital, "statement", new DateOnly(2023, 2, 15));

        // Ohne Suchbegriff, nur mit Filtern; die neuesten zuerst.
        Assert.Equal([statement.Id, payslip.Id], (await SearchAsync(_bea, "taxYear=2022")).Select(h => h.Id));
        Assert.Equal([statement.Id], (await SearchAsync(_bea, "taxYear=2022&taxCategory=capital")).Select(h => h.Id));
        Assert.Equal([payslip.Id], (await SearchAsync(_bea, "kind=payslip&taxYear=2022")).Select(h => h.Id));
        Assert.Equal([statement.Id], (await SearchAsync(_bea, "area=1&taxYear=2022")).Select(h => h.Id));

        // Dokumentart und Steuerkategorie sind auch Suchbegriffe, auf Deutsch und Englisch.
        Assert.Contains(await SearchAsync(_bea, "q=Gehaltsabrechnung"), h => h.Id == payslip.Id);
        Assert.Contains(await SearchAsync(_bea, "q=Kapitalerträge"), h => h.Id == statement.Id);
        Assert.Contains(await SearchAsync(_bea, "q=investment+income"), h => h.Id == statement.Id);
        Assert.Contains(await SearchAsync(_bea, "q=Steuerjahr+2022"), h => h.Id == payslip.Id);
    }

    [Fact]
    public async Task EntriesMarkedRelevantForTaxesAreFoundByThatLabel()
    {
        var bill = await CreateAsync(_bea, _beaPerson, "medicalBill", "Physiotherapie", new() { ["taxRelevant"] = "true", ["taxYear"] = "2025" });
        var plain = await CreateAsync(_bea, _beaPerson, "medicalBill", "Brille", new() { ["taxRelevant"] = "false" });

        var hits = await SearchAsync(_bea, "q=steuerlich+relevant");

        Assert.Contains(hits, h => h.Id == bill.Id);
        Assert.DoesNotContain(hits, h => h.Id == plain.Id);
    }

    [Fact]
    public async Task TheMigrationRecomputesTheSearchText()
    {
        var job = await CreateAsync(_bea, _beaPerson, "employment", "Arbeitgeber Mitte", []);
        var document = await UploadAsync(_bea, job.Id, "alt.pdf");
        using (var scope = server.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MyDocsDbContext>();
            await db.Documents.Where(d => d.Id == document.Id).ExecuteUpdateAsync(u => u.SetProperty(d => d.Kind, "payslip").SetProperty(d => d.SearchText, (string?)null), Ct);
            await MyDocs.Server.Infrastructure.Search.SearchIndex.BackfillAsync(scope.ServiceProvider, Ct);
        }

        Assert.Contains(await SearchAsync(_bea, "q=Gehaltsabrechnung"), h => h.Id == document.Id);
    }
}
