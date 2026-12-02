using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Inbox;
using MyDocs.Server.Infrastructure.Processing;
using MyDocs.Shared.Admin;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;

namespace MyDocs.Tests;

/// <summary>Regeln für den Posteingang (254): pflegen in der Verwaltung, anwenden beim Eingang und nach der Texterkennung.</summary>
public sealed class InboxRuleTests(ServerFixture server) : IClassFixture<ServerFixture>, IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static int _counter;
    private HttpClient _admin = null!;
    private HttpClient _bea = null!;
    private HttpClient _carl = null!;
    private HttpClient _guest = null!;
    private Guid _beaPerson;
    private Guid _carlPerson;
    private Guid _guestPerson;

    public async ValueTask InitializeAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        _admin = await TestAccounts.AdminAsync(server);
        _bea = await TestAccounts.CreateAsync(server, _admin, $"rule-bea{n}@example.test", $"Bea {n}", HouseholdRoles.Member);
        _carl = await TestAccounts.CreateAsync(server, _admin, $"rule-carl{n}@example.test", $"Carl {n}", HouseholdRoles.Member);
        _guest = await TestAccounts.CreateAsync(server, _admin, $"rule-opa{n}@example.test", $"Opa {n}", HouseholdRoles.Guest);
        _beaPerson = (await TestAccounts.MeAsync(_bea)).PersonId!.Value;
        _carlPerson = (await TestAccounts.MeAsync(_carl)).PersonId!.Value;
        _guestPerson = (await TestAccounts.MeAsync(_guest)).PersonId!.Value;
    }

    public async ValueTask DisposeAsync()
    {
        // Die Regeln gelten für die ganze Instanz: nach jedem Test leeren.
        await _admin.PutAsJsonAsync("/api/admin/inbox-rules", new InboxRuleSettingsDto(), Ct);
        _admin.Dispose();
        _bea.Dispose();
        _carl.Dispose();
        _guest.Dispose();
    }

    private Task<int> ProcessAsync() => server.Services.GetRequiredService<ProcessingService>().RunOnceAsync(Ct);

    private async Task<T> WithDbAsync<T>(Func<MyDocsDbContext, Task<T>> query)
    {
        await using var scope = server.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<MyDocsDbContext>());
    }

    private static async Task<InboxItemDto> UploadAsync(HttpClient client, string content, string fileName, bool household)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(content));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "file", fileName);
        var response = await client.PostAsync(new Uri($"/api/inbox{(household ? "?household=true" : string.Empty)}", UriKind.Relative), form, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<InboxItemDto>(Ct))!;
    }

    private static async Task<Guid> ObjectAsync(HttpClient client, Guid person, string title)
    {
        var data = new ObjectData { Title = title, Fields = new() { ["insuranceKind"] = "liability", ["insurer"] = "HUK" } };
        var response = await client.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("insurance", data, null, person), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ObjectDto>(Ct))!.Id;
    }

    private async Task<InboxRuleSettingsDto> SaveAsync(params InboxRuleDto[] rules)
    {
        var response = await _admin.PutAsJsonAsync("/api/admin/inbox-rules", new InboxRuleSettingsDto { Rules = [.. rules] }, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<InboxRuleSettingsDto>(Ct))!;
    }

    private async Task<(string? Code, string? Detail)> RejectedAsync(params InboxRuleDto[] rules)
    {
        var response = await _admin.PutAsJsonAsync("/api/admin/inbox-rules", new InboxRuleSettingsDto { Rules = [.. rules] }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        return (problem?.Title, problem?.Detail);
    }

    private static async Task<InboxItemDto> ItemAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<List<InboxItemDto>>("/api/inbox", Ct))!.Single(i => i.Id == id);

    [Fact]
    public void KeywordsMatchWithoutCaseAndHyphensInAnyPartOfTheDocument()
    {
        var document = new Document
        {
            Title = "Scan_0001", Source = DocumentSources.Mail, SourceDetail = "bea@example.test · Ihre Strom-Abrechnung",
            ContentText = "Stadtwerke Musterstadt\nJahres abrechnung 2025",
        };
        static InboxRuleDto Rule(string? source, bool all, params string[] keywords) =>
            new() { Name = "x", Source = source, AllKeywords = all, Keywords = [.. keywords], Kind = "invoice" };

        Assert.True(InboxRules.Matches(Rule(null, true, "STADTWERKE", "strom abrechnung"), document, []));
        Assert.True(InboxRules.Matches(Rule(null, true, "Jahres-Abrechnung"), document, []));
        Assert.False(InboxRules.Matches(Rule(null, true, "Stadtwerke", "Gas"), document, []));
        Assert.True(InboxRules.Matches(Rule(null, false, "Gas", "Stadtwerke"), document, []));
        Assert.True(InboxRules.Matches(Rule(null, true, "rechnung_7"), document, ["Rechnung_7.pdf"]));
        Assert.True(InboxRules.Matches(Rule(DocumentSources.Mail, true), document, []));
        Assert.False(InboxRules.Matches(Rule(DocumentSources.Scan, true, "Stadtwerke"), document, []));
    }

    [Fact]
    public async Task OnlyAdministratorsManageRulesAndInvalidRulesAreRejected()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await _bea.GetAsync(new Uri("/api/admin/inbox-rules", UriKind.Relative), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _bea.PutAsJsonAsync("/api/admin/inbox-rules", new InboxRuleSettingsDto(), Ct)).StatusCode);

        var valid = new InboxRuleDto { Name = "Strom", Keywords = ["Stadtwerke"], Kind = "invoice" };
        Assert.Equal((InboxRuleErrors.NameRequired, "2"), await RejectedAsync(valid, valid with { Name = " " }));
        Assert.Equal(InboxRuleErrors.NeedsCondition, (await RejectedAsync(valid with { Keywords = [] })).Code);
        Assert.Equal(InboxRuleErrors.NeedsAction, (await RejectedAsync(valid with { Kind = null })).Code);
        Assert.Equal(InboxRuleErrors.InvalidKeyword, (await RejectedAsync(valid with { Keywords = ["ab"] })).Code);
        Assert.Equal(InboxRuleErrors.InvalidSource, (await RejectedAsync(valid with { Source = "fax" })).Code);
        Assert.Equal(InboxRuleErrors.InvalidKind, (await RejectedAsync(valid with { Kind = "unknown" })).Code);
        Assert.Equal(InboxRuleErrors.InvalidObject, (await RejectedAsync(valid with { ObjectIds = [Guid.NewGuid()] })).Code);
        Assert.Equal(InboxRuleErrors.InvalidTaxCategory, (await RejectedAsync(valid with { TaxCategory = "lottery" })).Code);
        // Gäste haben keinen Posteingang (142).
        Assert.Equal(InboxRuleErrors.InvalidPerson, (await RejectedAsync(valid with { PersonId = _guestPerson })).Code);

        var saved = await SaveAsync(valid with { Keywords = [" Stadtwerke ", "stadtwerke", ""] });
        var rule = Assert.Single(saved.Rules);
        Assert.NotEqual(Guid.Empty, rule.Id);
        Assert.Equal(["Stadtwerke"], rule.Keywords);
        Assert.Equal(rule.Id, Assert.Single((await _admin.GetFromJsonAsync<InboxRuleSettingsDto>("/api/admin/inbox-rules", Ct))!.Rules).Id);
    }

    [Fact]
    public async Task RulesSetTitleKindAndInboxOnArrivalAndSuggestAnEntry()
    {
        var policy = await ObjectAsync(_carl, _carlPerson, "Haftpflicht Carl");
        var saved = await SaveAsync(
            new InboxRuleDto { Name = "Aus", Enabled = false, Keywords = ["Haftpflicht"], Title = "Darf nicht greifen" },
            new InboxRuleDto { Name = "Haftpflicht", Keywords = ["haftpflicht", "beitrag"], Title = "Beitragsrechnung Haftpflicht", Kind = "invoice", ObjectIds = [policy], PersonId = _carlPerson },
            new InboxRuleDto { Name = "Später", Keywords = ["Haftpflicht"], Title = "Zweiter Titel", Kind = "letter" });
        Assert.Equal("Haftpflicht Carl", saved.Rules[1].ObjectTitles[policy]);

        var item = await UploadAsync(_bea, "%PDF-1.4 egal", "Haftpflicht-Beitrag 2026.pdf", household: true);

        // Die erste aktive passende Regel setzt alles; der Haushalt gibt das Dokument an Carl.
        Assert.Equal("Beitragsrechnung Haftpflicht", item.Title);
        Assert.Equal("invoice", item.Kind);
        Assert.False(item.Household);
        Assert.DoesNotContain(await _bea.GetFromJsonAsync<List<InboxItemDto>>("/api/inbox", Ct) ?? [], i => i.Id == item.Id);
        var seen = await ItemAsync(_carl, item.Id);
        var suggestion = Assert.Single(seen.Suggestions);
        Assert.Equal((policy, "Haftpflicht"), (suggestion.ObjectId, suggestion.Rule));

        var audit = await WithDbAsync(db => db.AuditLog.Where(a => a.DocumentId == item.Id && a.Action == AuditActions.InboxRuleApplied).ToListAsync(Ct));
        Assert.Equal("Haftpflicht", Assert.Single(audit).Details);
    }

    [Fact]
    public async Task RulesApplyAgainOnceTheTextIsRecognizedButNeverMakePrivateDocumentsVisibleToOthers()
    {
        await SaveAsync(new InboxRuleDto { Name = "Stadtwerke", Keywords = ["Stadtwerke Zebrafeld"], Kind = "statement", PersonId = _carlPerson });

        InboxItemDto household, own;
        using (server.Worker.Hold())
        {
            household = await UploadAsync(_bea, "%PDF-1.4 SCAN Stadtwerke Zebrafeld Jahresabrechnung", "Scan_0001.pdf", household: true);
            own = await UploadAsync(_bea, "%PDF-1.4 SCAN Stadtwerke Zebrafeld Abschlag", "Scan_0002.pdf", household: false);
            Assert.Null(household.Kind);
        }

        await ProcessAsync();

        var routed = await ItemAsync(_carl, household.Id);
        Assert.Equal("statement", routed.Kind);
        Assert.False(routed.Household);

        // Ein privates Dokument bekommt die Dokumentart, bleibt aber bei Bea.
        var kept = await ItemAsync(_bea, own.Id);
        Assert.Equal("statement", kept.Kind);
        Assert.DoesNotContain(await _carl.GetFromJsonAsync<List<InboxItemDto>>("/api/inbox", Ct) ?? [], i => i.Id == own.Id);
    }

    [Fact]
    public async Task SuggestedEntriesAppearOnlyForPeopleWhoSeeThem()
    {
        var privateItem = await _carl.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("insurance",
            new ObjectData { Title = "Privat Carl", Fields = new() { ["insuranceKind"] = "liability", ["insurer"] = "HUK" } }, _carlPerson, _carlPerson), Ct);
        var hidden = (await privateItem.Content.ReadFromJsonAsync<ObjectDto>(Ct))!.Id;
        await SaveAsync(new InboxRuleDto { Name = "Versteckt", Keywords = ["Quokkavertrag"], ObjectIds = [hidden] });

        var item = await UploadAsync(_bea, "%PDF-1.4 egal", "Quokkavertrag.pdf", household: true);

        Assert.Empty((await ItemAsync(_bea, item.Id)).Suggestions);
        Assert.Equal(hidden, Assert.Single((await ItemAsync(_carl, item.Id)).Suggestions).ObjectId);
    }

    [Fact]
    public async Task ARuleSuggestsSeveralEntriesAndReadsTheOlderSingleEntryFormat()
    {
        var policy = await ObjectAsync(_carl, _carlPerson, "Haftpflicht Wombat");
        var second = await ObjectAsync(_carl, _carlPerson, "Hausrat Wombat");
        var older = await ObjectAsync(_carl, _carlPerson, "Rechtsschutz Wombat");
        var saved = await SaveAsync(new InboxRuleDto { Name = "Wombat", Keywords = ["Wombatpost"], ObjectIds = [policy, second] });
        Assert.Equal(["Haftpflicht Wombat", "Hausrat Wombat"], saved.Rules[0].ObjectIds.Select(id => saved.Rules[0].ObjectTitles[id]));

        var item = await UploadAsync(_bea, "%PDF-1.4 egal", "Wombatpost.pdf", household: true);
        Assert.Equal([policy, second], (await ItemAsync(_carl, item.Id)).Suggestions.Select(s => s.ObjectId));

        // Gespeichert im älteren Format mit einem Eintrag: beim Lesen in der Liste.
        await WithDbAsync(async db =>
        {
            await InboxRules.SaveAsync(db, new InboxRuleSettingsDto { Rules = [new InboxRuleDto { Id = Guid.NewGuid(), Name = "Alt", Keywords = ["Wombatpost"], ObjectId = older }] },
                DateTimeOffset.UtcNow, Ct);
            await db.SaveChangesAsync(Ct);
            return 0;
        });
        var loaded = Assert.Single((await _admin.GetFromJsonAsync<InboxRuleSettingsDto>("/api/admin/inbox-rules", Ct))!.Rules);
        Assert.Equal([older], loaded.ObjectIds);
        Assert.Null(loaded.ObjectId);
        Assert.Equal(InboxRuleErrors.InvalidObject, (await RejectedAsync(loaded with { ObjectIds = [older, Guid.NewGuid()] })).Code);
    }

    /// <summary>Platzhalter im Titel (256): mit dem Datum, an dem die Regel greift; unbekannte bleiben stehen.</summary>
    [Fact]
    public void TitlePlaceholdersUseTheDateTheRuleApplies()
    {
        var date = new DateOnly(2026, 7, 8);
        Assert.Equal("Stromabrechnung 2026", InboxRuleTitles.Fill("Stromabrechnung {JJJJ}", date));
        Assert.Equal("Lohnsteuerbescheinigung 2025", InboxRuleTitles.Fill("Lohnsteuerbescheinigung {VORJAHR}", date));
        Assert.Equal("Tax statement 2025 (2026)", InboxRuleTitles.Fill("Tax statement {lastYear} ({YYYY})", date));
        Assert.Equal("Lohnsteuerbescheinigung 1999", InboxRuleTitles.Fill("Lohnsteuerbescheinigung {Vorjahr}", new DateOnly(2000, 1, 3)));
        Assert.Equal("Lohn 07/26 vom 08.07.2026", InboxRuleTitles.Fill("Lohn {mm}/{jj} vom {TT}.{MM}.{YYYY}", date));
        Assert.Equal("Brief {Monat} 2026-07-08", InboxRuleTitles.Fill("Brief {Monat} {yyyy}-{MM}-{DD}", date));
    }

    [Fact]
    public async Task RuleTitlesFillPlaceholdersAndTheInboxOffersDatesFromTheText()
    {
        await SaveAsync(new InboxRuleDto { Name = "Faultier", Keywords = ["Faultierpost"], Title = "Faultierpost {JJJJ}" });

        InboxItemDto item;
        using (server.Worker.Hold())
        {
            item = await UploadAsync(_bea, "%PDF-1.4 SCAN Faultierpost vom 8. Juli 2026, fällig am 1.4.27", "Faultierpost.pdf", household: false);
        }

        Assert.Equal($"Faultierpost {DateTime.Now.Year}", item.Title);
        await ProcessAsync();
        Assert.Equal([new DateOnly(2026, 7, 8), new DateOnly(2027, 4, 1)], (await ItemAsync(_bea, item.Id)).DateSuggestions);
    }

    /// <summary>Steuerkategorie (255): als Steuervorschlag mit Vorrang vor den Stichwörtern, nur im Posteingang.</summary>
    [Fact]
    public async Task ARuleTaxCategoryBecomesTheTaxSuggestionAheadOfTheKeywords()
    {
        var saved = await SaveAsync(new InboxRuleDto { Name = "Depot Kapibara", Keywords = ["Kapibara"], TaxCategory = TaxCategories.Capital });
        Assert.Equal(TaxCategories.Capital, Assert.Single(saved.Rules).TaxCategory);

        // Das Stichwort „Lohnsteuerbescheinigung“ allein ergäbe „Arbeit“; die Regel geht vor, das Jahr steht im Namen.
        var ruled = await UploadAsync(_bea, "%PDF-1.4 egal", "Kapibara Lohnsteuerbescheinigung für 2025.pdf", household: false);
        var other = await UploadAsync(_bea, "%PDF-1.4 egal", "Lohnsteuerbescheinigung für 2025.pdf", household: false);

        var suggestion = (await ItemAsync(_bea, ruled.Id)).TaxSuggestion;
        Assert.NotNull(suggestion);
        Assert.Equal((2025, TaxCategories.Capital, "Depot Kapibara", true), (suggestion.Year, suggestion.Category, suggestion.Hint, suggestion.ByRule));
        var keyword = (await ItemAsync(_bea, other.Id)).TaxSuggestion;
        Assert.NotNull(keyword);
        Assert.Equal((TaxCategories.Employment, false), (keyword.Category, keyword.ByRule));

        // Auf der Seite „Steuern“ steht der Vorschlag mit dem Namen der Regel.
        var overview = (await _bea.GetFromJsonAsync<TaxOverviewDto>("/api/taxes?year=2025", Ct))!;
        var row = Assert.Single(overview.Suggestions, s => s.Id == ruled.Id);
        Assert.Equal((TaxCategories.Capital, "Depot Kapibara", true), (row.Category, row.Hint, row.HintByRule));
    }

    /// <summary>Nur aktive Dokumentarten (253): neu nicht wählbar, an einer bestehenden Regel erlaubt, aber ohne Wirkung.</summary>
    [Fact]
    public async Task DeactivatedKindsStayOnExistingRulesButAreNotApplied()
    {
        var saved = await SaveAsync(new InboxRuleDto { Name = "Briefe", Keywords = ["Okapibrief"], Kind = "warranty", Title = "Brief vom Okapi" });
        var standard = DocumentKindCatalog.Standard("warranty");
        var deactivate = await _admin.PutAsJsonAsync("/api/admin/document-kinds/warranty", new DocumentKindRequest(null, false, standard.Basis, standard.Years), Ct);
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        try
        {
            Assert.Equal(InboxRuleErrors.InvalidKind, (await RejectedAsync(saved.Rules[0], new InboxRuleDto { Name = "Neu", Keywords = ["Okapi"], Kind = "warranty" })).Code);
            await SaveAsync(saved.Rules[0] with { Title = "Brief vom Okapi (geändert)" });

            var item = await UploadAsync(_bea, "%PDF-1.4 egal", "Okapibrief.pdf", household: false);

            Assert.Equal("Brief vom Okapi (geändert)", item.Title);
            Assert.Null(item.Kind);
        }
        finally
        {
            await _admin.PostAsync(new Uri("/api/admin/document-kinds/warranty/reset", UriKind.Relative), null, Ct);
        }
    }
}
