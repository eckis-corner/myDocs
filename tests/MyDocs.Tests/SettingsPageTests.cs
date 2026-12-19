using System.Globalization;
using System.Net.Http.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.ApiClient;
using MyDocs.Shared.Admin;
using MyDocs.Shared.Household;
using MyDocs.Shared.Notifications;
using MyDocs.UI;
using MyDocs.UI.Pages.Account;
using MyDocs.UI.Pages.Admin;

namespace MyDocs.Tests;

/// <summary>Einstellungen des Administrators und eigene Benachrichtigungen (M2.4).</summary>
public sealed class SettingsPageTests : BunitContext
{
    private readonly FakeApi _api = new();
    private readonly Bunit.TestDoubles.BunitAuthorizationContext _auth;

    public SettingsPageTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
        _auth = AddAuthorization();
        _auth.SetAuthorized("Admin").SetRoles(HouseholdRoles.Member, HouseholdRoles.Admin);
    }

    [Fact]
    public void SettingsAreCheckedBeforeSavingAndSecretsStayHidden()
    {
        var stored = new AdminSettingsDto
        {
            Smtp = new SmtpSettingsDto { Host = "smtp.example.test", FromAddress = "mydocs@example.test", HasPassword = true },
            FileSizeCeilingMegabytes = 100,
        };
        AdminSettingsDto? sent = null;
        _api.OnJson("GET /api/admin/settings", stored)
            .On("PUT /api/admin/settings", request =>
            {
                sent = request.Content!.ReadFromJsonAsync<AdminSettingsDto>().GetAwaiter().GetResult();
                return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = JsonContent.Create(sent! with { Smtp = sent.Smtp with { HasPassword = true } }) };
            });

        var page = Render<AdminPage>();
        OpenTab(page, "E-Mail");
        page.WaitForAssertion(() => Assert.Contains("Hinterlegt. Leer lassen, um es zu behalten.", page.Markup, StringComparison.Ordinal));

        page.Find("input[data-testid=from-address]").Change("keine Adresse");
        page.Find("[data-testid=settings-save]").Click();
        page.WaitForAssertion(() => Assert.Contains("Die E-Mail-Adresse ist ungültig.", page.Markup, StringComparison.Ordinal));
        Assert.NotEmpty(page.FindAll("[data-testid=settings-errors]"));
        Assert.DoesNotContain("PUT /api/admin/settings", _api.Calls);

        // Mehr als die Grenze der Installation lässt das Feld gar nicht zu.
        page.Find("input[data-testid=from-address]").Change("mydocs@example.test");
        OpenTab(page, "Allgemein");
        page.Find("input[data-testid=max-file-size]").Change("200");
        page.Find("[data-testid=settings-save]").Click();
        page.WaitForAssertion(() => Assert.Contains("PUT /api/admin/settings", _api.Calls));
        Assert.Equal(100, sent!.MaxFileSizeMegabytes);

        page.Find("input[data-testid=max-file-size]").Change("50");
        page.Find("[data-testid=settings-save]").Click();
        page.WaitForAssertion(() => Assert.Equal(50, sent!.MaxFileSizeMegabytes));
        Assert.Null(sent.Smtp.Password);
        Assert.Equal("smtp.example.test", sent.Smtp.Host);
    }

    [Fact]
    public void SavingKeepsTheImapSettingsAndItsPassword()
    {
        var stored = new AdminSettingsDto
        {
            Imap = new ImapSettingsDto { Host = "imap.example.test", Username = "dokumente@example.test", HasPassword = true, TrustedAuthServId = "mx.example.test" },
            FileSizeCeilingMegabytes = 100,
        };
        AdminSettingsDto? sent = null;
        _api.OnJson("GET /api/admin/settings", stored)
            .On("PUT /api/admin/settings", request =>
            {
                sent = request.Content!.ReadFromJsonAsync<AdminSettingsDto>().GetAwaiter().GetResult();
                return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = JsonContent.Create(stored) };
            });

        var page = Render<AdminPage>();
        OpenTab(page, "Mail-Eingang");
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("[data-testid=imap-panel]")));
        page.Find("[data-testid=settings-save]").Click();

        page.WaitForAssertion(() => Assert.NotNull(sent));
        Assert.Equal(("imap.example.test", "dokumente@example.test", "mx.example.test", "INBOX"), (sent!.Imap.Host, sent.Imap.Username, sent.Imap.TrustedAuthServId, sent.Imap.Folder));
        Assert.Null(sent.Imap.Password);
    }

    /// <summary>Wie in myLife stehen die Einstellungen in Reitern; ein Fehler in einem anderen Reiter öffnet diesen.</summary>
    [Fact]
    public void AnErrorBehindAnotherTabOpensThatTab()
    {
        _api.OnJson("GET /api/admin/settings", new AdminSettingsDto
        {
            Smtp = new SmtpSettingsDto { Host = "smtp.example.test", FromAddress = "kaputt" },
            FileSizeCeilingMegabytes = 100,
        });

        var page = Render<AdminPage>();
        OpenTab(page, "Allgemein");
        page.WaitForElement("input[data-testid=max-file-size]");
        Assert.Empty(page.FindAll("input[data-testid=from-address]"));

        page.Find("[data-testid=settings-save]").Click();

        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("input[data-testid=from-address]")));
        Assert.Contains("Die E-Mail-Adresse ist ungültig.", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("PUT /api/admin/settings", _api.Calls);
    }

    /// <summary>Verarbeitung, Formate und PDF speichern selbst; dort gibt es kein gemeinsames „Speichern“.</summary>
    [Fact]
    public void TabsWithTheirOwnDataHideTheSharedSave()
    {
        _api.OnJson("GET /api/admin/settings", new AdminSettingsDto { FileSizeCeilingMegabytes = 100 })
            .OnJson("GET /api/admin/processing", new ProcessingStatusDto(true, true, 0, 1, 0));

        var page = Render<AdminPage>();
        OpenTab(page, "Allgemein");
        page.WaitForElement("[data-testid=settings-save]");

        OpenTab(page, "Verarbeitung");

        page.WaitForElement("[data-testid=processing-panel]");
        Assert.Empty(page.FindAll("[data-testid=settings-save]"));
    }

    /// <summary>Wie in myLife stehen alle Punkte der Einstellungen als Reiter auf einer Seite; ?tab= öffnet einen davon.</summary>
    [Fact]
    public void DocumentKindsAreSortedByNameWithOtherLastAndShowTheirState()
    {
        _api.OnJson("GET /api/admin/settings", new AdminSettingsDto { FileSizeCeilingMegabytes = 100 })
            .OnJson("GET /api/admin/document-kinds", new List<MyDocs.Shared.Documents.DocumentKindDto>
            {
                new("other", null, true, true, null, 0),
                new("invoice", null, true, true, MyDocs.Shared.Documents.RetentionBasis.EndOfYear, 3) { Customized = true, Documents = 4 },
                new("custom-1234567890abcdef", "Abmahnung", false, false, MyDocs.Shared.Documents.RetentionBasis.DocumentDate, 1) { Templates = 1 },
                new("letter", "Brief", true, true, MyDocs.Shared.Documents.RetentionBasis.DocumentDate, 3) { Customized = true },
            });
        Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo("admin?tab=kinds");

        var page = Render<AdminPage>();

        page.WaitForElement("[data-testid=kinds-panel] [data-testid=kind-row-other]");
        Assert.Equal(["Abmahnung", "Brief", "Rechnung", "Sonstiges"],
            page.FindAll("[data-testid^=kind-row-] b").Select(b => b.TextContent.Trim()).ToList());
        var own = page.Find("[data-testid=kind-row-custom-1234567890abcdef]");
        Assert.Contains("eigene", own.TextContent, StringComparison.Ordinal);
        Assert.Contains("deaktiviert", own.TextContent, StringComparison.Ordinal);
        Assert.Contains("eingebaut: Schreiben", page.Find("[data-testid=kind-row-letter]").TextContent, StringComparison.Ordinal);
        Assert.Contains("3 Jahre ab Jahresende", page.Markup, StringComparison.Ordinal);
        Assert.Contains("keine Frist", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void AdministratorsSeeAllPointsAsTabs()
    {
        _api.OnJson("GET /api/admin/settings", new AdminSettingsDto { FileSizeCeilingMegabytes = 100 })
            .OnJson("GET /api/audit", new List<MyDocs.Shared.Audit.AuditEntryDto>())
            .OnJson("GET /api/admin/users", new List<AdminUserDto>());
        Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo("admin?tab=users");

        var page = Render<AdminPage>();

        page.WaitForElement("[data-testid=users-panel]");
        Assert.Equal(["Allgemein", "Dateinamen", "E-Mail", "Mail-Eingang", "Posteingangsregeln", "ntfy", "Verarbeitung", "Formate", "Dokumentarten", "PDF", "Sicherung", "Benutzer", "Protokoll", "Papierkorb", "Gesamtes Protokoll"],
            page.FindAll(".mud-tab").Select(t => t.TextContent.Trim()).ToList());
        Assert.Empty(page.FindAll("[data-testid=settings-save]"));
    }

    /// <summary>Dateinamen (299): Vorschau beim Tippen, Fehler vor dem Speichern, Zurück zur Vorgabe.</summary>
    [Fact]
    public void FileNamesShowAPreviewAndAreCheckedBeforeSaving()
    {
        AdminSettingsDto? sent = null;
        _api.OnJson("GET /api/admin/settings", new AdminSettingsDto { FileSizeCeilingMegabytes = 100 })
            .On("PUT /api/admin/settings", request =>
            {
                sent = request.Content!.ReadFromJsonAsync<AdminSettingsDto>().GetAwaiter().GetResult();
                return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = JsonContent.Create(sent!) };
            });
        var page = Render<AdminPage>();
        OpenTab(page, "Dateinamen");
        page.WaitForAssertion(() => Assert.Contains("Hausrat Gartenstraße - Prämie für das neue Versicherungsjahr - 2026-03-09.pdf",
            page.Find("[data-testid=file-name-download-preview]").TextContent, StringComparison.Ordinal));
        // Jedes Beispiel der Hilfe im Reiter ergibt etwas.
        Assert.DoesNotContain(page.FindAll("[data-testid=file-name-options] tbody tr, [data-testid=file-name-placeholders] tbody tr"), r => r.Children[1].TextContent.Trim().Length == 0);

        page.Find("input[data-testid=file-name-stored]").Input("{Objekt}");
        Assert.Contains("gehen nur beim Herunterladen", page.Markup, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("[data-testid=file-name-stored-preview]"));
        page.Find("[data-testid=settings-save]").Click();
        page.WaitForElement("[data-testid=settings-errors]");
        Assert.Null(sent);

        page.Find("[data-testid=file-names-reset]").Click();
        page.Find("input[data-testid=file-name-download]").Input("{Datum:TT.MM.JJ} {Titel:max 15,GROSS}");
        Assert.Contains("09.03.26 PRÄMIE FÜR DAS.pdf", page.Find("[data-testid=file-name-download-preview]").TextContent, StringComparison.Ordinal);
        page.Find("[data-testid=settings-save]").Click();
        page.WaitForAssertion(() => Assert.NotNull(sent));
        Assert.Equal(("{Titel} - {Datum}", "{Datum:TT.MM.JJ} {Titel:max 15,GROSS}"), (sent!.FileNames.Stored, sent.FileNames.Download));
    }

    /// <summary>Mitglieder sehen nur Protokoll und Papierkorb; die Einstellungen werden gar nicht erst geladen.</summary>
    [Fact]
    public void MembersOnlySeeLogAndTrash()
    {
        _auth.SetAuthorized("Bea").SetRoles(HouseholdRoles.Member);
        _api.OnJson("GET /api/audit", new List<MyDocs.Shared.Audit.AuditEntryDto>());

        var page = Render<AdminPage>();

        page.WaitForElement("[data-testid=audit-panel]");
        Assert.Equal(["Protokoll", "Papierkorb"], page.FindAll(".mud-tab").Select(t => t.TextContent.Trim()).ToList());
        Assert.DoesNotContain("GET /api/admin/settings", _api.Calls);
    }

    [Fact]
    public void MembersSeeWhereToForwardTheirMail()
    {
        _api.OnJson("GET /api/account/notifications", new NotificationSettingsDto(MailLanguages.German, 7, null, true, false)
        {
            MailInAddress = "dokumente@example.test",
            MailSenders = ["bea.privat@example.org"],
        });

        var page = Render<NotificationsPage>();

        page.WaitForAssertion(() => Assert.Equal("dokumente@example.test", page.Find("[data-testid=mail-in-address]").TextContent));
        Assert.Contains("bea.privat@example.org", page.Find("textarea[data-testid=mail-senders]").TextContent + page.Find("textarea[data-testid=mail-senders]").GetAttribute("value"), StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutMailAndNtfyTheNotificationPageSaysSo()
    {
        _api.OnJson("GET /api/account/notifications", new NotificationSettingsDto(MailLanguages.German, 7, null, false, false));

        var page = Render<NotificationsPage>();

        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("[data-testid=nothing-configured]")));
    }

    [Fact]
    public void ThinningIsOffUntilSwitchedOnAndThePreviewUsesTheFormValues()
    {
        AdminSettingsDto? sent = null;
        VersionThinningDto? asked = null;
        _api.OnJson("GET /api/admin/settings", new AdminSettingsDto { FileSizeCeilingMegabytes = 100 })
            .On("POST /api/admin/settings/thinning-preview", request =>
            {
                asked = request.Content!.ReadFromJsonAsync<VersionThinningDto>().GetAwaiter().GetResult();
                return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = JsonContent.Create(new VersionThinningPreviewDto(2, 7, 3 * 1024 * 1024)) };
            })
            .On("PUT /api/admin/settings", request =>
            {
                sent = request.Content!.ReadFromJsonAsync<AdminSettingsDto>().GetAwaiter().GetResult();
                return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = JsonContent.Create(sent!) };
            });

        var page = Render<AdminPage>();
        page.WaitForAssertion(() => Assert.Contains("Alte Versionen ausdünnen", page.Markup, StringComparison.Ordinal));
        page.Find("input[data-testid=thinning-daily]").Change("10");
        page.Find("[data-testid=thinning-preview]").Click();
        Assert.DoesNotContain("POST /api/admin/settings/thinning-preview", _api.Calls);

        page.Find("input[data-testid=thinning-daily]").Change("180");
        page.Find("[data-testid=thinning-preview]").Click();
        page.WaitForAssertion(() => Assert.Contains("7 Versionen aus 2 Dokumenten", page.Find("[data-testid=thinning-preview-result]").TextContent, StringComparison.Ordinal));
        Assert.Equal((30, 180), (asked!.KeepAllDays, asked.DailyUntilDays));

        page.Find("input[data-testid=thinning-enabled]").Change(true);
        page.Find("[data-testid=settings-save]").Click();
        page.WaitForAssertion(() => Assert.True(sent?.Thinning is { Enabled: true, KeepAllDays: 30, DailyUntilDays: 180 }));
    }

    private static void OpenTab(IRenderedComponent<AdminPage> page, string title) =>
        page.WaitForAssertion(() => page.FindAll(".mud-tab").First(t => t.TextContent.Trim() == title).Click());

    [Fact]
    public void AnInvalidTopicIsNotSaved()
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
        page.WaitForElement("input[data-testid=ntfy-topic]").Change("mit leerzeichen");

        page.Find("[data-testid=notifications-save]").Click();
        Assert.DoesNotContain("PUT /api/account/notifications", _api.Calls);

        page.Find("input[data-testid=ntfy-topic]").Change("mydocs-anna");
        page.Find("[data-testid=notifications-save]").Click();
        page.WaitForAssertion(() => Assert.Equal(("mydocs-anna", (int?)7), (sent?.NtfyTopic, sent?.DigestHour)));
    }

    /// <summary>Posteingangsregeln (254): Liste mit Bedingungen und Wirkungen; ein gelöschter Eintrag ist markiert.</summary>
    [Fact]
    public void TheInboxRulesTabListsRulesWithConditionsAndActions()
    {
        var carl = Guid.NewGuid();
        _api.OnJson("GET /api/admin/settings", new AdminSettingsDto { FileSizeCeilingMegabytes = 100 })
            .OnJson("GET /api/audit", new List<MyDocs.Shared.Audit.AuditEntryDto>())
            .OnJson("GET /api/objects", new List<MyDocs.Shared.Objects.ObjectSummaryDto>())
            .OnJson("GET /api/persons", new List<PersonDto> { new(carl, "Carl", null, Guid.NewGuid(), null) })
            .OnJson("GET /api/admin/inbox-rules", new InboxRuleSettingsDto
            {
                Rules =
                [
                    new InboxRuleDto { Id = Guid.NewGuid(), Name = "Strom", Source = "mail", Keywords = ["Stadtwerke", "Abrechnung"], Kind = "invoice", PersonId = carl },
                    new InboxRuleDto { Id = Guid.NewGuid(), Name = "Alt", Enabled = false, Keywords = ["Police"], ObjectIds = [Guid.NewGuid()] },
                ],
            });
        Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo("admin?tab=inbox-rules");

        var page = Render<AdminPage>();

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("[data-testid=inbox-rules] tbody tr").Count));
        var rows = page.FindAll("[data-testid=inbox-rules] tbody tr");
        Assert.Contains("„Stadtwerke“ und „Abrechnung“", rows[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("Posteingang: Carl", rows[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("Rechnung", rows[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("(Eintrag gelöscht)", rows[1].TextContent, StringComparison.Ordinal);
    }
}
