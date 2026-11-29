using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MyDocs.ApiClient;
using MyDocs.Shared;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Search;
using MyDocs.UI;
using MyDocs.UI.Components;
using MyDocs.UI.Pages;

namespace MyDocs.Tests;

/// <summary>Oberfläche zu steuerlich relevanten Dokumenten (180): Seite „Steuern“, Suchfilter, Angaben am Dokument.</summary>
public sealed class TaxPageTests : BunitContext
{
    private static readonly Guid ObjectId = Guid.NewGuid();
    private readonly FakeApi _api = new();

    public TaxPageTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
        AddAuthorization().SetAuthorized("Anna").SetRoles(HouseholdRoles.Member);
        _api.OnJson("GET /api/info", new AppInfoDto("0.1.0", 100));
    }

    private static TaxOverviewDto Overview(int year) => new(year, [2026, 2025, 2024],
    [
        new(Guid.NewGuid(), "Lohnsteuerbescheinigung", "payslip", new DateOnly(2025, 12, 31), TaxCategories.Employment, ObjectId, "Arbeitgeber", "employment",
            "lohn.pdf", "application/pdf", "application/pdf", false),
        new(Guid.NewGuid(), "Rechnung Maler", null, null, TaxCategories.Household, ObjectId, "Malerarbeiten", "invoice", "maler.pdf", "application/pdf", null, true),
    ],
    [new(ObjectId, "Malerarbeiten", "invoice", TaxCategories.Household, 1200m)]);

    [Fact]
    public void TheTaxPageGroupsTheDocumentsByCategory()
    {
        _api.OnJson("GET /api/taxes", Overview(2025));
        Services.GetRequiredService<NavigationManager>().NavigateTo("taxes?year=2025");

        var page = Render<TaxesPage>();

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("[data-testid=tax-document]").Count));
        Assert.Equal(["Arbeit & Beruf (1)", "Handwerker & haushaltsnahe Dienste (1)"], page.FindAll("[data-testid=tax-category]").Select(e => e.TextContent.Trim()));
        Assert.Contains("Steuerlich relevante Dokumente 2025", page.Markup, StringComparison.Ordinal);
        Assert.Single(page.FindAll("[data-testid=tax-via-entry]"));
        Assert.Contains("1.200,00 €", page.Find("[data-testid=tax-entries]").TextContent, StringComparison.Ordinal);
        Assert.All(page.FindAll("[data-testid=tax-document-object]"), a => Assert.Equal($"object/{ObjectId}", a.GetAttribute("href")));
    }

    [Fact]
    public void ATaxYearWithoutDocumentsSaysSo()
    {
        _api.OnJson("GET /api/taxes", new TaxOverviewDto(2024, [2026, 2025, 2024], [], []));

        var page = Render<TaxesPage>();

        page.WaitForAssertion(() => Assert.Contains("Für 2024 ist noch kein Dokument", page.Find("[data-testid=tax-documents-empty]").TextContent, StringComparison.Ordinal));
    }

    [Fact]
    public void FiltersAloneStartASearch()
    {
        string? sent = null;
        _api.On("GET /api/search", request =>
        {
            sent = request.RequestUri!.Query;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new List<SearchHitDto> { new(SearchKinds.Document, Guid.NewGuid(), "Jahressteuerbescheinigung", null, ObjectId, "Depot", null) }),
            };
        });
        Services.GetRequiredService<NavigationManager>().NavigateTo("search?taxYear=2025&taxCategory=capital");

        var page = Render<SearchPage>();

        page.WaitForAssertion(() => Assert.Contains("Jahressteuerbescheinigung", page.Markup, StringComparison.Ordinal));
        Assert.Contains("taxYear=2025", sent, StringComparison.Ordinal);
        Assert.Contains("taxCategory=capital", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("kind=", sent, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDocumentListShowsTheTaxYearAndLinksToTheTaxPage()
    {
        _api.OnJson($"GET /api/objects/{ObjectId}/documents", new List<DocumentDto>
        {
            new(Guid.NewGuid(), "Lohnsteuerbescheinigung", null, null, [new(1, "lohn.pdf", "application/pdf", 3, DateTimeOffset.UtcNow, "Anna") { Processing = ProcessingStates.Done }],
                [ObjectId], true, DateTimeOffset.UtcNow, null) { TaxYear = 2025, TaxCategory = TaxCategories.Employment },
        });

        var list = Render<DocumentList>(p => p.Add(d => d.ObjectId, ObjectId));

        var tax = list.WaitForElement("[data-testid=document-tax]");
        Assert.Equal("Steuer 2025 · Arbeit & Beruf", tax.TextContent.Trim());
        Assert.Equal("taxes?year=2025", tax.GetAttribute("href"));
    }

    [Fact]
    public async Task SwitchingTaxRelevanceOnSuggestsTheYearOfTheDocumentDate()
    {
        var document = new DocumentDto(Guid.NewGuid(), "Spendenquittung", new DateOnly(2024, 3, 1), null,
            [new(1, "spende.pdf", "application/pdf", 3, DateTimeOffset.UtcNow, "Anna")], [ObjectId], true, DateTimeOffset.UtcNow, null);
        var provider = Render<MudDialogProvider>();
        var dialogs = Services.GetRequiredService<IDialogService>();
        IDialogReference? reference = null;
        await provider.InvokeAsync(async () => reference = await dialogs.ShowAsync<DocumentDialog>("Bearbeiten", new DialogParameters<DocumentDialog> { { d => d.Document, document } }));

        provider.WaitForElement("input[type=checkbox]").Change(true);
        Assert.Equal("2024", provider.WaitForElement("[data-testid=document-tax-year]").GetAttribute("value"));
        provider.Find("[data-testid=document-save]").Click();

        var result = await reference!.Result;
        var request = Assert.IsType<DocumentUpdateRequest>(result!.Data);
        Assert.Equal((2024, null), (request.TaxYear, request.TaxCategory));
    }

    [Fact]
    public void SuggestionsCanBeAcceptedOnTheTaxPageAndTheExportLinksToTheZip()
    {
        var suggested = Guid.NewGuid();
        _api.OnJson("GET /api/taxes", Overview(2025) with
        {
            Suggestions = [new(suggested, "Scan 0042", null, null, TaxCategories.Donations, ObjectId, "Tierheim", "contact", "scan.pdf", "application/pdf", null, false)
                { Hint = "Zuwendungsbestätigung", CanEdit = true }],
        });
        _api.OnJson($"PUT /api/documents/{suggested}/tax-suggestion", new DocumentDto(suggested, "Scan 0042", null, null,
            [new(1, "scan.pdf", "application/pdf", 3, DateTimeOffset.UtcNow, "Anna")], [ObjectId], true, DateTimeOffset.UtcNow, null));
        Services.GetRequiredService<NavigationManager>().NavigateTo("taxes?year=2025");

        var page = Render<TaxesPage>();

        var row = page.WaitForElement("[data-testid=tax-suggestion]");
        Assert.Contains("Spenden & Beiträge · erkannt: Zuwendungsbestätigung", row.TextContent, StringComparison.Ordinal);
        Assert.Equal("api/taxes/2025/export?lang=de", page.Find("[data-testid=tax-export]").GetAttribute("href"));

        page.Find("[data-testid=tax-suggestion-accept]").Click();
        page.WaitForAssertion(() => Assert.Contains($"PUT /api/documents/{suggested}/tax-suggestion", _api.Calls));
    }

    [Fact]
    public void TheDocumentListOffersTheSuggestion()
    {
        var id = Guid.NewGuid();
        _api.OnJson($"GET /api/objects/{ObjectId}/documents", new List<DocumentDto>
        {
            new(id, "Scan", null, null, [new(1, "scan.pdf", "application/pdf", 3, DateTimeOffset.UtcNow, "Anna") { Processing = ProcessingStates.Done }],
                [ObjectId], true, DateTimeOffset.UtcNow, null) { TaxSuggestion = new(2025, TaxCategories.Employment, "Lohnsteuerbescheinigung") },
        });
        _api.OnJson($"PUT /api/documents/{id}/tax-suggestion", new DocumentDto(id, "Scan", null, null,
            [new(1, "scan.pdf", "application/pdf", 3, DateTimeOffset.UtcNow, "Anna")], [ObjectId], true, DateTimeOffset.UtcNow, null));

        var list = Render<DocumentList>(p => p.Add(d => d.ObjectId, ObjectId).Add(d => d.CanEdit, true));

        var suggestion = list.WaitForElement("[data-testid=document-tax-suggestion]");
        Assert.Contains("Steuerlich relevant für 2025? Arbeit & Beruf (erkannt: Lohnsteuerbescheinigung)", suggestion.TextContent, StringComparison.Ordinal);
        list.Find("[data-testid=document-tax-reject]").Click();
        list.WaitForAssertion(() => Assert.Contains($"PUT /api/documents/{id}/tax-suggestion", _api.Calls));
    }

    [Fact]
    public void ReadersSeeNoSuggestion()
    {
        _api.OnJson($"GET /api/objects/{ObjectId}/documents", new List<DocumentDto>
        {
            new(Guid.NewGuid(), "Scan", null, null, [new(1, "scan.pdf", "application/pdf", 3, DateTimeOffset.UtcNow, "Anna") { Processing = ProcessingStates.Done }],
                [ObjectId], false, DateTimeOffset.UtcNow, null) { TaxSuggestion = new(2025, TaxCategories.Employment, "Lohnsteuerbescheinigung") },
        });

        var list = Render<DocumentList>(p => p.Add(d => d.ObjectId, ObjectId));

        list.WaitForElement("[data-testid=document-row]");
        Assert.Empty(list.FindAll("[data-testid=document-tax-suggestion]"));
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
