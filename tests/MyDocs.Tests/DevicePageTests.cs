using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.ApiClient;
using MyDocs.Shared.Devices;
using MyDocs.Shared.Household;
using MyDocs.UI;
using MyDocs.UI.Pages;
using MyDocs.UI.Pages.Account;
using MudBlazor;

namespace MyDocs.Tests;

/// <summary>Seiten „Gerät anmelden“ und „Geräte“ (M4.1).</summary>
public sealed class DevicePageTests : BunitContext
{
    private readonly FakeApi _api = new();

    public DevicePageTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
        AddAuthorization().SetAuthorized("Bea").SetRoles(HouseholdRoles.Member);
        // MudTooltip fragt beim Aufräumen nach dem Renderer.
        Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    private const string Challenge = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM";

    [Fact]
    public void AllowingSendsTheCodeToTheLoopbackAddress()
    {
        _api.OnJson("POST /api/devices/authorize", new DeviceAuthorizeResult("http://127.0.0.1:5000/callback?code=abc&state=xyz"));
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo($"device/authorize?redirect_uri={Uri.EscapeDataString("http://127.0.0.1:5000/callback")}&code_challenge={Challenge}&code_challenge_method=S256&state=xyz&device_name=Laptop");

        var page = Render<DeviceAuthorizePage>();
        Assert.Contains("„Laptop“", page.Markup, StringComparison.Ordinal);
        page.Find("[data-testid=device-allow]").Click();

        page.WaitForAssertion(() => Assert.Equal("http://127.0.0.1:5000/callback?code=abc&state=xyz", navigation.Uri));
    }

    [Theory]
    [InlineData("https://evil.example/callback")]
    [InlineData("http://127.0.0.1/callback")]
    public void ForeignAddressesAreRefusedInTheBrowserToo(string redirect)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo($"device/authorize?redirect_uri={Uri.EscapeDataString(redirect)}&code_challenge={Challenge}&code_challenge_method=S256&device_name=X");

        var page = Render<DeviceAuthorizePage>();

        Assert.NotEmpty(page.FindAll("[data-testid=device-invalid]"));
        Assert.Empty(page.FindAll("[data-testid=device-allow]"));
    }

