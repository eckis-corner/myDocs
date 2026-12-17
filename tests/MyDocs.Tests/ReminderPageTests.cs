using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MyDocs.ApiClient;
using MyDocs.Shared.Auth;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;
using MyDocs.Shared.Tasks;
using MyDocs.UI;
using MyDocs.UI.Components;
using MyDocs.UI.Pages;
using MyDocs.UI.Services;

namespace MyDocs.Tests;

/// <summary>Oberfläche der Wiedervorlage von Dateien (266–269).</summary>
public sealed class ReminderPageTests : BunitContext
{
    private static readonly Guid Anna = Guid.NewGuid();
    private static readonly Guid Bea = Guid.NewGuid();
    private readonly FakeApi _api = new();
    private readonly List<DocumentReminderRequest> _saved = [];

    public ReminderPageTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
        AddAuthorization().SetAuthorized("Anna").SetRoles(HouseholdRoles.Member);
        _api.OnJson("GET /api/auth/me", new MeDto(Guid.NewGuid(), "anna@example.test", "Anna", false, HouseholdRoles.Member, Anna, 10))
            .OnJson("GET /api/persons", new List<PersonDto> { new(Anna, "Anna", null, Guid.NewGuid(), null), new(Bea, "Bea", null, Guid.NewGuid(), null) })
            .OnJson("GET /api/objects", new List<ObjectSummaryDto>())
            .OnJson("GET /api/tasks", new List<TaskDto>());
    }

    private static DocumentDto Document(string title, DocumentReminderDto? reminder = null) =>
        new(Guid.NewGuid(), title, null, null, [new(1, $"{title}.pdf", "application/pdf", 10, DateTimeOffset.Now, "Anna") { Processing = ProcessingStates.Done }], [], true, DateTimeOffset.Now, null)
        {
            Reminder = reminder,
        };

    private void Serve(DocumentDto document) => _api.OnJson($"GET /api/documents/{document.Id}", document).On($"PUT /api/documents/{document.Id}/reminder", request =>
    {
        _saved.Add(request.Content!.ReadFromJsonAsync<DocumentReminderRequest>().GetAwaiter().GetResult()!);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(document) };
    });

    private Task<bool> EditAsync(IRenderedComponent<MudDialogProvider> provider, params Guid[] ids)
    {
        Task<bool> result = null!;
        provider.InvokeAsync(() => { result = Services.GetRequiredService<ReminderEditor>().EditAsync(ids); });
        return result;
    }

    [Fact]
    public async Task TheDialogSavesAQuickChoiceForTheCurrentPerson()
    {
        await Services.GetRequiredService<SessionService>().GetAuthenticationStateAsync();
        var document = Document("Befund");
        Serve(document);
        _api.OnJson("POST /api/documents/reminder-options", new ReminderOptionsDto([Anna], 0));
        var provider = Render<MudDialogProvider>();

        var result = EditAsync(provider, document.Id);
        Assert.True(provider.WaitForElement("[data-testid=reminder-save]").HasAttribute("disabled"));
        Assert.Empty(provider.FindAll("[data-testid=reminder-remove]"));
        provider.Find("[data-testid=reminder-quick-month]").Click();
        provider.Find("input[data-testid=reminder-note]").Change("Antwort da?");
        provider.WaitForAssertion(() => Assert.False(provider.Find("[data-testid=reminder-save]").HasAttribute("disabled")));
        provider.Find("[data-testid=reminder-save]").Click();

        Assert.True(await result);
        Assert.Equal(new DocumentReminderRequest(DateOnly.FromDateTime(DateTime.Today.AddMonths(1)), null, Anna, "Antwort da?"), Assert.Single(_saved));
    }

    [Fact]
    public async Task SeveralFilesAreWarnedAboutAndRemovedTogether()
    {
        var (first, second) = (Document("A"), Document("B"));
        Serve(first);
        Serve(second);
        _api.OnJson("POST /api/documents/reminder-options", new ReminderOptionsDto([Anna, Bea], 1));
        var provider = Render<MudDialogProvider>();

        var result = EditAsync(provider, first.Id, second.Id);
        Assert.Contains("1 von 2 Dateien", provider.WaitForElement("[data-testid=reminder-replaces]").TextContent, StringComparison.Ordinal);
        provider.Find("[data-testid=reminder-remove]").Click();

        Assert.True(await result);
        Assert.Equal(2, _saved.Count);
        Assert.All(_saved, r => Assert.Null(r.On));
    }

    [Fact]
    public void TheTasksPageListsPlannedReminders()
    {
        var inbox = Guid.NewGuid();
        var entry = Guid.NewGuid();
        _api.OnJson("GET /api/documents/reminders", new List<PlannedReminderDto>
        {
            new(Guid.NewGuid(), "Befund", "D-000001", new(new DateOnly(2027, 3, 1), 12, Bea, "Kontrolle"), true, entry, "Krankenkasse", "insurance"),
            new(inbox, "Scan", "D-000002", new(new DateOnly(2027, 4, 1), null, Anna, null), false, null, null, null),
        });

        var page = Render<TasksPage>();

        var planned = page.WaitForElement("[data-testid=planned-reminders]");
        Assert.Contains("01.03.2027 · alle 12 Monate", planned.TextContent, StringComparison.Ordinal);
        Assert.Contains("Bea", planned.TextContent, StringComparison.Ordinal);
        Assert.Equal([$"object/{entry}", $"inbox?document={inbox}"], planned.QuerySelectorAll("a").Select(a => a.GetAttribute("href")!));
        Assert.Single(page.FindAll("[data-testid=planned-reminder-edit]"));
    }

    [Fact]
    public void AReaderInChargeCanCloseButNotChange()
    {
        var task = new TaskDto(Guid.NewGuid(), TaskKinds.Document, "Datei wieder ansehen", null, Anna, DateOnly.FromDateTime(DateTime.Today), TaskPriorities.Normal, TaskStates.Open,
            null, null, null, [], false, DateTimeOffset.UtcNow, "myDocs", null, null, 1) { TitleKey = "document", MayClose = true, Document = new(Guid.NewGuid(), "Befund", Guid.NewGuid()) };
        _api.OnJson("GET /api/tasks", new List<TaskDto> { task }).OnJson($"GET /api/tasks/{task.Id}/comments", new List<CommentDto>());
        var page = Render<TasksPage>();
        var provider = Render<MudDialogProvider>();
        page.WaitForAssertion(() => Assert.Equal("Befund", page.Find("[data-testid=task-document]").TextContent));

        page.Find("[data-testid=tasks] tbody tr").Click();
        provider.WaitForElement("[data-testid=task-close]").Click();

        // Kein Pflichtergebnis (267), und die Angaben bleiben gesperrt.
        Assert.False(provider.WaitForElement("[data-testid=task-done]").HasAttribute("disabled"));
        Assert.Empty(provider.FindAll("[data-testid=task-outcome]"));
        Assert.Empty(provider.FindAll("[data-testid=task-save]"));
        Assert.Equal("Befund", provider.Find("[data-testid=task-dialog-document]").TextContent);
    }

    [Fact]
    public void TheDocumentListShowsTheReminder()
    {
        var entry = Guid.NewGuid();
        _api.OnJson($"GET /api/objects/{entry}/documents", new List<DocumentDto>
        {
            Document("Geplant", new(new DateOnly(2027, 3, 1), 1, Anna, "Kontrolle")),
            Document("Fällig", new(new DateOnly(2026, 12, 1), null, Anna, null) { TaskOpen = true }),
        });

        var list = Render<DocumentList>(p => p.Add(d => d.ObjectId, entry).Add(d => d.CanEdit, true));

        list.WaitForAssertion(() => Assert.Equal(["Wiedervorlage 01.03.2027 · jeden Monat: Kontrolle", "Wiedervorlage fällig 01.12.2026"],
            list.FindAll("[data-testid=document-reminder]").Select(e => e.TextContent.Trim())));
    }

    [Fact]
    public void SelectedFilesGetAReminderTogether()
    {
        var entry = Guid.NewGuid();
        var (first, second) = (Document("A"), Document("B"));
        Serve(first);
        Serve(second);
        _api.OnJson($"GET /api/objects/{entry}/documents", new List<DocumentDto> { first, second })
            .OnJson("POST /api/documents/reminder-options", new ReminderOptionsDto([Anna], 0));
        var provider = Render<MudDialogProvider>();
        var list = Render<DocumentList>(p => p.Add(d => d.ObjectId, entry).Add(d => d.CanEdit, true));
        list.WaitForElement("[data-testid=selection-bar] input").Change(true);
        list.FindAll("[data-testid=selection-bar] input")[1].Change(true);

        list.Find("[data-testid=bulk-reminder]").Click();
        provider.WaitForElement("[data-testid=reminder-quick-year]").Click();
        provider.Find("[data-testid=reminder-save]").Click();

        list.WaitForAssertion(() => Assert.Equal(2, _saved.Count));
        Assert.All(_saved, r => Assert.Equal(DateOnly.FromDateTime(DateTime.Today.AddYears(1)), r.On));
    }

    [Fact]
    public void TheCalendarSwitchIsOffAndSavesTheChoice()
    {
        MyDocs.Shared.Payments.CalendarFeedOptions? sent = null;
        _api.OnJson("GET /api/account/calendar", new MyDocs.Shared.Payments.CalendarFeedDto(true, DateTimeOffset.Now, new(), null))
            .On("PUT /api/account/calendar", request =>
            {
                sent = request.Content!.ReadFromJsonAsync<MyDocs.Shared.Payments.CalendarFeedOptions>().GetAwaiter().GetResult();
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new MyDocs.Shared.Payments.CalendarFeedDto(true, DateTimeOffset.Now, sent!, null)) };
            });
        var page = Render<MyDocs.UI.Pages.Account.CalendarPage>();

        page.WaitForElement("input[data-testid=calendar-reminders], [data-testid=calendar-reminders] input").Change(true);

        page.WaitForAssertion(() => Assert.True(sent?.Reminders));
        Assert.True(sent!.Cancellations);
    }

    [Fact]
    public async Task TheInboxSavesAReminderWithoutAssigning()
    {
        await Services.GetRequiredService<SessionService>().GetAuthenticationStateAsync();
        var item = new InboxItemDto(Guid.NewGuid(), "Scan", null, null, DocumentSources.Scan, null, false, DateTimeOffset.Now,
            new DocumentVersionDto(1, "Scan.pdf", "application/pdf", 1, DateTimeOffset.Now, "Anna") { Processing = ProcessingStates.Done }, null);
        _api.OnJson("GET /api/inbox", new List<InboxItemDto> { item });
        Serve(Document("Scan") with { Id = item.Id });

        var page = Render<InboxPage>();
        page.WaitForElement("input[data-testid=inbox-reminder], [data-testid=inbox-reminder] input").Change(true);
        page.WaitForElement("[data-testid=reminder-quick-week]").Click();
        page.Find("[data-testid=inbox-reminder-save]").Click();

        page.WaitForAssertion(() => Assert.Equal(new DocumentReminderRequest(DateOnly.FromDateTime(DateTime.Today.AddDays(7)), null, Anna), Assert.Single(_saved)));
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
