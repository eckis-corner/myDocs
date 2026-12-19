using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MyDocs.ApiClient;
using MyDocs.Desktop.Core;
using MyDocs.Shared;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Search;
using MyDocs.UI;
using MyDocs.UI.Components;
using MyDocs.UI.Pages;
using MyDocs.UI.Services;

namespace MyDocs.Tests;

/// <summary>Downloads-Ordner des Desktop-Clients (298): nie überschreiben, nie eine halbe Datei liegen lassen.</summary>
public sealed class DownloadFolderTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"mydocs-download-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private Task<string> SaveAsync(string name, string text) =>
        DownloadFolder.SaveAsync(_folder, name, async stream => await stream.WriteAsync(System.Text.Encoding.UTF8.GetBytes(text), Xunit.TestContext.Current.CancellationToken));

    [Fact]
    public async Task AnExistingFileStaysAndTheNewOneGetsANumber()
    {
        var names = new List<string>();
        foreach (var text in new[] { "eins", "zwei", "drei" })
        {
            names.Add(Path.GetFileName(await SaveAsync("Police 2026.pdf", text)));
        }

        Assert.Equal(["Police 2026.pdf", "Police 2026 (2).pdf", "Police 2026 (3).pdf"], names);
        Assert.Equal("eins", await File.ReadAllTextAsync(Path.Combine(_folder, "Police 2026.pdf"), Xunit.TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("../../weg.pdf", "weg.pdf")]
    [InlineData("..\\weg.pdf", "weg.pdf")]
    [InlineData("a:b?.pdf", "ab.pdf")]
    [InlineData("..", "Dokument")]
    [InlineData("", "Dokument")]
    public async Task TheNameNeverLeavesTheFolder(string name, string expected) =>
        Assert.Equal(Path.Combine(_folder, expected), await SaveAsync(name, "x"));

    [Fact]
    public async Task AnAbortedDownloadLeavesNothing()
    {
        await Assert.ThrowsAsync<IOException>(() => DownloadFolder.SaveAsync(_folder, "Police.pdf", _ => throw new IOException("weg")));
        Assert.Empty(Directory.EnumerateFiles(_folder));
    }

    [Fact]
    public void LinuxNamesItsOwnFolder()
    {
        Assert.Equal(Path.Combine("/home/anna", "Herunterladen"), DownloadFolder.FromUserDirs(["# Kommentar", "XDG_DOWNLOAD_DIR=\"$HOME/Herunterladen\""], "/home/anna"));
        Assert.Equal("/daten/dl", DownloadFolder.FromUserDirs(["XDG_DOWNLOAD_DIR=\"/daten/dl\""], "/home/anna"));
        Assert.Null(DownloadFolder.FromUserDirs(["XDG_MUSIC_DIR=\"$HOME/Musik\""], "/home/anna"));
    }
}

/// <summary>„Herunterladen“ an jedem Dokument (298), im Browser als Link, im Desktop-Client über den Host.</summary>
public sealed class DownloadButtonTests : BunitContext
{
    private static readonly Guid Id = Guid.NewGuid();
    private static readonly string Url = $"api/documents/{Id}/content?download=true";
    private readonly FakeApi _api = new();

    public DownloadButtonTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
        AddAuthorization().SetAuthorized("Anna").SetRoles(HouseholdRoles.Member);
        _api.OnJson("GET /api/info", new AppInfoDto("0.1.0", 100));
    }

    private static void HasLink<T>(IRenderedComponent<T> page) where T : IComponent => page.WaitForAssertion(() =>
    {
        var link = Assert.Single(page.FindAll("[data-testid=document-download]"));
        Assert.Equal(Url, link.GetAttribute("href"));
        // Ohne das Attribut behandelt Blazor den Klick als Seitenwechsel, und die Seite verliert Adresse und Filter.
        Assert.True(link.HasAttribute("download"));
    });

    [Fact]
    public void EveryTaxDocumentCanBeDownloaded() => HasLink(Render<TaxDocumentTable>(p => p.Add(t => t.Year, 2025).Add(t => t.Documents,
        [new(Id, "Rechnung Maler", null, null, TaxCategories.Household, Guid.NewGuid(), "Malerarbeiten", "invoice", "maler.pdf", "application/pdf", "application/pdf", true)])));

    [Theory]
    [InlineData(ListViews.Archive)]
    [InlineData(ListViews.Trash)]
    public void ArchiveAndTrashOfferTheDownload(string view)
    {
        _api.OnJson("GET /api/documents/shelf", new List<ShelfDocumentDto>
        {
            new(Id, "D-000001", "Police", null, null, "police.pdf", "application/pdf", "application/pdf", [], CanEdit: false, ArchivedManually: false, DeletedAt: DateTimeOffset.UtcNow),
        });

        HasLink(Render<DocumentShelf>(p => p.Add(s => s.View, view)));
    }

    [Fact]
    public void CleanupOffersTheDownload()
    {
        _api.OnJson("GET /api/cleanup", new List<CleanupItemDto> { new(Id, "Police", null, null, new DateOnly(2025, 12, 31), null, 0, [], CanEdit: false) });
        _api.OnJson("GET /api/objects", new List<MyDocs.Shared.Objects.ObjectSummaryDto>()).OnJson("GET /api/persons", new List<PersonDto>());

        HasLink(Render<CleanupPage>());
    }

    [Fact]
    public void AutomaticallyAssignedDocumentsOfferTheDownload()
    {
        _api.OnJson("GET /api/inbox/auto-assigned", new List<AutoAssignedDto> { new(Id, "Police", "D-000001", DateTimeOffset.UtcNow, "Regel", []) });

        HasLink(Render<AutoAssignedList>());
    }

    [Fact]
    public void OnlyDocumentsAmongTheSearchHitsCanBeDownloaded()
    {
        _api.OnJson("GET /api/search", new List<SearchHitDto>
        {
            new(SearchKinds.Document, Id, "Police", null, Guid.NewGuid(), "Haftpflicht", null),
            new(SearchKinds.Entry, Guid.NewGuid(), "Haftpflicht", "insurance", null, null, null),
        });
        Services.GetRequiredService<NavigationManager>().NavigateTo("search?q=police");

        HasLink(Render<SearchPage>());
    }

    [Fact]
    public void TheDesktopClientSavesAndShowsTheFile()
    {
        var desktop = new FakeOfflineDesktop();
        Services.AddSingleton<IDesktopPlatform>(desktop);
        var messages = Render<MudSnackbarProvider>();
        var button = Render<DownloadButton>(p => p.Add(b => b.Path, Url)).Find("[data-testid=document-download]");

        Assert.Null(button.GetAttribute("href"));
        button.Click();

        Assert.Equal([Url], desktop.Downloads);
        messages.WaitForAssertion(() => Assert.Contains("„Police (2).pdf“ liegt im Ordner „Downloads“.", messages.Markup, StringComparison.Ordinal));
        messages.FindAll("button").Single(b => b.TextContent.Contains("Im Ordner zeigen", StringComparison.Ordinal)).Click();
        Assert.EndsWith("Police (2).pdf", desktop.Shown, StringComparison.Ordinal);
    }

    [Fact]
    public void AFailedDownloadIsReported()
    {
        Services.AddSingleton<IDesktopPlatform>(new FakeOfflineDesktop { DownloadError = new HttpRequestException("weg") });
        var messages = Render<MudSnackbarProvider>();

        Render<DownloadButton>(p => p.Add(b => b.Path, Url)).Find("[data-testid=document-download]").Click();

        messages.WaitForAssertion(() => Assert.Contains("Das Herunterladen hat nicht geklappt.", messages.Markup, StringComparison.Ordinal));
    }
}