    [Fact]
    public void DevicesAreListedWithTheCurrentOne()
    {
        _api.OnJson("GET /api/devices", new List<DeviceDto>
        {
            new(Guid.NewGuid(), "Laptop (macOS)", DateTimeOffset.Now, DateTimeOffset.Now, "192.168.1.0", true),
            new(Guid.NewGuid(), "Büro (Windows)", DateTimeOffset.Now, DateTimeOffset.Now, null, false),
        });

        var page = Render<DevicesPage>();

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("[data-testid=device-row]").Count));
        Assert.Contains("Dieses Gerät", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutDevicesTheWayToAddOneIsShown()
    {
        _api.OnJson("GET /api/devices", new List<DeviceDto>());

        var page = Render<DevicesPage>();

        page.WaitForElement("[data-testid=devices-empty]");
        Assert.Equal("guide?topic=desktop-verbinden", page.Find("[data-testid=devices-guide]").GetAttribute("href"));
    }

    [Fact]
    public void TheDesktopClientsCanBeDownloadedForTheServerVersion()
    {
        _api.OnJson("GET /api/devices", new List<DeviceDto>())
            .OnJson("GET /api/info", new MyDocs.Shared.AppInfoDto("1.7.0"));

        var page = Render<DevicesPage>();

        page.WaitForElement("[data-testid=devices-install]");
        var links = page.FindAll("[data-testid=devices-download]").Select(a => a.GetAttribute("href")).ToList();
        Assert.Equal(4, links.Count);
        Assert.Contains("https://github.com/eckis-corner/myDocs/releases/download/v1.7.0/myDocs-win-x64-Setup.exe", links);
        Assert.Contains("https://github.com/eckis-corner/myDocs/releases/download/v1.7.0/myDocs-linux-x64.AppImage", links);
    }

    [Fact]
    public void PackagesOnTheServerAreOfferedFromThere()
    {
        _api.OnJson("GET /api/devices", new List<DeviceDto>())
            .OnJson("GET /api/info", new MyDocs.Shared.AppInfoDto("1.7.0"))
            .OnJson("GET /api/desktop/packages", new List<DesktopPackageDto> { new("myDocs-osx-arm64-Setup.pkg", 150 * 1048576L) });

        var page = Render<DevicesPage>();

        page.WaitForElement("[data-testid=devices-install]");
        var link = Assert.Single(page.FindAll("[data-testid=devices-download]"));
        Assert.Equal("http://localhost/desktop/packages/myDocs-osx-arm64-Setup.pkg", link.GetAttribute("href"));
        Assert.Contains("macOS (Apple Silicon) (150 MB)", link.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void APrereleaseServerLinksTheLatestRelease() =>
        Assert.Equal("https://github.com/eckis-corner/myDocs/releases/latest/download/myDocs-osx-arm64-Setup.pkg",
            DevicesPage.DownloadUrl("1.7.1-ci.57", "myDocs-osx-arm64-Setup.pkg"));

    [Fact]
    public void WithoutServerVersionNoDownloadsAreShown()
    {
        _api.OnJson("GET /api/devices", new List<DeviceDto>());

        var page = Render<DevicesPage>();

        page.WaitForElement("[data-testid=devices-empty]");
        Assert.Empty(page.FindAll("[data-testid=devices-install]"));
    }

    [Fact]
    public void TheLastAddressIsShownOrADash()
    {
        _api.OnJson("GET /api/devices", new List<DeviceDto>
        {
            new(Guid.NewGuid(), "Laptop (macOS)", DateTimeOffset.Now, DateTimeOffset.Now, "192.168.1.0", false),
            new(Guid.NewGuid(), "Büro (Windows)", DateTimeOffset.Now, DateTimeOffset.Now.AddDays(-1), null, false),
        });

        var page = Render<DevicesPage>();

        page.WaitForAssertion(() => Assert.Contains("192.168.1.0", page.Find("[data-testid=devices]").TextContent, StringComparison.Ordinal));
        Assert.Contains("–", page.Find("[data-testid=devices]").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("[data-testid=device-current]"));
    }

    [Fact]
    public async Task ADeviceIsRevokedAfterConfirmation()
    {
        var id = Guid.NewGuid();
        _api.OnJson("GET /api/devices", new List<DeviceDto> { new(id, "Büro (Windows)", DateTimeOffset.Now, DateTimeOffset.Now, null, false) })
            .On($"DELETE /api/devices/{id}", _ => new HttpResponseMessage(System.Net.HttpStatusCode.NoContent));
        var provider = Render<MudDialogProvider>();
        var page = Render<DevicesPage>();

        page.WaitForElement("[data-testid=device-revoke]").Click();
        provider.WaitForAssertion(() => Assert.Contains("verliert sofort den Zugriff", provider.Markup, StringComparison.Ordinal));
        await provider.InvokeAsync(() => provider.FindAll("button").Single(b => b.TextContent.Trim() == "Widerrufen").Click());

        page.WaitForAssertion(() => Assert.Contains($"DELETE /api/devices/{id}", _api.Calls));
    }

    [Fact]
    public void RevokingTheCurrentDeviceWarnsThatTheClientSignsOut()
    {
        _api.OnJson("GET /api/devices", new List<DeviceDto> { new(Guid.NewGuid(), "Laptop (macOS)", DateTimeOffset.Now, DateTimeOffset.Now, null, true) });
        var provider = Render<MudDialogProvider>();
        var page = Render<DevicesPage>();

        page.WaitForElement("[data-testid=device-revoke]").Click();

        provider.WaitForAssertion(() => Assert.Contains("meldet sich der Desktop-Client sofort ab", provider.Markup, StringComparison.Ordinal));
        Assert.DoesNotContain(_api.Calls, c => c.StartsWith("DELETE", StringComparison.Ordinal));
    }

    [Fact]
    public void AFailedLoadIsShown()
    {
        _api.On("GET /api/devices", _ => throw new HttpRequestException("weg"));

        var page = Render<DevicesPage>();

        page.WaitForElement("[data-testid=devices-error]");
    }

    [Theory]
    [InlineData("MacBook (macOS)", "LaptopMac")]
    [InlineData("BUERO (Windows)", "LaptopWindows")]
    [InlineData("server (Linux)", "Computer")]
    public void TheIconFollowsTheSystem(string name, string icon)
    {
        var expected = typeof(Icons.Material.Outlined).GetField(icon)!.GetValue(null);
        Assert.Equal(expected, DevicesPage.IconOf(name));
    }
}
