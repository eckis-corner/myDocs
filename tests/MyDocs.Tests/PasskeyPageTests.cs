using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.ApiClient;
using MyDocs.Shared.Auth;
using MyDocs.Shared.Household;
using MyDocs.UI;
using MyDocs.UI.Pages;
using MyDocs.UI.Pages.Account;

namespace MyDocs.Tests;

public sealed class PasskeyPageTests : BunitContext
{
    private const string Module = "./_content/MyDocs.UI/js/mydocs.webauthn.js";
    private readonly FakeApi _api = new();

    public PasskeyPageTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
        var module = JSInterop.SetupModule(Module);
        module.Setup<bool>("isSupported").SetResult(true);
        module.Setup<string>("get", _ => true).SetResult("{\"id\":\"abc\"}");
        module.Setup<string>("create", _ => true).SetResult("{\"id\":\"neu\"}");
        _api.OnJson("GET /api/setup/status", new SetupStatusDto(false));
    }

    [Fact]
    public void AfterThePasswordAPasskeyCanReplaceTheCode()
    {
        _api.OnJson("POST /api/auth/login", new LoginResultDto(TwoFactorRequired: true, PasskeyAvailable: true))
            .OnJson("POST /api/auth/login/passkey/options", new PasskeyOptionsDto("{\"challenge\":\"x\"}"))
            .On("POST /api/auth/login/passkey", _ => new HttpResponseMessage(System.Net.HttpStatusCode.NoContent))
            .OnJson("GET /api/auth/me", new MeDto(Guid.NewGuid(), "pia@example.test", "Pia", false, HouseholdRoles.Member, Guid.NewGuid(), 10));
        var login = Render<Login>();
        login.Find("input[data-testid=login-email]").Change("pia@example.test");
        login.Find("input[data-testid=login-password]").Change("ein langes Passwort");
        login.Find("form").Submit();

        login.WaitForElement("[data-testid=login-passkey]").Click();

        login.WaitForAssertion(() => Assert.Contains("POST /api/auth/login/passkey", _api.Calls));
    }

    [Fact]
    public void WithoutPasskeyThereIsNoPasskeyButton()
    {
        _api.OnJson("POST /api/auth/login", new LoginResultDto(TwoFactorRequired: true, PasskeyAvailable: false));
        var login = Render<Login>();
        login.Find("input[data-testid=login-email]").Change("pia@example.test");
        login.Find("input[data-testid=login-password]").Change("ein langes Passwort");
        login.Find("form").Submit();

        login.WaitForElement("input[data-testid=login-code]");
        Assert.Empty(login.FindAll("[data-testid=login-passkey]"));
    }

    [Fact]
    public void TheSecurityPageAddsAPasskey()
    {
        AddAuthorization().SetAuthorized("Pia").SetRoles(HouseholdRoles.Member);
        _api.OnJson("GET /api/auth/me", new MeDto(Guid.NewGuid(), "pia@example.test", "Pia", false, HouseholdRoles.Member, Guid.NewGuid(), 7))
            .OnJson("GET /api/account/passkeys", new List<PasskeyDto>())
            .OnJson("POST /api/account/passkeys/options", new PasskeyOptionsDto("{\"challenge\":\"x\"}"))
            .OnJson("POST /api/account/passkeys", new PasskeyDto("neu", "Laptop", DateTimeOffset.UtcNow));
        var page = Render<SecurityPage>();
        page.WaitForAssertion(() => Assert.Contains("Noch 7 von 10", page.Find("[data-testid=recovery-left]").TextContent, StringComparison.Ordinal));

        page.WaitForElement("input[data-testid=passkey-name]").Input("Laptop");
        page.Find("button[data-testid=passkey-add]").Click();

        page.WaitForAssertion(() => Assert.Contains("POST /api/account/passkeys", _api.Calls));
    }

    private IRenderedComponent<SecurityPage> RenderSecurity(List<PasskeyDto>? passkeys = null)
    {
        AddAuthorization().SetAuthorized("Pia").SetRoles(HouseholdRoles.Member);
        _api.OnJson("GET /api/auth/me", new MeDto(Guid.NewGuid(), "pia@example.test", "Pia", false, HouseholdRoles.Member, Guid.NewGuid(), 7))
            .OnJson("GET /api/account/passkeys", passkeys ?? []);
        var page = Render<SecurityPage>();
        page.WaitForElement("[data-testid=change-password]");
        return page;
    }

    [Fact]
    public void WithoutNameNoPasskeyCanBeAdded()
    {
        var page = RenderSecurity();

        Assert.True(page.WaitForElement("button[data-testid=passkey-add]").HasAttribute("disabled"));
    }

    [Fact]
    public void PasskeysShowWhenTheyWereSetUpAndLastUsed()
    {
        var used = new DateTimeOffset(2026, 11, 29, 18, 30, 0, TimeSpan.Zero);
        var page = RenderSecurity([
            new PasskeyDto("a", "Laptop", new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero)) { LastUsedAt = used },
            new PasskeyDto("b", "Handy", new DateTimeOffset(2026, 10, 2, 9, 0, 0, TimeSpan.Zero)),
        ]);

        page.WaitForAssertion(() => Assert.Contains("Zuletzt verwendet", page.Find("[data-testid=passkeys]").TextContent, StringComparison.Ordinal));
        var text = page.Find("[data-testid=passkeys]").TextContent;
        Assert.Contains(used.ToLocalTime().ToString("g", CultureInfo.CurrentCulture), text, StringComparison.Ordinal);
        Assert.Contains("–", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePasswordIsChangedWithTheCurrentOne()
    {
        string? body = null;
        _api.On("POST /api/account/password", request =>
        {
            body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(System.Net.HttpStatusCode.NoContent);
        });
        var page = RenderSecurity();

        page.Find("input[data-testid=current-password]").Change("ein langes Passwort");
        page.Find("input[data-testid=new-password]").Input("ein ganz neues langes Passwort");
        page.Find("input[data-testid=new-password-repeat]").Input("ein ganz neues langes Passwort");
        page.Find("button[data-testid=change-password]").Click();

        page.WaitForAssertion(() => Assert.NotNull(body));
        var sent = System.Text.Json.JsonSerializer.Deserialize<ChangePasswordRequest>(body!, System.Text.Json.JsonSerializerOptions.Web)!;
        Assert.Equal(("ein langes Passwort", "ein ganz neues langes Passwort"), (sent.CurrentPassword, sent.NewPassword));
    }

    [Fact]
    public void ADifferentRepetitionIsNotSent()
    {
        var page = RenderSecurity();

        page.Find("input[data-testid=current-password]").Change("ein langes Passwort");
        page.Find("input[data-testid=new-password]").Input("ein ganz neues langes Passwort");
        page.Find("input[data-testid=new-password-repeat]").Input("ein anderes langes Passwort");
        page.Find("button[data-testid=change-password]").Click();

        page.WaitForAssertion(() => Assert.Contains("stimmen nicht überein", page.Markup, StringComparison.Ordinal));
        Assert.DoesNotContain("POST /api/account/password", _api.Calls);
    }

    [Fact]
    public void AWrongCurrentPasswordIsShown()
    {
        _api.OnProblem("POST /api/account/password", AuthErrors.PasswordWrong, System.Net.HttpStatusCode.BadRequest);
        var page = RenderSecurity();

        page.Find("input[data-testid=current-password]").Change("falsch falsch falsch");
        page.Find("input[data-testid=new-password]").Input("ein ganz neues langes Passwort");
        page.Find("input[data-testid=new-password-repeat]").Input("ein ganz neues langes Passwort");
        page.Find("button[data-testid=change-password]").Click();

        page.WaitForAssertion(() => Assert.Contains("Das aktuelle Passwort stimmt nicht.", page.Find("[data-testid=password-error]").TextContent, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("kurz", 1)]
    [InlineData("zwölf Zeichen", 2)]
    [InlineData("ein recht langer Satz als Passwort", 3)]
    public void ThePasswordStrengthIsRated(string password, int expected) =>
        Assert.Equal(expected, MyDocs.UI.Components.NewPasswordFields.Rate(password));

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _api.Dispose();
        }

        base.Dispose(disposing);
    }
}
