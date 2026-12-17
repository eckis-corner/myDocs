using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MyDocs.ApiClient;
using MyDocs.Desktop.Core.Updates;
using MyDocs.UI;
using MyDocs.UI.Components;
using MyDocs.UI.Services;
using Velopack;

namespace MyDocs.Tests;

/// <summary>Automatische Aktualisierung des Desktop-Clients (241, 242).</summary>
public sealed class DesktopUpdaterTests
{
    private static CancellationToken Ct => Xunit.TestContext.Current.CancellationToken;

    private sealed class FakeEngine : IUpdateEngine
    {
        public bool IsInstalled { get; set; } = true;

        public string? CurrentVersion { get; set; } = "1.0.0";

        public string? PendingVersion { get; set; }

        public string[] Releases { get; set; } = [];

        public List<SemanticVersion> Asked { get; } = [];

        public int Restarts { get; private set; }

        public Task<string?> DownloadAsync(SemanticVersion maximum, CancellationToken ct)
        {
            Asked.Add(maximum);
            var current = SemanticVersion.Parse(CurrentVersion!);
            var best = Releases.Select(SemanticVersion.Parse).Where(v => v > current && v <= maximum).OrderDescending().FirstOrDefault();
            PendingVersion = best?.ToNormalizedString();
            return Task.FromResult(PendingVersion);
        }

        public void ApplyAndRestart() => Restarts++;
    }

    private static DesktopUpdater Updater(FakeEngine engine, string? server) =>
        new(engine, _ => Task.FromResult(server), TimeProvider.System, NullLogger<DesktopUpdater>.Instance);

    [Fact]
    public async Task TheClientFollowsTheServerNotTheNewestRelease()
    {
        var engine = new FakeEngine { Releases = ["1.0.0", "1.1.0", "1.2.0"] };
        var updater = Updater(engine, "1.1.0");
        var changed = 0;
        updater.Changed += () => changed++;

        Assert.Equal("1.1.0", await updater.CheckOnceAsync(Ct));
        Assert.Equal((1, "1.1.0"), (changed, updater.ReadyVersion));
        Assert.Equal(SemanticVersion.Parse("1.1.0"), Assert.Single(engine.Asked));

        // Liegt schon ein Update bereit, wird nicht noch einmal gesucht.
        Assert.Equal("1.1.0", await updater.CheckOnceAsync(Ct));
        Assert.Single(engine.Asked);
        Assert.Equal(1, changed);

        updater.RestartNow();
        Assert.Equal(1, engine.Restarts);
    }

    [Fact]
    public async Task WithoutServerOrInstallationNothingHappens()
    {
        var offline = new FakeEngine { Releases = ["2.0.0"] };
        Assert.Null(await Updater(offline, null).CheckOnceAsync(Ct));
        Assert.Empty(offline.Asked);

        var development = new FakeEngine { IsInstalled = false, Releases = ["2.0.0"] };
        var updater = Updater(development, "2.0.0");
        Assert.Null(await updater.CheckOnceAsync(Ct));
        await updater.RunAsync(Ct);
        updater.RestartNow();
        Assert.Equal((0, 0), (development.Asked.Count, development.Restarts));

        var current = new FakeEngine { Releases = ["1.0.0"] };
        Assert.Null(await Updater(current, "1.0.0").CheckOnceAsync(Ct));
    }

    [Fact]
    public void OnlyReleasesUpToTheServerVersionRemainInTheFeed()
    {
        VelopackAsset Asset(string version) => new() { PackageId = "myDocs", Version = SemanticVersion.Parse(version), Type = VelopackAssetType.Full, FileName = $"myDocs-{version}-osx-arm64-full.nupkg" };
        var feed = new[] { Asset("1.0.0"), Asset("1.1.0"), Asset("1.2.0-beta.1"), Asset("1.2.0") };

        Assert.Equal(["1.0.0", "1.1.0"], ServerPinnedSource.Filter(feed, SemanticVersion.Parse("1.1.5")).Select(a => a.Version.ToNormalizedString()));
        Assert.Equal(4, ServerPinnedSource.Filter(feed, SemanticVersion.Parse("1.2.0")).Length);
        Assert.Empty(ServerPinnedSource.Filter(feed, null));
    }
}

/// <summary>Hinweis „Update geladen“ im Desktop-Client (241).</summary>
public sealed class DesktopUpdateBannerTests : BunitContext
{
    private sealed class FakeUpdates : IDesktopUpdates
    {
        public string? CurrentVersion => "1.1.0";

        public string? ReadyVersion { get; set; }

        public int Restarts { get; private set; }

        public event Action? Changed;

        public void Ready(string version)
        {
            ReadyVersion = version;
            Changed?.Invoke();
        }

        public void RestartNow() => Restarts++;
    }

    public DesktopUpdateBannerTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
    }

    [Fact]
    public void AReadyUpdateOffersARestartAfterConfirmation()
    {
        var updates = new FakeUpdates();
        Services.AddSingleton<IDesktopUpdates>(updates);
        var provider = Render<MudBlazor.MudDialogProvider>();
        var banner = Render<DesktopUpdateBanner>();
        Assert.Empty(banner.FindAll("[data-testid=desktop-update]"));

        updates.Ready("1.2.0");
        banner.WaitForAssertion(() => Assert.Contains("Version 1.2.0 von myDocs ist geladen", banner.Find("[data-testid=desktop-update]").TextContent, StringComparison.Ordinal));

        banner.Find("[data-testid=desktop-update-restart]").Click();
        provider.WaitForAssertion(() => Assert.Contains("Ungespeicherte Änderungen", provider.Markup, StringComparison.Ordinal));
        provider.FindAll("button").First(b => b.TextContent.Contains("Jetzt neu starten", StringComparison.Ordinal)).Click();
        banner.WaitForAssertion(() => Assert.Equal(1, updates.Restarts));
    }

    /// <summary>Der Client zeigt seine eigene Version und die des Servers (274), auch ohne Verbindung; der Browser nur die des Servers.</summary>
    [Theory]
    [InlineData(true, true, "v1.1.0", "myDocs · Client 1.1.0 · Server 1.2.0-ci.7 (118)")]
    [InlineData(true, false, "v1.1.0", "myDocs · Client 1.1.0")]
    [InlineData(false, true, "v1.2.0-ci.7", "myDocs · v1.2.0-ci.7 (118)")]
    public void TheLayoutTellsClientAndServerVersionApart(bool desktop, bool online, string appBar, string footer)
    {
        var api = new FakeApi();
        if (online)
        {
            api.OnJson("GET /api/info", new MyDocs.Shared.AppInfoDto("1.2.0-ci.7", CommitCount: 118));
        }

        Services.AddScoped(_ => new HttpClient(api) { BaseAddress = new Uri("http://localhost/") });
        if (desktop)
        {
            Services.AddSingleton<IDesktopUpdates>(new FakeUpdates());
        }

        AddAuthorization();
        var layout = Render<MyDocs.UI.Layout.MainLayout>(p => p.Add(l => l.Body, "<p>Inhalt</p>"));

        layout.WaitForAssertion(() => Assert.Equal(footer, layout.Find("[data-testid=footer-version]").TextContent.Trim()));
        Assert.Equal(appBar, layout.Find("[data-testid=appbar-version]").TextContent);
    }

    [Fact]
    public void InTheBrowserThereIsNoBanner()
    {
        var banner = Render<DesktopUpdateBanner>();
        Assert.Empty(banner.FindAll("[data-testid=desktop-update]"));
    }
}
