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

/// <summary>Firmen in der Oberfläche (284): Auswahl im Firmenfeld, Anlegen aus der Auswahl, „Verwendet in“.</summary>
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

        page.WaitForAssertion(() => Assert.Contains("Verwendet in", page.Find("[data-testid=datasheet]").TextContent, StringComparison.Ordinal));
        Assert.Contains("Haftpflicht", page.Find("[data-testid=datasheet]").TextContent, StringComparison.Ordinal);
    }
}
