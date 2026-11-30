using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.ApiClient;
using MyDocs.Shared.Admin;
using MyDocs.Shared.Household;
using MyDocs.UI;
using MyDocs.UI.Components;

namespace MyDocs.Tests;

/// <summary>Hinweisband für Administratoren (238).</summary>
public sealed class AdminAlertBannerTests : BunitContext
{
    private readonly FakeApi _api = new();

    public AdminAlertBannerTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
    }

    [Fact]
    public void AdminsSeeEachProblemWithALinkToWhereToLook()
    {
        AddAuthorization().SetAuthorized("Admin").SetRoles(HouseholdRoles.Member, HouseholdRoles.Admin);
        var since = new DateTimeOffset(2026, 11, 30, 8, 0, 0, TimeSpan.Zero);
        _api.OnJson("GET /api/admin/alerts", new List<AdminAlertDto>
        {
            new(AdminAlertKinds.Backup, since, 2, "Kein Platz mehr auf dem Gerät"),
            new(AdminAlertKinds.Processing, since, 3, null),
        });

        var banner = Render<AdminAlertBanner>();

        banner.WaitForAssertion(() => Assert.Contains("Sicherung fehlgeschlagen", banner.Find("[data-testid=admin-alert-backup]").TextContent, StringComparison.Ordinal));
        Assert.Contains("Fehler: Kein Platz mehr auf dem Gerät", banner.Find("[data-testid=admin-alert-backup]").TextContent, StringComparison.Ordinal);
        Assert.Contains("3 Dateien konnten nicht verarbeitet werden.", banner.Find("[data-testid=admin-alert-processing]").TextContent, StringComparison.Ordinal);
        Assert.Equal("admin?tab=backup", banner.Find("[data-testid=admin-alert-backup] a").GetAttribute("href"));
    }

    [Fact]
    public void MembersSeeNothingAndDoNotAsk()
    {
        AddAuthorization().SetAuthorized("Bea").SetRoles(HouseholdRoles.Member);
        _api.OnJson("GET /api/admin/alerts", new List<AdminAlertDto> { new(AdminAlertKinds.Mail, DateTimeOffset.UtcNow, 1, null) });

        var banner = Render<AdminAlertBanner>();

        Assert.Empty(banner.FindAll("[data-testid=admin-alerts]"));
        Assert.DoesNotContain("GET /api/admin/alerts", _api.Calls);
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
