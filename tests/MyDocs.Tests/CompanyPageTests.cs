using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MyDocs.ApiClient;
using MyDocs.Shared.Auth;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;
using MyDocs.UI;
using MyDocs.UI.Pages;

namespace MyDocs.Tests;

/// <summary>Firmen in der Oberfläche (284): Auswahl im Firmenfeld, Anlegen aus der Auswahl, „Verknüpfungen“.</summary>
public sealed class CompanyPageTests : BunitContext
{
    private static readonly Guid Anna = Guid.NewGuid();
    private static readonly Guid AnnaUser = Guid.NewGuid();
    private static readonly Guid InsurerId = Guid.NewGuid();
    private static readonly Guid BankId = Guid.NewGuid();
    private static readonly Guid PolicyId = Guid.NewGuid();
    private readonly FakeApi _api = new();
    private readonly List<ObjectSaveRequest> _saved = [];

    public CompanyPageTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
        AddAuthorization().SetAuthorized("Anna").SetRoles(HouseholdRoles.Member);
        var policy = new ObjectData { Title = "Haftpflicht", Fields = new() { ["insuranceKind"] = "liability", ["insurer"] = "Versicherung AG" }, Locations = new() { ["insurer"] = InsurerId } };
        _api.OnJson("GET /api/auth/me", new MeDto(AnnaUser, "anna@example.test", "Anna", false, HouseholdRoles.Member, Anna, 10))
            .OnJson("GET /api/persons", new List<PersonDto> { new(Anna, "Anna", null, AnnaUser, null) })
            .OnJson("GET /api/objects", new List<ObjectSummaryDto>
            {
                new(BankId, "company", "Verbraucherbank", null, Anna, null, DateTimeOffset.UtcNow, new() { ["industry"] = "bank" }),
                new(InsurerId, "company", "Versicherung AG", null, Anna, null, DateTimeOffset.UtcNow, new() { ["industry"] = "insurance" }),
                new(PolicyId, "insurance", "Haftpflicht", null, Anna, null, DateTimeOffset.UtcNow, new(policy.Fields)) { Locations = new(policy.Locations) },
            })
            .OnJson($"GET /api/objects/{InsurerId}", new ObjectDto(InsurerId, "company", new ObjectData { Title = "Versicherung AG", Fields = new() { ["industry"] = "insurance" } },
                null, Anna, [], CanEdit: true, CanManage: true, Version: 1, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null))
            .OnJson($"GET /api/objects/{InsurerId}/documents", new List<MyDocs.Shared.Documents.DocumentDto>())
            .OnJson($"GET /api/objects/{InsurerId}/tasks", new List<MyDocs.Shared.Tasks.TaskDto>())
            .OnJson($"GET /api/objects/{InsurerId}/comments", new List<MyDocs.Shared.Tasks.CommentDto>())
            .OnJson("GET /api/info", new MyDocs.Shared.AppInfoDto("0.1.0", 100))
            .On("POST /api/objects", request =>
            {
                var sent = (ObjectSaveRequest)((JsonContent)request.Content!).Value!;
                _saved.Add(sent);
                var id = sent.TypeKey == "company" ? Guid.NewGuid() : PolicyId;
                var dto = new ObjectDto(id, sent.TypeKey, sent.Data, sent.OwnerPersonId, sent.ResponsiblePersonId, [], true, true, 1, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(dto) };
            });
    }

    [Fact]
    public void TheInsurerIsChosenFromCompaniesAndANewOneCanBeCreated()
    {
        var popover = Render<MudPopoverProvider>();
        var page = Render<ObjectPage>(p => p.Add(o => o.TypeKey, "insurance"));
        var insurer = page.WaitForElement("input[data-testid=field-insurer]");

        insurer.Input("Ver");
        popover.WaitForAssertion(() => Assert.Equal(3, popover.FindAll(".mud-list-item").Count));
        // Die Versicherung zuerst, obwohl die Bank im Alphabet vorne läge; zuletzt „anlegen“, weil es „Ver“ nicht gibt.
        var items = popover.FindAll(".mud-list-item").Select(i => i.TextContent.Trim()).ToList();
        Assert.StartsWith("Versicherung AG", items[0], StringComparison.Ordinal);
        Assert.StartsWith("Verbraucherbank", items[1], StringComparison.Ordinal);
        Assert.Equal("„Ver“ als Firma anlegen", items[2]);

        page.Find("input[data-testid=field-insurer]").Input("Neue Assekuranz");
        popover.WaitForAssertion(() => Assert.Contains("„Neue Assekuranz“ als Firma anlegen", popover.Markup, StringComparison.Ordinal));
        popover.Find("[data-testid=company-create]").Click();

        page.WaitForAssertion(() => Assert.Single(_saved));
        Assert.Equal(("company", "Neue Assekuranz", "insurance", (Guid?)null, (Guid?)Anna),
            (_saved[0].TypeKey, _saved[0].Data.Title, _saved[0].Data.Get("industry"), _saved[0].OwnerPersonId, _saved[0].ResponsiblePersonId));

        page.Find("input[data-testid=object-title]").Change("Neue Police");
        page.Find("form").Submit();
        page.WaitForAssertion(() => Assert.Equal(2, _saved.Count));
        Assert.Equal("Neue Assekuranz", _saved[1].Data.Get("insurer"));
        Assert.True(_saved[1].Data.Locations.ContainsKey("insurer"));
    }

    /// <summary>Personenfelder (306) bieten Haushalt und Kontakte an; ein neuer Name lässt sich als Kontakt anlegen.</summary>
    [Fact]
    public void APersonIsChosenFromTheHouseholdAndTheContacts()
    {
        var popover = Render<MudPopoverProvider>();
        var page = Render<ObjectPage>(p => p.Add(o => o.TypeKey, "insurance"));
        page.WaitForElement("input[data-testid=field-policyholder]").Input("Ann");
        popover.WaitForAssertion(() => Assert.Equal(2, popover.FindAll(".mud-list-item").Count));
        Assert.StartsWith("Anna", popover.FindAll(".mud-list-item")[0].TextContent.Trim(), StringComparison.Ordinal);
        Assert.Equal("„Ann“ als Kontakt anlegen", popover.FindAll(".mud-list-item")[1].TextContent.Trim());

        popover.Find("[data-testid=contact-create]").Click();
        page.WaitForAssertion(() => Assert.Single(_saved));
        Assert.Equal(("contact", "Ann", "Ann", (Guid?)null), (_saved[0].TypeKey, _saved[0].Data.Title, _saved[0].Data.Get("name"), _saved[0].OwnerPersonId));
    }

    [Fact]
    public void TheCompanyShowsWhereItIsUsed()
    {
        var page = Render<ObjectPage>(p => p.Add(o => o.Id, InsurerId));

        page.WaitForAssertion(() => Assert.Equal("Versicherung (1)", page.Find("[data-testid=linked-group]").TextContent.Trim()));
        var row = page.Find("[data-testid=linked-row]");
        Assert.Equal($"object/{PolicyId}", row.QuerySelector("a")!.GetAttribute("href"));
        Assert.Contains("Versicherer", row.TextContent, StringComparison.Ordinal);
        Assert.Contains("Privathaftpflicht", row.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("Versicherung AG", row.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("Verwendet in", page.Markup, StringComparison.Ordinal);
    }

    /// <summary>Verweise auf Domains (307) nennen den Domainnamen, auch wenn alle Einträge denselben Titel haben.</summary>
    [Fact]
    public void DomainsAreChosenByTheirNameNotByTheirTitle()
    {
        ObjectSummaryDto Domain(Dictionary<string, string> fields) => new(Guid.NewGuid(), "domain", "Domäne", null, Anna, null, DateTimeOffset.UtcNow, fields);
        _api.OnJson("GET /api/objects", new List<ObjectSummaryDto>
        {
            Domain(new() { ["domainName"] = "zebra.example" }), Domain(new() { ["domainName"] = "apfel.example" }), Domain([]),
        });
        var popover = Render<MudPopoverProvider>();
        var page = Render<ObjectPage>(p => p.Add(o => o.TypeKey, "service"));
        page.WaitForElement("input[data-testid=object-title]");

        var select = page.FindComponents<MudSelect<Guid?>>().Single(s => s.Instance.Label == "Domain");
        select.Find(".mud-input-control").MouseDown();
        popover.WaitForAssertion(() => Assert.Equal(["apfel.example", "Domäne", "zebra.example"], popover.FindAll(".mud-list-item").Select(i => i.TextContent.Trim())));
    }

    /// <summary>„Verknüpfungen“ am Server (308): Services mit Port und Adresse, beendete auf Wunsch, „Neu“ mit eingetragenem Server.</summary>
    [Fact]
    public void AServerShowsItsServicesAndCreatesNewOnesWithItselfFilledIn()
    {
        var server = Guid.NewGuid();
        ObjectSummaryDto Service(string title, string state, Dictionary<string, string> fields) => new(Guid.NewGuid(), "service", title, null, Anna, null, DateTimeOffset.UtcNow, fields, state);
        _api.OnJson("GET /api/objects", new List<ObjectSummaryDto>
            {
                new(server, "techDevice", "NAS", null, Anna, null, DateTimeOffset.UtcNow, new() { ["techDeviceKind"] = "server" }, "present"),
                Service("Plex", "active", new() { ["server"] = server.ToString(), ["installKind"] = "dockerCompose", ["ports"] = "32400", ["serviceAddress"] = "plex.example" }),
                Service("Altes Wiki", "ended", new() { ["server"] = server.ToString() }),
                Service("Woanders", "active", []),
            })
            .OnJson($"GET /api/objects/{server}", new ObjectDto(server, "techDevice", new ObjectData { Title = "NAS", Fields = new() { ["techDeviceKind"] = "server" } },
                null, Anna, [], true, true, 1, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, "present"))
            .OnJson($"GET /api/objects/{server}/documents", new List<MyDocs.Shared.Documents.DocumentDto>())
            .OnJson($"GET /api/objects/{server}/tasks", new List<MyDocs.Shared.Tasks.TaskDto>())
            .OnJson($"GET /api/objects/{server}/comments", new List<MyDocs.Shared.Tasks.CommentDto>());
        var popover = Render<MudPopoverProvider>();
        var page = Render<ObjectPage>(p => p.Add(o => o.Id, server));

        page.WaitForAssertion(() => Assert.Equal("Service (1)", page.Find("[data-testid=linked-group]").TextContent.Trim()));
        Assert.Contains("32400 · plex.example", Assert.Single(page.FindAll("[data-testid=linked-row]")).TextContent, StringComparison.Ordinal);
        page.Find("[data-testid=linked-toggle-ended]").Click();
        Assert.Equal("Service (2)", page.Find("[data-testid=linked-group]").TextContent.Trim());
        Assert.Contains("beendet", page.FindAll("[data-testid=linked-row]")[0].TextContent, StringComparison.Ordinal);

        page.Find("[data-testid=linked-new] button").Click();
        popover.WaitForAssertion(() => Assert.Equal(["Netzwerk", "Service"], popover.FindAll(".mud-menu-item").Select(i => i.TextContent.Trim())));
        var target = popover.FindAll(".mud-menu-item")[^1];
        var href = (target.GetAttribute("href") ?? target.QuerySelector("a")?.GetAttribute("href"))!;
        Assert.Equal($"object/new/service?link=server&to={server}", href);

        var navigation = Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
        navigation.NavigateTo(href);
        var form = Render<ObjectPage>(p => p.Add(o => o.TypeKey, "service"));
        form.WaitForElement("input[data-testid=object-title]").Change("Wiki");
        form.Find("form").Submit();
        form.WaitForAssertion(() => Assert.Equal(server.ToString(), Assert.Single(_saved).Data.Get("server")));
    }

    [Fact]
    public void ALinkAlsoSetsTheChoiceItsFieldDependsOnAndIgnoresHiddenFields()
    {
        var car = new ObjectSummaryDto(Guid.NewGuid(), "vehicle", "Auto", null, null, null, default, []);
        var insurance = MyDocsCatalog.Find("insurance")!;
        var data = new ObjectData();
        EntryLinks.Set(data, insurance.Field("vehicle")!, car);
        Assert.Equal(("car", car.Id.ToString()), (data.Get("insuranceKind"), data.Get("vehicle")));

        var policy = new ObjectSummaryDto(Guid.NewGuid(), "insurance", "KFZ", null, null, null, default, new(data.Fields));
        Assert.Equal("vehicle", Assert.Single(EntryLinks.Between(policy, car.Id)).Key);
        policy.Fields["insuranceKind"] = "liability";
        Assert.Empty(EntryLinks.Between(policy, car.Id));
        Assert.Empty(EntryLinks.To("taxYear"));
    }
}
