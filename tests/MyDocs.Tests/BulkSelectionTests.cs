using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MyDocs.ApiClient;
using MyDocs.Shared;
using MyDocs.Shared.Auth;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;
using MyDocs.Shared.Tasks;
using MyDocs.UI;
using MyDocs.UI.Components;
using MyDocs.UI.Pages;

namespace MyDocs.Tests;

/// <summary>Mehrfachauswahl in Listen: gemeinsam bearbeiten ändert nur angekreuzte Felder, gelöscht wird nur Sichtbares nach Abfrage.</summary>
public sealed class BulkSelectionTests : BunitContext
{
    private static readonly Guid Anna = Guid.NewGuid();
    private static readonly Guid ObjectId = Guid.NewGuid();
    private readonly FakeApi _api = new();

    public BulkSelectionTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
        AddAuthorization().SetAuthorized("Anna").SetRoles(HouseholdRoles.Member);
        _api.OnJson("GET /api/info", new AppInfoDto("0.1.0", 100))
            .OnJson("GET /api/auth/me", new MeDto(Guid.NewGuid(), "anna@example.test", "Anna", false, HouseholdRoles.Member, Anna, 10))
            .OnJson("GET /api/persons", new List<PersonDto> { new(Anna, "Anna", null, Guid.NewGuid(), null) });
    }

    private static DocumentDto Document(string title, bool canEdit = true) =>
        new(Guid.NewGuid(), title, new DateOnly(2026, 1, 15), "Notiz", [new(1, $"{title}.pdf", "application/pdf", 1000, DateTimeOffset.UtcNow, "Anna")],
            [ObjectId], canEdit, DateTimeOffset.UtcNow, null) { Kind = "policy", TaxYear = 2025, TaxCategory = TaxCategories.Other };

    private static void SwitchOn<T>(IRenderedComponent<T> list)
        where T : Microsoft.AspNetCore.Components.IComponent => list.WaitForElement("[data-testid=selection-bar] input").Change(true);

    [Fact]
    public void EditingSeveralDocumentsChangesOnlyTickedFields()
    {
        var first = Document("Eins");
        var second = Document("Zwei");
        var foreign = Document("Fremd", canEdit: false);
        var requests = new List<DocumentUpdateRequest>();
        _api.OnJson($"GET /api/objects/{ObjectId}/documents", new List<DocumentDto> { first, second, foreign });
        foreach (var document in new[] { first, second })
        {
            _api.OnJson($"GET /api/documents/{document.Id}", document).On($"PUT /api/documents/{document.Id}", request =>
            {
                requests.Add(request.Content!.ReadFromJsonAsync<DocumentUpdateRequest>().GetAwaiter().GetResult()!);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(document) };
            });
        }

        var provider = Render<MudDialogProvider>();
        var list = Render<DocumentList>(p => p.Add(d => d.ObjectId, ObjectId).Add(d => d.CanEdit, true));
        list.WaitForElement("[data-testid=selection-bar]");
        Assert.Empty(list.FindAll("[data-testid=select-row]"));
        SwitchOn(list);
        // Nur was man ändern darf, lässt sich ankreuzen.
        Assert.Equal(2, list.FindAll("tr.mydocs-document-row input[type=checkbox]").Count);
        list.FindAll("[data-testid=selection-bar] input")[1].Change(true);
        Assert.Contains("2 ausgewählt", list.Find("[data-testid=select-count]").TextContent, StringComparison.Ordinal);

        list.Find("[data-testid=bulk-edit]").Click();
        Assert.True(provider.WaitForElement("[data-testid=bulk-save]").HasAttribute("disabled"));
        provider.FindAll(".mud-dialog input[type=checkbox]")[0].Change(true);
        provider.WaitForElement("input[data-testid=bulk-title]").Input("Police");
        provider.WaitForAssertion(() => Assert.False(provider.Find("[data-testid=bulk-save]").HasAttribute("disabled")));
        provider.Find("[data-testid=bulk-save]").Click();

        list.WaitForAssertion(() => Assert.Equal(2, requests.Count));
        Assert.All(requests, r => Assert.Equal(
            new DocumentUpdateRequest("Police", new DateOnly(2026, 1, 15), "Notiz") { Kind = "policy", TaxYear = 2025, TaxCategory = TaxCategories.Other }, r));
        list.WaitForAssertion(() => Assert.Empty(list.FindAll("[data-testid=select-count]")));
    }

    [Fact]
    public void DeletingLeavesFilteredRowsAloneAndAsksFirst()
    {
        var first = Document("Eins");
        var second = Document("Zwei");
        _api.OnJson($"GET /api/objects/{ObjectId}/documents", new List<DocumentDto> { first, second })
            .On($"DELETE /api/documents/{first.Id}", _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var provider = Render<MudDialogProvider>();
        var list = Render<DocumentList>(p => p.Add(d => d.ObjectId, ObjectId).Add(d => d.CanEdit, true));
        SwitchOn(list);
        list.FindAll("[data-testid=selection-bar] input")[1].Change(true);
        list.Find("[data-testid=document-filter-toggle]").Click();
        list.WaitForElement("input[data-testid=document-filter-title], [data-testid=document-filter-title] input").Input("Eins");
        list.WaitForAssertion(() => Assert.Contains("1 ausgewählt", list.Find("[data-testid=select-count]").TextContent, StringComparison.Ordinal));

        list.Find("[data-testid=bulk-delete]").Click();
        provider.WaitForElement(".mud-message-box");
        Assert.DoesNotContain(_api.Calls, c => c.StartsWith("DELETE", StringComparison.Ordinal));
        provider.FindAll(".mud-message-box button").Single(b => b.TextContent.Trim() == "Löschen").Click();

        list.WaitForAssertion(() => Assert.Contains($"DELETE /api/documents/{first.Id}", _api.Calls));
        Assert.DoesNotContain($"DELETE /api/documents/{second.Id}", _api.Calls);
    }

    [Fact]
    public void InSelectionModeARowClickTicksTheEntryInsteadOfOpeningIt()
    {
        _api.OnJson("GET /api/objects", new List<ObjectSummaryDto> { new(ObjectId, "insurance", "Haftpflicht", null, Anna, null, DateTimeOffset.UtcNow, []) });
        var navigation = Services.GetRequiredService<Bunit.TestDoubles.BunitNavigationManager>();
        var page = Render<AreaPage>(p => p.Add(a => a.Number, 4));
        SwitchOn(page);

        page.Find("[data-testid=objects] tbody tr").Click();

        page.WaitForAssertion(() => Assert.Contains("1 ausgewählt", page.Markup, StringComparison.Ordinal));
        Assert.Empty(navigation.History);
        Assert.NotEmpty(page.FindAll("[data-testid=bulk-edit-objects]"));
    }

    [Fact]
    public void SeveralTasksAreDiscardedButClosedOnesKeepTheirResult()
    {
        TaskDto Task(string title, string state) => new(Guid.NewGuid(), TaskKinds.Task, title, null, Anna, null, TaskPriorities.Normal, state, null, null, null, [], true,
            DateTimeOffset.UtcNow, "Anna", null, null, 1);
        var open = Task("Offen", TaskStates.Open);
        var done = Task("Fertig", TaskStates.Done);
        _api.OnJson("GET /api/objects", new List<ObjectSummaryDto>()).OnJson("GET /api/tasks", new List<TaskDto> { open, done })
            .OnJson($"POST /api/tasks/{open.Id}/state", open with { State = TaskStates.Discarded });
        var provider = Render<MudDialogProvider>();
        var page = Render<TasksPage>();
        page.WaitForElement("[data-testid=selection-bar]");
        SwitchOn(page);
        page.FindAll("[data-testid=selection-bar] input")[1].Change(true);

        page.Find("[data-testid=bulk-delete]").Click();
        provider.WaitForElement(".mud-message-box");
        provider.FindAll(".mud-message-box button").Single(b => b.TextContent.Trim() == "Verwerfen").Click();

        page.WaitForAssertion(() => Assert.Contains($"POST /api/tasks/{open.Id}/state", _api.Calls));
        Assert.DoesNotContain($"POST /api/tasks/{done.Id}/state", _api.Calls);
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
