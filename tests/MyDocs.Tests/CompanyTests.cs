using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyCommon.Catalog;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Shared.Objects;

namespace MyDocs.Tests;

/// <summary>Firmen (284): Verknüpfung in Firmenfeldern, Umbenennen, immer im Haushalt, einmaliges Anlegen beim Update.</summary>
public sealed class CompanyTests(ServerFixture server) : IClassFixture<ServerFixture>, IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private HttpClient _admin = null!;
    private Guid _person;

    public async ValueTask InitializeAsync()
    {
        _admin = await TestAccounts.AdminAsync(server);
        _person = (await TestAccounts.MeAsync(_admin)).PersonId!.Value;
    }

    public ValueTask DisposeAsync()
    {
        _admin.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task<ObjectDto> CreateAsync(string type, ObjectData data, Guid? owner = null)
    {
        var response = await _admin.PostAsJsonAsync("/api/objects", new ObjectSaveRequest(type, data, owner, _person), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ObjectDto>(Ct))!;
    }

    private static ObjectData Insurance(string insurer) => new()
    {
        Title = "Haftpflicht " + insurer,
        Fields = new() { ["insuranceKind"] = "liability", ["insurer"] = insurer },
    };

    private async Task<T> InDbAsync<T>(Func<MyDocsDbContext, Task<T>> query)
    {
        using var scope = server.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<MyDocsDbContext>());
    }

    [Fact]
    public async Task FreeTextIsLinkedToACompanyOfTheSameName()
    {
        var company = await CreateAsync(ObjectCatalog.CompanyType, new ObjectData { Title = "Allianz Test", Fields = new() { ["industry"] = "insurance" } });

        var insurance = await CreateAsync("insurance", Insurance("allianz test"));
        var other = await CreateAsync("insurance", Insurance("Unbekannte Versicherung"));

        Assert.Equal(("Allianz Test", company.Id), (insurance.Data.Get("insurer"), insurance.Data.Locations["insurer"]));
        Assert.Equal(("Unbekannte Versicherung", false), (other.Data.Get("insurer"), other.Data.Locations.ContainsKey("insurer")));
        var listed = (await _admin.GetFromJsonAsync<List<ObjectSummaryDto>>("/api/objects?area=4", Ct))!.Single(o => o.Id == insurance.Id);
        Assert.Equal(company.Id, listed.Locations["insurer"]);
    }

    [Fact]
    public async Task LinksOnlyPointToEntriesOfTheRightKind()
    {
        var place = await CreateAsync(ObjectCatalog.LocationType, new ObjectData { Title = "Keller" });
        var data = Insurance("Falsch verknüpft");
        data.Locations["insurer"] = place.Id;
        data.Locations["policyNumber"] = place.Id;

        var insurance = await CreateAsync("insurance", data);

        Assert.Empty(insurance.Data.Locations);
        Assert.Equal("Falsch verknüpft", insurance.Data.Get("insurer"));
    }

    [Fact]
    public async Task ARenameReachesTheLinkedEntries()
    {
        var company = await CreateAsync(ObjectCatalog.CompanyType, new ObjectData { Title = "Alte Bank AG" });
        var data = new ObjectData { Title = "Girokonto", Fields = new() { ["bank"] = "x" } };
        data.SetLocation("bank", company.Id, company.Data.Title);
        var account = await CreateAsync("bankAccount", data);

        var renamed = company.Data.Clone();
        renamed.Title = "Neue Bank AG";
        var response = await _admin.PutAsJsonAsync($"/api/objects/{company.Id}", new ObjectSaveRequest(ObjectCatalog.CompanyType, renamed, null, _person, company.Version), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var after = (await _admin.GetFromJsonAsync<ObjectDto>($"/api/objects/{account.Id}", Ct))!;
        Assert.Equal(("Neue Bank AG", company.Id), (after.Data.Get("bank"), after.Data.Locations["bank"]));
        var history = (await _admin.GetFromJsonAsync<List<ObjectHistoryDto>>($"/api/objects/{account.Id}/history", Ct))!;
        Assert.Contains(history, h => h.Field == "field:bank" && h.OldValue == "Alte Bank AG" && h.NewValue == "Neue Bank AG");
    }

    [Fact]
    public async Task ACompanyIsNeverPrivate()
    {
        var response = await _admin.PostAsJsonAsync("/api/objects", new ObjectSaveRequest(ObjectCatalog.CompanyType, new ObjectData { Title = "Privatfirma" }, _person, _person), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var company = await CreateAsync(ObjectCatalog.CompanyType, new ObjectData { Title = "Haushaltsfirma" });
        var toPrivate = await _admin.PutAsJsonAsync($"/api/objects/{company.Id}", new ObjectSaveRequest(ObjectCatalog.CompanyType, company.Data, _person, _person, company.Version), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, toPrivate.StatusCode);
    }

    [Fact]
    public async Task TheUpdateCreatesCompaniesOnceAndLinksThem()
    {
        var first = await CreateAsync("insurance", Insurance("Upgrade Versicherung"));
        // Die Testuhr steht: Ohne Abstand ist offen, welcher Eintrag der ältere ist und der Firma die Schreibweise gibt.
        server.Clock.Advance(TimeSpan.FromSeconds(1));
        var second = await CreateAsync("insurance", Insurance("upgrade versicherung"));
        var contact = await CreateAsync("contact", new ObjectData { Title = "Frau Muster", Fields = new() { ["name"] = "Muster", ["company"] = "Upgrade Makler GmbH" } });
        var lent = await CreateAsync("loan", new ObjectData { Title = "Privat verliehen", Fields = new() { ["loanDirection"] = "owedToMe", ["counterparty"] = "Upgrade Nachbar" } });
        var owed = await CreateAsync("loan", new ObjectData { Title = "Baukredit", Fields = new() { ["loanDirection"] = "iOwe", ["counterparty"] = "Upgrade Bausparkasse" } });
        await InDbAsync(async db =>
        {
            await db.SystemSettings.Where(s => s.Key == CompanyUpgrade.DoneKey).ExecuteDeleteAsync(Ct);
            return 0;
        });

        await CompanyUpgrade.RunAsync(server.Services, Ct);
        await CompanyUpgrade.RunAsync(server.Services, Ct);

        var companies = await InDbAsync(db => db.Objects.Where(o => o.TypeKey == ObjectCatalog.CompanyType && o.Title.StartsWith("Upgrade")).ToListAsync(Ct));
        Assert.Equal(["Upgrade Bausparkasse", "Upgrade Makler GmbH", "Upgrade Versicherung"], companies.Select(c => c.Title).Order(StringComparer.Ordinal));
        var insurer = companies.Single(c => c.Title == "Upgrade Versicherung");
        Assert.Equal(("insurance", null, _person), (insurer.Fields["industry"], insurer.OwnerPersonId, insurer.ResponsiblePersonId));
        Assert.False(companies.Single(c => c.Title == "Upgrade Makler GmbH").Fields.ContainsKey("industry"));

        async Task<Dictionary<string, Guid>> LinksAsync(Guid id) => (await _admin.GetFromJsonAsync<ObjectDto>($"/api/objects/{id}", Ct))!.Data.Locations;
        Assert.Equal(insurer.Id, (await LinksAsync(first.Id))["insurer"]);
        Assert.Equal(insurer.Id, (await LinksAsync(second.Id))["insurer"]);
        Assert.Equal(companies.Single(c => c.Title == "Upgrade Makler GmbH").Id, (await LinksAsync(contact.Id))["company"]);
        Assert.Equal(companies.Single(c => c.Title == "Upgrade Bausparkasse").Id, (await LinksAsync(owed.Id))["counterparty"]);
        Assert.Empty(await LinksAsync(lent.Id));
    }

    /// <summary>Wo die Firmen schon angelegt sind, folgt nur der Registrar (303); übriger freier Text bleibt frei.</summary>
    [Fact]
    public async Task TheRegistrarIsLinkedOnceAfterwards()
    {
        var known = await CreateAsync(ObjectCatalog.CompanyType, new ObjectData { Title = "Registrar Bekannt" });
        ObjectData Domain(string registrar) => new() { Title = registrar + ".de", Fields = new() { ["domainName"] = registrar + ".de", ["registrar"] = registrar, ["contractNumber"] = "A-1" } };
        var fresh = await CreateAsync("domain", Domain("Registrar Neu"));
        var existing = await CreateAsync("domain", Domain("Registrar Alt"));
        var free = await CreateAsync("insurance", Insurance("Registrar Freitext"));
        await InDbAsync(async db =>
        {
            // Stand vor dem Update: Firmen sind angelegt, der Registrar ist Text und heißt wie eine Firma.
            await db.SystemSettings.Where(s => s.Key == CompanyUpgrade.LaterDoneKey).ExecuteDeleteAsync(Ct);
            var domain = await db.Objects.SingleAsync(o => o.Id == existing.Id, Ct);
            domain.Fields = new(domain.Fields) { ["registrar"] = "registrar bekannt" };
            await db.SaveChangesAsync(Ct);
            return 0;
        });
        Assert.True(await InDbAsync(db => db.SystemSettings.AnyAsync(s => s.Key == CompanyUpgrade.DoneKey, Ct)));

        await CompanyUpgrade.RunAsync(server.Services, Ct);
        await CompanyUpgrade.RunAsync(server.Services, Ct);

        var companies = await InDbAsync(db => db.Objects.Where(o => o.TypeKey == ObjectCatalog.CompanyType && o.Title.StartsWith("Registrar")).ToListAsync(Ct));
        Assert.Equal(["Registrar Bekannt", "Registrar Neu"], companies.Select(c => c.Title).Order(StringComparer.Ordinal));
        async Task<ObjectData> DataAsync(Guid id) => (await _admin.GetFromJsonAsync<ObjectDto>($"/api/objects/{id}", Ct))!.Data;
        Assert.Equal(companies.Single(c => c.Title == "Registrar Neu").Id, (await DataAsync(fresh.Id)).Locations["registrar"]);
        Assert.Equal(known.Id, (await DataAsync(existing.Id)).Locations["registrar"]);
        Assert.Equal("A-1", (await DataAsync(fresh.Id)).Get("contractNumber"));
        Assert.Empty((await DataAsync(free.Id)).Locations);
    }

    /// <summary>Händler, Aussteller, Finanzamt … werden Firmen; Dienste und Wallets werden nur mit vorhandenen verknüpft (306).</summary>
    [Fact]
    public async Task LaterCompanyFieldsFollowOnceAndProductNamesCreateNothing()
    {
        var known = await CreateAsync(ObjectCatalog.CompanyType, new ObjectData { Title = "Später Bekannt" });
        var purchase = await CreateAsync("purchase", new ObjectData { Title = "Bohrer", Fields = new() { ["purchaseKind"] = "tools", ["retailer"] = "Später Markt" } });
        var taxes = await CreateAsync("taxes", new ObjectData { Title = "Steuern", Fields = new() { ["taxOffice"] = "Später Finanzamt" } });
        var mail = await CreateAsync("onlineAccount", new ObjectData { Title = "Mail", Fields = new() { ["onlineAccountKind"] = "email", ["service"] = "Später Mail" } });
        var shop = await CreateAsync("onlineAccount", new ObjectData { Title = "Shop", Fields = new() { ["onlineAccountKind"] = "shop", ["service"] = "anders" } });
        await InDbAsync(async db =>
        {
            await db.SystemSettings.Where(s => s.Key == CompanyUpgrade.LaterDoneKey).ExecuteDeleteAsync(Ct);
            var item = await db.Objects.SingleAsync(o => o.Id == shop.Id, Ct);
            item.Fields = new(item.Fields) { ["service"] = "später bekannt" };
            await db.SaveChangesAsync(Ct);
            return 0;
        });

        await CompanyUpgrade.RunAsync(server.Services, Ct);

        var companies = await InDbAsync(db => db.Objects.Where(o => o.TypeKey == ObjectCatalog.CompanyType && o.Title.StartsWith("Später")).ToListAsync(Ct));
        Assert.Equal(["Später Bekannt", "Später Finanzamt", "Später Markt"], companies.Select(c => c.Title).Order(StringComparer.Ordinal));
        Assert.Equal("retail", companies.Single(c => c.Title == "Später Markt").Fields["industry"]);
        Assert.Equal("authority", companies.Single(c => c.Title == "Später Finanzamt").Fields["industry"]);
        async Task<ObjectData> DataAsync(Guid id) => (await _admin.GetFromJsonAsync<ObjectDto>($"/api/objects/{id}", Ct))!.Data;
        Assert.True((await DataAsync(purchase.Id)).Locations.ContainsKey("retailer"));
        Assert.True((await DataAsync(taxes.Id)).Locations.ContainsKey("taxOffice"));
        Assert.Empty((await DataAsync(mail.Id)).Locations);
        Assert.Equal(known.Id, (await DataAsync(shop.Id)).Locations["service"]);
    }

    /// <summary>Personenfelder (306): gleicher Name wird verknüpft, eine Umbenennung zieht mit, fremde private Kontakte bleiben verborgen.</summary>
    [Fact]
    public async Task PeopleAreLinkedToContactsButNeverToSomeoneElsesPrivateOnes()
    {
        ObjectData Contact(string name) => new() { Title = name, Fields = new() { ["name"] = name } };
        ObjectData Policy(string holder) => new() { Title = "Police " + holder, Fields = new() { ["insuranceKind"] = "liability", ["insurer"] = "x", ["policyholder"] = holder } };
        var shared = await CreateAsync(ObjectCatalog.ContactType, Contact("Oma Verknüpft"));
        var secret = await CreateAsync(ObjectCatalog.ContactType, Contact("Geheimer Kontakt"), _person);

        var linked = await CreateAsync("insurance", Policy("oma verknüpft"));
        Assert.Equal(("Oma Verknüpft", shared.Id), (linked.Data.Get("policyholder"), linked.Data.Locations["policyholder"]));
        Assert.Empty((await CreateAsync("insurance", Policy("Geheimer Kontakt"))).Data.Locations);

        var renamed = shared.Data.Clone();
        renamed.Title = "Oma Neu";
        Assert.Equal(HttpStatusCode.OK, (await _admin.PutAsJsonAsync($"/api/objects/{shared.Id}", new ObjectSaveRequest(ObjectCatalog.ContactType, renamed, null, _person, shared.Version), Ct)).StatusCode);
        Assert.Equal("Oma Neu", (await _admin.GetFromJsonAsync<ObjectDto>($"/api/objects/{linked.Id}", Ct))!.Data.Get("policyholder"));

        using var other = await TestAccounts.CreateAsync(server, _admin, "links-bea@example.test", "Bea", MyDocs.Shared.Household.HouseholdRoles.Member);
        var bea = (await TestAccounts.MeAsync(other)).PersonId!.Value;
        var foreign = Policy("Unbekannt");
        foreign.Locations["policyholder"] = secret.Id;
        var response = await other.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("insurance", foreign, null, bea), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await response.Content.ReadFromJsonAsync<ObjectDto>(Ct))!;
        Assert.Equal(("Unbekannt", 0), (saved.Data.Get("policyholder"), saved.Data.Locations.Count));

        // Die eigene private Person darf man wählen; speichert danach jemand anderes, bleibt die Verknüpfung.
        var own = Policy("y");
        own.SetLocation("policyholder", secret.Id, "Geheimer Kontakt");
        var mine = await CreateAsync("insurance", own);
        var update = await other.PutAsJsonAsync($"/api/objects/{mine.Id}", new ObjectSaveRequest("insurance", mine.Data, null, _person, mine.Version), Ct);
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(secret.Id, (await update.Content.ReadFromJsonAsync<ObjectDto>(Ct))!.Data.Locations["policyholder"]);
    }
}
