using System.Globalization;
using System.Net.Http.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.ApiClient;
using MyDocs.Shared.Admin;
using MyDocs.Shared.Auth;
using MyDocs.Shared.Household;
using MyDocs.Shared.Notifications;
using MyDocs.UI;
using MyDocs.UI.Pages.Account;

namespace MyDocs.Tests;

/// <summary>Seite „Benachrichtigungen“ im Aufbau der Erinnerungen aus myLife (248).</summary>
public sealed class NotificationsPageTests : BunitContext
{
    private readonly FakeApi _api = new();

    public NotificationsPageTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
        AddAuthorization().SetAuthorized("Bea").SetRoles(HouseholdRoles.Member);
        _api.OnJson("GET /api/auth/me", new MeDto(Guid.NewGuid(), "bea@example.test", "Bea", false, HouseholdRoles.Member, Guid.NewGuid(), 10));
    }

    [Fact]
    public void TheHintSaysWhereNotificationsGo()
    {
        _api.OnJson("GET /api/account/notifications", new NotificationSettingsDto(MailLanguages.German, 7, "mydocs-bea", true, true));

        var page = Render<NotificationsPage>();

        page.WaitForAssertion(() => Assert.Equal("Die tägliche Zusammenfassung kommt um 07:00 Uhr per Mail an bea@example.test.",
            page.Find("[data-testid=where-mail]").TextContent));
        Assert.Equal("Push-Nachrichten gehen an das ntfy-Thema „mydocs-bea“.", page.Find("[data-testid=where-ntfy]").TextContent);
    }

    [Fact]
    public void WithoutDigestAndTopicTheHintSaysSo()
    {
        _api.OnJson("GET /api/account/notifications", new NotificationSettingsDto(MailLanguages.German, null, null, true, true));

        var page = Render<NotificationsPage>();

        page.WaitForAssertion(() => Assert.Contains("Zusammenfassung ist aus", page.Find("[data-testid=where-mail]").TextContent, StringComparison.Ordinal));
        Assert.Contains("kein Thema eingetragen", page.Find("[data-testid=where-ntfy]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutNtfyTheTopicCannotBeEntered()
    {
        _api.OnJson("GET /api/account/notifications", new NotificationSettingsDto(MailLanguages.German, 7, null, true, false));

        var page = Render<NotificationsPage>();

        page.WaitForElement("[data-testid=ntfy-off]");
        Assert.True(page.Find("input[data-testid=ntfy-topic]").HasAttribute("disabled"));
        Assert.Contains("ntfy nicht eingerichtet", page.Find("[data-testid=where-ntfy]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void ARandomTopicIsLongAndSaved()
    {
        NotificationSettingsRequest? sent = null;
        _api.OnJson("GET /api/account/notifications", new NotificationSettingsDto(MailLanguages.German, 7, null, true, true))
            .On("PUT /api/account/notifications", request =>
            {
                sent = request.Content!.ReadFromJsonAsync<NotificationSettingsRequest>().GetAwaiter().GetResult();
                return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new NotificationSettingsDto(sent!.Language, sent.DigestHour, sent.NtfyTopic, true, true)),
                };
            });
        var page = Render<NotificationsPage>();

        page.WaitForElement("[data-testid=ntfy-random]").Click();
        page.Find("[data-testid=notifications-save]").Click();

        page.WaitForAssertion(() => Assert.StartsWith("mydocs-", sent?.NtfyTopic, StringComparison.Ordinal));
        Assert.Equal(31, sent!.NtfyTopic!.Length);
        page.WaitForAssertion(() => Assert.Contains(sent.NtfyTopic, page.Find("[data-testid=where-ntfy]").TextContent, StringComparison.Ordinal));
    }

    [Fact]
    public void AFailedLoadIsShown()
    {
        _api.On("GET /api/account/notifications", _ => throw new HttpRequestException("weg"));

        var page = Render<NotificationsPage>();

        page.WaitForElement("[data-testid=notifications-load-failed]");
    }
}
