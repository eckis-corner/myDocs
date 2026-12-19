using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.ApiClient;
using MyDocs.Shared.Auth;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;
using MyDocs.UI;
using MyDocs.UI.Components;
using MyDocs.UI.Pages;
using MyDocs.UI.Services;

namespace MyDocs.Tests;

/// <summary>Desktop-Plattform für Oberflächentests: nur das Offline-Lesen (251) tut etwas.</summary>
internal sealed class FakeOfflineDesktop : IDesktopPlatform
{
    public List<OfflineInfo> Entries { get; } = [];

    public List<(Guid Id, bool Available)> Marks { get; } = [];

    public string? OfflineError { get; set; }

    public IReadOnlyList<OfflineInfo> OfflineEntries => Entries;

    public DateTimeOffset? OfflineSyncedAt { get; set; }

    public event Action? OfflineChanged;

    public event Action? CheckoutsChanged { add { } remove { } }

    public bool IsAvailableOffline(Guid objectId) => Entries.Any(e => e.ObjectId == objectId);

    public Task SetAvailableOfflineAsync(Guid objectId, bool available)
    {
        Marks.Add((objectId, available));
        Entries.RemoveAll(e => e.ObjectId == objectId);
        if (available)
        {
            Entries.Add(new OfflineInfo(objectId, "Haftpflicht", "insurance", 1, 2048));
        }

        OfflineChanged?.Invoke();
        return Task.CompletedTask;
    }

    public Task<bool> SyncOfflineAsync() => Task.FromResult(OfflineError is null);

    public IReadOnlyList<CheckoutInfo> Checkouts => [];

    public string? InboxFolder => null;

    public string ResourceUrl(string apiPath) => "mydocs://local/" + apiPath;

    public Task OpenAsync(Guid documentId, int? version, string fileName) => Task.CompletedTask;

    public List<(string Path, string FileName)> Opened { get; } = [];

    public Task OpenResourceAsync(string apiPath, string fileName)
    {
        Opened.Add((apiPath, fileName));
        return Task.CompletedTask;
    }

    public List<string> Downloads { get; } = [];

    public Exception? DownloadError { get; set; }

    public string? Shown { get; private set; }

    public Task<string> DownloadAsync(string apiPath)
    {
        Downloads.Add(apiPath);
        return DownloadError is { } error ? Task.FromException<string>(error) : Task.FromResult(Path.Combine("Downloads", "Police (2).pdf"));
    }

    public void ShowInFolder(string path) => Shown = path;

    public Task DisconnectAsync() => Task.CompletedTask;

    public void ShowConnect()
    {
    }

    public Task EditAsync(Guid documentId, Guid? entryId = null) => Task.CompletedTask;

    public Task<bool> CheckInAsync(Guid documentId) => Task.FromResult(true);

    public Task DiscardAsync(Guid documentId) => Task.CompletedTask;

    public Task<bool> ChooseInboxFolderAsync() => Task.FromResult(false);

    public void ClearInboxFolder()
    {
    }
}

/// <summary>Offline lesen in der Oberfläche (251): Schalter am Eintrag, Liste und Datenblatt ohne Router.</summary>
public sealed class OfflinePageTests : BunitContext
{
    private static readonly Guid Anna = Guid.NewGuid();
    private static readonly Guid AnnaUser = Guid.NewGuid();
    private static readonly Guid PolicyId = Guid.NewGuid();
    private readonly FakeApi _api = new();
    private readonly FakeOfflineDesktop _desktop = new();

    public OfflinePageTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
        AddAuthorization().SetAuthorized("Anna").SetRoles(HouseholdRoles.Member);
        var fields = new Dictionary<string, string> { ["insuranceKind"] = "liability", ["insurer"] = "HUK" };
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
    public void InTheBrowserThereIsNoOfflineSwitch()
    {
        var page = Render<ObjectPage>(p => p.Add(o => o.Id, PolicyId));

        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("[data-testid=object-edit]")));
        Assert.Empty(page.FindAll("[data-testid=object-offline]"));
    }

    [Fact]
    public void TheDesktopClientMarksAnEntryAndListsIt()
    {
        Services.AddSingleton<IDesktopPlatform>(_desktop);
        var page = Render<ObjectPage>(p => p.Add(o => o.Id, PolicyId));

        page.WaitForElement("[data-testid=object-offline]").Click();
        page.WaitForAssertion(() => Assert.Equal([(PolicyId, true)], _desktop.Marks));
        page.WaitForAssertion(() => Assert.Equal("true", page.Find("[data-testid=object-offline]").GetAttribute("aria-pressed")));

        _desktop.OfflineSyncedAt = new DateTimeOffset(2026, 12, 1, 9, 30, 0, TimeSpan.Zero);
        var list = Render<OfflineEntriesPage>();
        var row = Assert.Single(list.FindAll("[data-testid=offline-row]"));
        Assert.Contains("Haftpflicht", row.TextContent, StringComparison.Ordinal);
        Assert.Contains("1 Dokumente, 2 KB", row.TextContent, StringComparison.Ordinal);
        Assert.Contains("Stand:", list.Find("[data-testid=offline-state]").TextContent, StringComparison.Ordinal);

        list.FindAll("button").First(b => b.TextContent.Contains("Nicht mehr offline", StringComparison.Ordinal)).Click();
        list.WaitForAssertion(() => Assert.NotEmpty(list.FindAll("[data-testid=offline-empty]")));
        Assert.Equal((PolicyId, false), _desktop.Marks[^1]);
    }

    [Fact]
    public void OfflineTheDatasheetLinksOnlyToEntriesThatAreThere()
    {
        var home = Guid.NewGuid();
        var away = Guid.NewGuid();
        var directory = Services.GetRequiredService<ObjectDirectory>();
        directory.Fill(
            [
                new ObjectSummaryDto(home, "location", "Arbeitszimmer", null, null, null, default, []),
                new ObjectSummaryDto(away, "insurance", "Hausrat", null, null, null, default, new() { ["x"] = PolicyId.ToString() }),
            ],
            [new PersonDto(Anna, "Anna", null, AnnaUser, null)]);
        var item = new ObjectDto(PolicyId, "insurance", new ObjectData { Title = "Haftpflicht", Fields = new() { ["insuranceKind"] = "liability", ["insurer"] = "HUK" } },
            null, Anna, [], false, false, 1, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        item.Data.Locations["storage"] = home;
        Guid? opened = null;

        var sheet = Render<ObjectDatasheet>(p => p.Add(s => s.Type, MyDocsCatalog.Find("insurance")!).Add(s => s.Item, item)
            .Add(s => s.OnOpen, (Guid id) => opened = id).Add(s => s.CanOpen, (Guid id) => id == away));

        // Hausrat ist offline da und öffnet sich ohne Adresse, Anna steht als Zuständige im Datenblatt.
        var link = Assert.Single(sheet.FindAll("a"));
        Assert.Equal("Hausrat", link.TextContent.Trim());
        Assert.Null(link.GetAttribute("href"));
        link.Click();
        Assert.Equal(away, opened);
        Assert.Contains("Anna", sheet.Markup, StringComparison.Ordinal);
    }
}
