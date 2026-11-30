using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.ApiClient;
using MyDocs.Shared.Auth;
using MyDocs.Shared.Household;
using MyDocs.UI;
using MyDocs.UI.Components;
using MyDocs.UI.Pages.Account;

namespace MyDocs.Tests;

/// <summary>Seite „Details“ und Bild in der Kopfzeile (232).</summary>
public sealed class ProfilePageTests : BunitContext
{
    private readonly FakeApi _api = new();

    public ProfilePageTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
    }

    private void Me(string? picture) =>
        _api.OnJson("GET /api/auth/me", new MeDto(Guid.NewGuid(), "bea@example.test", "Bea Bild", false, HouseholdRoles.Member, Guid.NewGuid(), 10, picture));

    [Fact]
    public void WithoutPictureThePageShowsTheInitials()
    {
        Me(null);
        var page = Render<ProfilePage>();

        var empty = page.WaitForElement("[data-testid=profile-picture-empty]");
        Assert.Equal("BB", empty.TextContent.Trim());
        Assert.Empty(page.FindAll("[data-testid=profile-picture-remove]"));
        Assert.Contains(page.FindAll("input"), i => i.GetAttribute("value") == "bea@example.test");
    }

    [Fact]
    public void WithPictureThePageShowsItAndOffersToRemoveIt()
    {
        Me("0123456789abcdef");
        var page = Render<ProfilePage>();

        var picture = page.WaitForElement("[data-testid=profile-picture]");
        Assert.Equal("api/account/picture?v=0123456789abcdef", picture.GetAttribute("src"));
        Assert.NotEmpty(page.FindAll("[data-testid=profile-picture-remove]"));
    }

    [Fact]
    public async Task TheHeaderShowsThePictureInsteadOfTheIcon()
    {
        Me("0123456789abcdef");
        AddAuthorization().SetAuthorized("Bea Bild");
        await Services.GetRequiredService<MyDocs.UI.Services.SessionService>().RefreshAsync();

        var menu = Render<UserMenu>();

        var button = menu.Find("[data-testid=user-menu-picture]");
        Assert.Equal("api/account/picture?v=0123456789abcdef", button.QuerySelector("img")!.GetAttribute("src"));
        Assert.Empty(menu.FindAll("[data-testid=user-menu-icon]"));
    }

    [Fact]
    public async Task WithoutPictureTheHeaderShowsTheIcon()
    {
        Me(null);
        AddAuthorization().SetAuthorized("Bea Bild");
        await Services.GetRequiredService<MyDocs.UI.Services.SessionService>().RefreshAsync();

        var menu = Render<UserMenu>();

        Assert.NotEmpty(menu.FindAll("[data-testid=user-menu-icon]"));
        Assert.Empty(menu.FindAll("[data-testid=user-menu-picture]"));
    }
}
