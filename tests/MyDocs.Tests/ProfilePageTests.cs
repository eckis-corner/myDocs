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
        _api.OnJson("GET /api/auth/me", new MeDto(Guid.NewGuid(), "bea@example.test", "Bea Bild", false, HouseholdRoles.Member, Guid.NewGuid(), 10, picture)
        {
            LastName = "Bild",
            FirstName = "Bea",
        });

    [Fact]
    public void NameAndFirstNameAreFilledAndEditable()
    {
        Me(null);
        var page = Render<ProfilePage>();

        page.WaitForElement("[data-testid=profile-save]");
        Assert.Equal("Bild", page.Find("[data-testid=profile-last-name]").GetAttribute("value"));
        Assert.Equal("Bea", page.Find("[data-testid=profile-first-name]").GetAttribute("value"));
        Assert.True(page.Find("[data-testid=profile-email]").HasAttribute("readonly"));
    }

    [Fact]
    public void SavingSendsNameAndFirstName()
    {
        Me(null);
        string? body = null;
        _api.On("PUT /api/account/profile", request =>
        {
            body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(System.Net.HttpStatusCode.NoContent);
        });
        var page = Render<ProfilePage>();
        page.WaitForElement("[data-testid=profile-save]");

        page.Find("[data-testid=profile-last-name]").Change("Bildner");
        page.Find("[data-testid=profile-first-name]").Change("Beate");
        page.Find("[data-testid=profile-save]").Click();

        page.WaitForAssertion(() => Assert.NotNull(body));
        var sent = System.Text.Json.JsonSerializer.Deserialize<UpdateProfileRequest>(body!, System.Text.Json.JsonSerializerOptions.Web)!;
        Assert.Equal(("Bildner", "Beate"), (sent.LastName, sent.FirstName));
        Assert.Equal("BB", page.Find("[data-testid=profile-picture-empty]").TextContent.Trim());
    }

    [Fact]
    public void WithoutNameNothingIsSaved()
    {
        Me(null);
        var page = Render<ProfilePage>();
        page.WaitForElement("[data-testid=profile-save]");

        page.Find("[data-testid=profile-last-name]").Change(string.Empty);
        page.Find("[data-testid=profile-save]").Click();

        Assert.DoesNotContain("PUT /api/account/profile", _api.Calls);
        page.WaitForAssertion(() => Assert.Contains("Bitte einen Namen eingeben.", page.Markup, StringComparison.Ordinal));
    }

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
