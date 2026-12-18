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
}
