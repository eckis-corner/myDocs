using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MyDocs.ApiClient;
using MyDocs.Shared.Auth;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;
using MyDocs.UI;
using MyDocs.UI.Pages;

namespace MyDocs.Tests;

public sealed class ObjectPageTests : BunitContext
{
    private static readonly Guid Anna = Guid.NewGuid();
    private static readonly Guid AnnaUser = Guid.NewGuid();
    private static readonly Guid PolicyId = Guid.NewGuid();
    private readonly FakeApi _api = new();

    public ObjectPageTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
        AddAuthorization().SetAuthorized("Anna").SetRoles(HouseholdRoles.Member);
        var fields = new Dictionary<string, string> { ["insuranceKind"] = "liability", ["insurer"] = "HUK", ["premium"] = "65.5", ["frequency"] = "yearly" };
        _api.OnJson("GET /api/auth/me", new MeDto(AnnaUser, "anna@example.test", "Anna", false, HouseholdRoles.Member, Anna, 10))
            .OnJson("GET /api/persons", new List<PersonDto> { new(Anna, "Anna", null, AnnaUser, null) })
            .OnJson("GET /api/objects", new List<ObjectSummaryDto> { new(PolicyId, "insurance", "Haftpflicht", null, Anna, null, DateTimeOffset.UtcNow, fields) })
            .OnJson($"GET /api/objects/{PolicyId}", new ObjectDto(PolicyId, "insurance", new ObjectData { Title = "Haftpflicht", Fields = new(fields) }, null, Anna, [],
                CanEdit: true, CanManage: true, Version: 7, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, LifecycleState: "active"))
            .OnJson($"GET /api/objects/{PolicyId}/documents", new List<MyDocs.Shared.Documents.DocumentDto>())
            .OnJson("GET /api/info", new MyDocs.Shared.AppInfoDto("0.1.0", 100))
            .OnJson($"GET /api/objects/{PolicyId}/tasks", new List<MyDocs.Shared.Tasks.TaskDto>())
            .OnJson($"GET /api/objects/{PolicyId}/comments", new List<MyDocs.Shared.Tasks.CommentDto>());
    }

    [Fact]
    public async Task TechAreaShowsSortsAndFiltersByKind()
    {
        ObjectSummaryDto Item(string type, string title, params (string Key, string Value)[] fields) =>
            new(Guid.NewGuid(), type, title, null, null, null, DateTimeOffset.UtcNow, fields.ToDictionary(f => f.Key, f => f.Value));
        _api.OnJson("GET /api/objects", new List<ObjectSummaryDto>
        {
            Item("techDevice", "Alpha", ("techDeviceKind", "tv"), ("makeModel", "LG C4")),
            Item("techDevice", "Beta", ("techDeviceKind", "server")),
            Item("network", "Gamma", ("networkKind", "home")),
            Item("service", "Delta", ("ports", "32400")),
        });
        var page = Render<AreaPage>(p => p.Add(a => a.Number, 17));
        page.WaitForElement("[data-testid=row-kind]");
        List<string> Kinds() => [.. page.FindAll("[data-testid=row-kind]").Select(c => c.FirstChild!.TextContent.Trim())];
        var select = page.FindComponents<MudSelect<string>>().Single();

        Assert.Equal(["Fernseher / Beamer", "Server / NAS", "Service", "Heimnetz"], Kinds());
        Assert.Contains("Technikgerät", page.FindAll("[data-testid=row-kind]")[0].TextContent, StringComparison.Ordinal);

        page.FindAll("[data-testid=objects] th .mud-table-sort-label").Single(l => l.TextContent.Trim() == "Art").Click();
        page.WaitForAssertion(() => Assert.Equal(["Fernseher / Beamer", "Heimnetz", "Server / NAS", "Service"], Kinds()));

        await page.InvokeAsync(() => select.Instance.ValueChanged.InvokeAsync("techDevice"));
        page.WaitForAssertion(() => Assert.Equal(["Fernseher / Beamer", "Server / NAS"], Kinds()));
        await page.InvokeAsync(() => select.Instance.ValueChanged.InvokeAsync("techDevice/server"));
        page.WaitForAssertion(() => Assert.Equal(["Server / NAS"], Kinds()));
        await page.InvokeAsync(() => select.Instance.ValueChanged.InvokeAsync("service"));
        page.WaitForAssertion(() => Assert.Equal(["Service"], Kinds()));
    }

    [Fact]
    public void TheAreaListsItsObjectsWithTheirDetails()
    {
        var page = Render<AreaPage>(p => p.Add(a => a.Number, 4));

        page.WaitForAssertion(() => Assert.Contains("Haftpflicht", page.Markup, StringComparison.Ordinal));
        // Versicherungen: „Angaben“ aufgeteilt in Art und Versicherer (283), ohne die Spalte mit der Art des Eintrags.
        Assert.Equal("Privathaftpflicht", page.Find("[data-testid=row-insuranceKind]").TextContent.Trim());
        Assert.Equal("HUK", page.Find("[data-testid=row-insurer]").TextContent.Trim());
        var headers = page.FindAll("[data-testid=objects] th").Select(h => h.TextContent.Trim()).ToList();
        Assert.Contains("Art", headers);
        Assert.Contains("Versicherer", headers);
        Assert.DoesNotContain("Angaben", headers);
        Assert.Contains("Haushalt", page.Markup, StringComparison.Ordinal);
        Assert.Equal("Anna", page.Find("[data-testid=object-row-responsible]").TextContent.Trim());
        Assert.NotEmpty(page.FindAll("[data-testid=new-object]"));
    }

    /// <summary>Beendete Verträge und Abos stehen im Archiv statt in der Liste (309), gekündigte und ruhende bleiben.</summary>
    [Fact]
    public void EndedContractsAreInTheArchive()
    {
        ObjectSummaryDto Contract(string title, string state) => new(Guid.NewGuid(), "contract", title, null, Anna, null, DateTimeOffset.UtcNow, [], state);
        var ended = Contract("Fitnessstudio", LifecycleStates.Ended);
        _api.OnJson("GET /api/objects", new List<ObjectSummaryDto>
            {
                Contract("Strom", LifecycleStates.Active), ended, Contract("Zeitung", LifecycleStates.Cancelled), Contract("Verein", LifecycleStates.Paused),
            })
            .OnJson("GET /api/objects?archived=true", new List<ObjectSummaryDto> { ended });
        var page = Render<AreaPage>(p => p.Add(a => a.Number, 5));

        page.WaitForAssertion(() => Assert.Contains("Strom", page.Find("[data-testid=objects]").TextContent, StringComparison.Ordinal));
        var list = page.Find("[data-testid=objects]").TextContent;
        Assert.DoesNotContain("Fitnessstudio", list, StringComparison.Ordinal);
        Assert.Contains("Zeitung", list, StringComparison.Ordinal);
        Assert.Contains("ruhend", list, StringComparison.Ordinal);

        page.Find("[data-testid=list-view-archive]").Click();
        page.WaitForAssertion(() => Assert.Contains("Fitnessstudio", page.Find("[data-testid=archive]").TextContent, StringComparison.Ordinal));
    }

    [Fact]
    public void TheObjectPageShowsTheDatasheet()
    {
        var page = Render<ObjectPage>(p => p.Add(o => o.Id, PolicyId));

        page.WaitForAssertion(() => Assert.Contains("65,50 €", page.Find("[data-testid=datasheet]").TextContent, StringComparison.Ordinal));
        Assert.Contains("jährlich", page.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Haushalt", page.Find("[data-testid=datasheet-owner]").TextContent.Trim());
        Assert.NotEmpty(page.FindAll("[data-testid=object-edit]"));
        Assert.Contains("aktiv", page.Find("[data-testid=lifecycle-chip]").TextContent, StringComparison.Ordinal);
        Assert.NotEmpty(page.FindAll("[data-testid=lifecycle-change]"));
        Assert.NotEmpty(page.FindAll("[data-testid=object-task-new]"));
    }

    /// <summary>Duplizieren (304): „Neu“ mit allen Angaben; die Preisliste bleibt beim Original, der Ausschluss aus myLife gilt weiter.</summary>
    [Fact]
    public void DuplicatingOpensNewWithAllDetails()
    {
        var sourceId = Guid.NewGuid();
        var createdId = Guid.NewGuid();
        var company = Guid.NewGuid();
        var otherPerson = Guid.NewGuid();
        var data = new ObjectData
        {
            Title = "Strom", Notes = "Notiz", ExpiresOn = new DateOnly(2027, 3, 31), ReminderWeeks = 4, Locations = new() { ["provider"] = company },
            Fields = new() { ["contractKind"] = "electricity", ["provider"] = "Stadtwerke", ["customerNumber"] = "K-1", ["cost"] = "80" },
            Prices = [new PriceEntry(new DateOnly(2024, 1, 1), 70), new PriceEntry(new DateOnly(2025, 1, 1), 80)],
        };
        // Ein privater Eintrag von jemand anderem, mit Anna geteilt: nur lesen, aber duplizieren geht.
        ObjectDto Dto(Guid id, ObjectData content, Guid? owner, Guid? responsible) => new(id, "contract", content, owner, responsible, [], CanEdit: false, CanManage: false, Version: 1,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, LifecycleState: "ended");
        ObjectSaveRequest? sent = null;
        _api.OnJson($"GET /api/objects/{sourceId}", Dto(sourceId, data, otherPerson, otherPerson) with { MyLife = false })
            .OnJson($"GET /api/objects/{sourceId}/documents", new List<MyDocs.Shared.Documents.DocumentDto>())
            .OnJson($"GET /api/objects/{sourceId}/tasks", new List<MyDocs.Shared.Tasks.TaskDto>())
            .OnJson($"GET /api/objects/{sourceId}/comments", new List<MyDocs.Shared.Tasks.CommentDto>())
            .OnJson($"PUT /api/objects/{createdId}/mylife", new { })
            .On("POST /api/objects", request =>
            {
                sent = (ObjectSaveRequest)((JsonContent)request.Content!).Value!;
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(Dto(createdId, sent.Data, sent.OwnerPersonId, sent.ResponsiblePersonId)) };
            });
        var navigation = Services.GetRequiredService<NavigationManager>();

        var original = Render<ObjectPage>(p => p.Add(o => o.Id, sourceId));
        var target = original.WaitForElement("[data-testid=object-duplicate]").GetAttribute("href")!;
        Assert.Equal($"object/new/contract?copy={sourceId}", target);

        navigation.NavigateTo(target);
        var page = Render<ObjectPage>(p => p.Add(o => o.TypeKey, "contract"));
        Assert.Equal("Strom", page.WaitForElement("input[data-testid=object-title]").GetAttribute("value"));
        Assert.Contains("Strom", page.Find("[data-testid=object-copy-of]").TextContent, StringComparison.Ordinal);
        page.Find("input[data-testid=object-title]").Change("Strom Garage");
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.EndsWith($"/object/{createdId}", navigation.Uri, StringComparison.Ordinal));
        Assert.NotNull(sent);
        Assert.Equal(("Strom Garage", "Notiz", new DateOnly(2027, 3, 31), 4), (sent.Data.Title, sent.Data.Notes, sent.Data.ExpiresOn, sent.Data.ReminderWeeks));
        Assert.Equal(("K-1", "Stadtwerke", company), (sent.Data.Get("customerNumber"), sent.Data.Get("provider"), sent.Data.Locations["provider"]));
        Assert.Empty(sent.Data.Prices);
        Assert.Equal(((Guid?)Anna, (Guid?)Anna, 0u), (sent.OwnerPersonId, sent.ResponsiblePersonId, sent.Version));
        Assert.Contains($"PUT /api/objects/{createdId}/mylife", _api.Calls);
    }

    [Fact]
    public void ValidationErrorsAreShownAtTheField()
    {
        _api.OnJson("POST /api/objects", new ObjectValidationProblem(ObjectErrors.Invalid, new() { ["insurer"] = "required" }), HttpStatusCode.BadRequest);
        var page = Render<ObjectPage>(p => p.Add(o => o.TypeKey, "insurance"));

        page.WaitForElement("input[data-testid=object-title]").Change("Neue Police");
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Contains("Pflichtfeld", page.Markup, StringComparison.Ordinal));
        Assert.Contains("POST /api/objects", _api.Calls);
    }

    [Fact]
    public void ATypeOnlyKeptInMyLifeIsNotOffered()
    {
        var page = Render<ObjectPage>(p => p.Add(o => o.TypeKey, "funeral"));

        page.WaitForAssertion(() => Assert.Contains("gibt es nicht", page.Markup, StringComparison.Ordinal));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _api.Dispose();
        }

        base.Dispose(disposing);
    }
}
