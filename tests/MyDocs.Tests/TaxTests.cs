using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Documents;
using MyDocs.Server.Infrastructure.Processing;
using MyDocs.Server.Infrastructure.Search;
using MyDocs.Server.Infrastructure.Tasks;
using MyDocs.Shared.Audit;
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

    /// <summary>Erkannter Text wie aus dem Worker; danach rechnet der Start Suchtext und Vorschlag neu.</summary>
    private async Task SetTextAsync(Guid documentId, string text)
    {
        // Die Verarbeitung nach dem Hochladen schreibt ContentText; käme sie erst danach, wäre der Text überschrieben.
        await server.Services.GetRequiredService<ProcessingService>().RunOnceAsync(Ct);
        using var scope = server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MyDocsDbContext>();
        await db.Documents.Where(d => d.Id == documentId).ExecuteUpdateAsync(u => u.SetProperty(d => d.ContentText, text).SetProperty(d => d.SearchText, (string?)null), Ct);
        await SearchIndex.BackfillAsync(scope.ServiceProvider, Ct);
    }

    private static readonly DateOnly Now = new(2026, 11, 29);

    [Theory]
    [InlineData("Ausdruck der elektronischen Lohnsteuerbescheinigung für 2025", "2026-02-10", 2025, TaxCategories.Employment, "Lohnsteuerbescheinigung")]
    [InlineData("Lohnsteuerbescheinigung", "2026-02-10", 2025, TaxCategories.Employment, "Lohnsteuerbescheinigung")]
    [InlineData("Bescheid für 2024 über Einkommensteuer und Solidaritätszuschlag", "2026-09-01", 2024, TaxCategories.Assessment, "Einkommensteuerbescheid")]
    [InlineData("Steuerbescheid", "2026-09-01", 2025, TaxCategories.Assessment, "Steuerbescheid")]
    [InlineData("Jahressteuerbescheinigung 01.01.2025 - 31.12.2025", "2026-03-01", 2025, TaxCategories.Capital, "Jahressteuerbescheinigung")]
    [InlineData("Zuwendungsbestätigung zur Vorlage beim Finanzamt", "2026-04-02", 2026, TaxCategories.Donations, "Zuwendungsbestätigung")]
    [InlineData("Bescheinigung über Beiträge zur Kranken- und Pflegeversicherung, Beitragsjahr 2025", "2026-01-20", 2025, TaxCategories.Provision, "Beiträge zur Kranken- und Pflegeversicherung")]
    [InlineData("Nebenkostenabrechnung, darin Aufwendungen nach § 35a EStG", "2026-05-01", 2026, TaxCategories.Household, "§ 35a EStG")]
    [InlineData("Rechnung nach GOÄ, Ziffer 1", "2026-07-01", 2026, TaxCategories.Health, "GOÄ")]
    [InlineData("Kita-Beitrag Oktober", "2026-10-01", 2026, TaxCategories.Children, "Kita-Beitrag")]
    public void KeywordsGiveCategoryAndYear(string text, string date, int year, string category, string hint)
    {
        var suggestion = TaxSuggestions.For(null, [], text, DateOnly.Parse(date, CultureInfo.InvariantCulture), Now);

        Assert.Equal(new TaxSuggestionDto(year, category, hint), suggestion);
    }

    [Theory]
    [InlineData("Ihr neuer Mobilfunkvertrag")]
    [InlineData("Logoänderung und Anlage vom 3. März")]
    [InlineData("")]
    public void OrdinaryLettersGiveNoSuggestion(string text) =>
        Assert.Null(TaxSuggestions.For("Schreiben", ["brief.pdf"], text, Now, Now));

    [Fact]
    public void TitleAndFileNameCountToo() =>
        Assert.Equal(TaxCategories.Donations, TaxSuggestions.For("Spendenquittung Tierheim", [], null, Now, Now)!.Category);

    /// <summary>Posteingangsregel (255): Kategorie aus der Regel, Jahr aus dem Text oder nach der Regel der Kategorie.</summary>
    [Theory]
    [InlineData(TaxCategories.Assessment, "", "2026-09-01", 2025)]
    [InlineData(TaxCategories.Capital, "", "2026-03-01", 2025)]
    [InlineData(TaxCategories.Capital, "", "2026-09-01", 2026)]
    [InlineData(TaxCategories.Other, "", "2026-02-01", 2026)]
    [InlineData(TaxCategories.Other, "Abrechnung für das Jahr 2024", "2026-02-01", 2024)]
    public void ARuleGivesTheCategoryAndTheYearFollowsTheCategory(string category, string text, string date, int year) =>
        Assert.Equal(new TaxSuggestionDto(year, category, "Regel") { ByRule = true },
            TaxSuggestions.ForRule("Regel", category, null, [], text, DateOnly.Parse(date, CultureInfo.InvariantCulture), Now));

    [Fact]
    public async Task ASuggestionCanBeAcceptedOrRejected()
    {
        var job = await CreateAsync(_bea, _beaPerson, "employment", "Arbeitgeber Vorschlag", []);
        var accepted = await UploadAsync(_bea, job.Id, "scan1.pdf");
        var rejected = await UploadAsync(_bea, job.Id, "scan2.pdf");
        await SetTextAsync(accepted.Id, "Ausdruck der elektronischen Lohnsteuerbescheinigung für 2021");
        await SetTextAsync(rejected.Id, "Lohnsteuerbescheinigung für 2021 (Kopie)");

        var listed = (await _bea.GetFromJsonAsync<List<DocumentDto>>($"/api/objects/{job.Id}/documents", Ct))!;
        Assert.All(listed, d => Assert.Equal(new TaxSuggestionDto(2021, TaxCategories.Employment, "Lohnsteuerbescheinigung"), d.TaxSuggestion));
        Assert.Equal(2, (await OverviewAsync(_bea, 2021)).Suggestions.Count);
        Assert.Contains(2021, (await OverviewAsync(_bea, 2020)).Years);

        var response = await _bea.PutAsJsonAsync($"/api/documents/{accepted.Id}/tax-suggestion", new TaxSuggestionDecision(true), Ct);
        var document = (await response.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
        Assert.Equal((2021, TaxCategories.Employment, null), (document.TaxYear, document.TaxCategory, document.TaxSuggestion));
        Assert.Equal(HttpStatusCode.OK, (await _bea.PutAsJsonAsync($"/api/documents/{rejected.Id}/tax-suggestion", new TaxSuggestionDecision(false), Ct)).StatusCode);

        var overview = await OverviewAsync(_bea, 2021);
        Assert.Equal([accepted.Id], overview.Documents.Select(d => d.Id));
        Assert.Empty(overview.Suggestions);
        // Abgelehnt kommt nicht wieder, auch wenn der Text neu berechnet wird.
        await SetTextAsync(rejected.Id, "Lohnsteuerbescheinigung für 2021");
        Assert.Null((await _bea.GetFromJsonAsync<DocumentDto>($"/api/documents/{rejected.Id}", Ct))!.TaxSuggestion);
        Assert.Equal(HttpStatusCode.NotFound, (await _bea.PutAsJsonAsync($"/api/documents/{rejected.Id}/tax-suggestion", new TaxSuggestionDecision(true), Ct)).StatusCode);
    }

    [Fact]
    public async Task OthersCannotDecideOnPrivateSuggestions()
    {
        var job = await CreateAsync(_bea, _beaPerson, "employment", "Arbeitgeber Privat", []);
        var document = await UploadAsync(_bea, job.Id, "scan.pdf");
        await SetTextAsync(document.Id, "Lohnsteuerbescheinigung für 2021");

        Assert.Equal(HttpStatusCode.NotFound, (await _carl.PutAsJsonAsync($"/api/documents/{document.Id}/tax-suggestion", new TaxSuggestionDecision(true), Ct)).StatusCode);
        Assert.DoesNotContain((await OverviewAsync(_carl, 2021)).Suggestions, s => s.Id == document.Id);
    }

    [Fact]
    public async Task TheInboxPrefillsTheSuggestionAndLeavingItOffRejectsIt()
    {
        var job = await CreateAsync(_carl, _carlPerson, "employment", "Arbeitgeber Posteingang", []);
        async Task<Guid> InboxAsync(string text)
        {
            using var form = new MultipartFormDataContent();
            var file = new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF " + Guid.NewGuid()));
            file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form.Add(file, "file", "Scan.pdf");
            var response = await _carl.PostAsync(new Uri("/api/inbox", UriKind.Relative), form, Ct);
            var id = (await response.Content.ReadFromJsonAsync<InboxItemDto>(Ct))!.Id;
            await SetTextAsync(id, text);
            return id;
        }

        var taken = await InboxAsync("Rentenbezugsmitteilung für 2022");
        var left = await InboxAsync("Rentenbezugsmitteilung für 2022, Zweitschrift");
        var inbox = (await _carl.GetFromJsonAsync<List<InboxItemDto>>("/api/inbox", Ct))!;
        Assert.Equal(new TaxSuggestionDto(2022, TaxCategories.Pension, "Rentenbezugsmitteilung"), inbox.Single(i => i.Id == taken).TaxSuggestion);

        Assert.Equal(HttpStatusCode.OK, (await _carl.PostAsJsonAsync($"/api/inbox/{taken}/assign",
            new InboxAssignRequest("Rente 2022", "notice", null, [job.Id], null, null) { TaxYear = 2022, TaxCategory = TaxCategories.Pension }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _carl.PostAsJsonAsync($"/api/inbox/{left}/assign",
            new InboxAssignRequest("Rente 2022 Kopie", "notice", null, [job.Id], null, null), Ct)).StatusCode);

        var overview = await OverviewAsync(_carl, 2022);
        Assert.Equal([taken], overview.Documents.Select(d => d.Id));
        Assert.Empty(overview.Suggestions);
    }

    [Fact]
    public async Task TheExportHasAFolderPerCategoryAndAnOverview()
    {
        var job = await CreateAsync(_bea, _beaPerson, "employment", "Arbeitgeber Export", []);
        var bill = await CreateAsync(_bea, _beaPerson, "medicalBill", "Zahnarzt Export", new() { ["amount"] = "250.00", ["taxRelevant"] = "true", ["taxYear"] = "2019" });
        var payslip = await UploadAsync(_bea, job.Id, "lohn.pdf", "LOHN");
        var dentist = await UploadAsync(_bea, bill.Id, "zahn.pdf", "ZAHN");
        var suggestion = await UploadAsync(_bea, job.Id, "vorschlag.pdf");
        await TagAsync(_bea, payslip, 2019, TaxCategories.Employment, "payslip", new DateOnly(2019, 12, 31));
        await SetTextAsync(suggestion.Id, "Lohnsteuerbescheinigung für 2019");

        using var response = await _bea.GetAsync(new Uri("/api/taxes/2019/export?lang=de", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/zip", response.Content.Headers.ContentType!.MediaType);
        Assert.Contains("Steuern 2019.zip", response.Content.Headers.ContentDisposition!.FileNameStar, StringComparison.Ordinal);
        await using var zip = new ZipArchive(new MemoryStream(await response.Content.ReadAsByteArrayAsync(Ct)));
        var names = zip.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["02 Arbeit & Beruf/Arbeitgeber Export - lohn - 2019-12-31.pdf", $"05 Krankheitskosten/{dentist.Current.DownloadName}", "Übersicht.csv"], names);
        Assert.StartsWith("Zahnarzt Export - zahn - ", dentist.Current.DownloadName, StringComparison.Ordinal);
        using (var reader = new StreamReader(zip.GetEntry("02 Arbeit & Beruf/Arbeitgeber Export - lohn - 2019-12-31.pdf")!.Open()))
        {
            Assert.StartsWith("%PDF LOHN", await reader.ReadToEndAsync(Ct), StringComparison.Ordinal);
        }

        using (var reader = new StreamReader(zip.GetEntry("Übersicht.csv")!.Open()))
        {
            var csv = await reader.ReadToEndAsync(Ct);
            Assert.StartsWith("Kategorie;Titel;Datum;Art;Eintrag;Datei;Betrag", csv, StringComparison.Ordinal);
            Assert.Contains("Krankheitskosten;Zahnarzt Export;;Arztrechnung;Zahnarzt Export;;250,00", csv, StringComparison.Ordinal);
        }

        // Jedes exportierte Dokument steht wie ein Download im Protokoll; der Vorschlag ist nicht dabei.
        using var scope = server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MyDocsDbContext>();
        var logged = await db.AuditLog.Where(a => a.Action == AuditActions.DocumentDownloaded && a.Details!.Contains("Steuer-Export 2019")).Select(a => a.DocumentId).ToListAsync(Ct);
        Assert.Equal(new[] { payslip.Id, dentist.Id }.Order(), logged.Select(id => id!.Value).Order());
    }
}
