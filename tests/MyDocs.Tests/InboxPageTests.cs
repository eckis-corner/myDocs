using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.ApiClient;
using MyDocs.Shared.Admin;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.UI;
using MyDocs.UI.Components;
using MyDocs.UI.Pages;

namespace MyDocs.Tests;

/// <summary>Seite „Posteingang“ (M3.3) und Stand der Verarbeitung in den Einstellungen (M3.1).</summary>
public sealed class InboxPageTests : BunitContext
{
    private readonly FakeApi _api = new();

    public InboxPageTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
        AddAuthorization().SetAuthorized("Bea").SetRoles(HouseholdRoles.Member);
    }

    private static InboxItemDto Item(string title, bool household, string? previewType, string source = DocumentSources.Scan) =>
        new(Guid.NewGuid(), title, null, null, source, source == DocumentSources.Mail ? "bea@example.test · Rechnung" : null, household, DateTimeOffset.Now,
            new DocumentVersionDto(1, $"{title}.pdf", "application/pdf", 1234, DateTimeOffset.Now, "Bea") { Processing = ProcessingStates.Done, PreviewType = previewType, HasThumbnail = true },
            null);

    [Fact]
    public void ATaxSuggestionIsPrefilled()
    {
        var item = Item("Scan 0007", household: false, null) with { TaxSuggestion = new(2025, TaxCategories.Employment, "Lohnsteuerbescheinigung") };
        _api.OnJson("GET /api/inbox", new List<InboxItemDto> { item });

        var page = Render<InboxPage>();

        page.WaitForAssertion(() => Assert.Equal("2025", page.Find("input[data-testid=inbox-tax-year]").GetAttribute("value")));
        Assert.Contains("Arbeit &amp; Beruf", page.Markup, StringComparison.Ordinal);
        Assert.Contains("erkannt: Lohnsteuerbescheinigung", page.Find("[data-testid=inbox-tax-hint]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void ItemsAreListedAndTheFirstIsShownWithItsPreview()
    {
        var scan = Item("Scan vom Montag", household: false, "application/pdf");
        var mail = Item("Rechnung Strom", household: true, null, DocumentSources.Mail);
        _api.OnJson("GET /api/inbox", new List<InboxItemDto> { scan, mail });

        var page = Render<InboxPage>();

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("[data-testid=inbox-item]").Count));
        Assert.Contains("Scanner", page.Markup, StringComparison.Ordinal);
        Assert.Contains("Privat", page.Markup, StringComparison.Ordinal);
        Assert.Contains("Haushalt", page.Markup, StringComparison.Ordinal);
        Assert.Contains($"api/documents/{scan.Id}/preview", page.Find("[data-testid=inbox-preview]").GetAttribute("src"), StringComparison.Ordinal);
        Assert.Equal("Scan vom Montag", page.Find("input[data-testid=inbox-title]").GetAttribute("value"));
        // Ohne Eintrag lässt sich nicht zuordnen.
        Assert.True(page.Find("[data-testid=inbox-assign]").HasAttribute("disabled"));

        page.FindAll("[data-testid=inbox-item]")[1].Click();
        page.WaitForAssertion(() => Assert.Contains("bea@example.test · Rechnung", page.Markup, StringComparison.Ordinal));
        Assert.Empty(page.FindAll("[data-testid=inbox-preview]"));
        Assert.Contains("Keine Vorschau", page.Markup, StringComparison.Ordinal);
    }

    /// <summary>Erneut analysieren (258): das Formular zeigt danach, was die Regeln ergeben.</summary>
    [Fact]
    public void AnalyzingAgainShowsTheNewValues()
    {
        var item = Item("Scan 0008", household: true, null);
        var items = new List<InboxItemDto> { item };
        _api.On("GET /api/inbox", _ => new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = System.Net.Http.Json.JsonContent.Create(items) })
            .On($"POST /api/documents/{item.Id}/analyze", _ =>
            {
                items[0] = item with { Title = "Stromrechnung" };
                return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = System.Net.Http.Json.JsonContent.Create(new DocumentAnalysisDto(DocumentAnalysisOutcomes.Changed)) };
            });

        var page = Render<InboxPage>();
        page.WaitForElement("[data-testid=inbox-analyze]").Click();

        page.WaitForAssertion(() => Assert.Equal("Stromrechnung", page.Find("input[data-testid=inbox-title]").GetAttribute("value")));
    }

    [Fact]
    public void AutomaticallyAssignedDocumentsCanBeReturned()
    {
        var assigned = new AutoAssignedDto(Guid.NewGuid(), "Gehalt", "D-000007", DateTimeOffset.Now, "Gehaltsabrechnung", [new(Guid.NewGuid(), "Arbeitgeber", "contract")]);
        _api.OnJson("GET /api/inbox", new List<InboxItemDto>())
            .OnJson("GET /api/inbox/auto-assigned", new List<AutoAssignedDto> { assigned })
            .OnJson($"POST /api/inbox/{assigned.Id}/return", Item("Gehalt", household: true, null));

        var page = Render<InboxPage>();
        page.WaitForElement("input[data-testid=inbox-auto], [data-testid=inbox-auto] input").Change(true);
        page.WaitForAssertion(() => Assert.Contains("Arbeitgeber", page.Find("[data-testid=auto-assigned]").TextContent, StringComparison.Ordinal));
        page.Find("[data-testid=auto-return]").Click();

        page.WaitForAssertion(() => Assert.Contains($"POST /api/inbox/{assigned.Id}/return", _api.Calls));
    }

    [Fact]
    public void APrivateItemCanBeGivenToTheHousehold()
    {
        var item = Item("Wer kümmert sich?", household: false, null);
        _api.OnJson("GET /api/inbox", new List<InboxItemDto> { item })
            .OnJson($"PUT /api/inbox/{item.Id}/owner", item with { Household = true });

        var page = Render<InboxPage>();
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("[data-testid=inbox-to-household]")));
        page.Find("[data-testid=inbox-to-household]").Click();

        page.WaitForAssertion(() => Assert.Contains($"PUT /api/inbox/{item.Id}/owner", _api.Calls));
    }

    [Fact]
    public void AProcessedUploadShowsWhatWasRecognizedWithoutReloading()
    {
        var pending = Item("scan.pdf", household: false, null);
        pending = pending with { Current = pending.Current with { Processing = ProcessingStates.Pending } };
        var objectId = Guid.NewGuid();
        var done = pending with
        {
            Title = "Stromrechnung 2026",
            Current = pending.Current with { Processing = ProcessingStates.Done },
            Suggestions = [new(objectId, "Stadtwerke", "contract", []) { Rule = "Strom" }],
        };
        var loads = 0;
        _api.On("GET /api/inbox", _ => new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = System.Net.Http.Json.JsonContent.Create(new List<InboxItemDto> { Interlocked.Increment(ref loads) == 1 ? pending : done }),
        });

        var page = Render<InboxPage>(p => p.Add(i => i.ProcessingPollInterval, TimeSpan.FromMilliseconds(20)));

        page.WaitForAssertion(() => Assert.Contains("Wird verarbeitet", page.Markup, StringComparison.Ordinal));
        page.WaitForAssertion(() => Assert.DoesNotContain("Wird verarbeitet", page.Markup, StringComparison.Ordinal));
        Assert.Equal("Stromrechnung 2026", page.Find("input[data-testid=inbox-title]").GetAttribute("value"));
        Assert.Contains("Stadtwerke", page.Find("[data-testid=inbox-chosen]").TextContent, StringComparison.Ordinal);
        Assert.Equal(2, loads);
    }

    [Fact]
    public void AnEmptyInboxSaysSo()
    {
        _api.OnJson("GET /api/inbox", new List<InboxItemDto>());

        var page = Render<InboxPage>();

        page.WaitForAssertion(() => Assert.Contains("Der Posteingang ist leer.", page.Find("[data-testid=inbox-empty]").TextContent, StringComparison.Ordinal));
    }

    [Fact]
    public void TheCameraPageStartsWithoutPagesAndOpensTheRearCamera()
    {
        var page = Render<CameraPage>();

        Assert.Contains("Noch keine Seiten.", page.Find("[data-testid=camera-empty]").TextContent, StringComparison.Ordinal);
        var input = page.Find("input[data-testid=camera-take-input]");
        Assert.Equal(("image/*", "environment"), (input.GetAttribute("accept"), input.GetAttribute("capture")));
        Assert.Empty(page.FindAll("[data-testid=camera-save]"));
    }

    [Fact]
    public void TheProcessingPanelShowsTheWorkerAndOffersARetry()
    {
        _api.OnJson("GET /api/admin/processing", new ProcessingStatusDto(true, false, 3, 2, 40))
            .OnJson("POST /api/admin/processing/retry", 2);

        var card = Render<ProcessingPanel>();

        card.WaitForAssertion(() => Assert.Contains("3 warten · 40 fertig · 2 fehlgeschlagen", card.Find("[data-testid=processing-counts]").TextContent, StringComparison.Ordinal));
        Assert.NotEmpty(card.FindAll("[data-testid=processing-down]"));
        card.Find("[data-testid=processing-retry]").Click();
        card.WaitForAssertion(() => Assert.Contains("POST /api/admin/processing/retry", _api.Calls));
    }
}
