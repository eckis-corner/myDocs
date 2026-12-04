using System.Globalization;
using System.Net.Http.Json;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MyDocs.ApiClient;
using MyDocs.Shared;
using MyDocs.Shared.Auth;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;
using MyDocs.UI;
using MyDocs.UI.Pages;

namespace MyDocs.Tests;

/// <summary>Verträge & Abos aus einer CSV-Datei (260): lesen, umrechnen, kontrollieren, anlegen.</summary>
public sealed class ContractImportTests : BunitContext
{
    private const string Header = "Name,Währung,Preis,Kategorie,Zyklus,Beginn,Ende,Schlagworte,Zahlungskonto,URL,Notizen\r\n";
    private const string Csv = Header
        + "Musik - Familie,EUR,\"17,70 €\",Streaming,Alle 3 Monate,15.01.2025,,,PayPal,https://musik.example,\"\"\"Zeile eins\nZeile zwei\"\"\"\r\n"
        + "Schutz,EUR,\"67,80 €\",Internetdienst,Alle 2 Jahre,02.01.2024,,,,,\r\n"
        + "Altes Heft (Magazin),EUR,103 €,Magazin,Jährlich,01.12.2019,30.11.2020,,,,\r\n"
        + "Vorhanden,USD,\"9,95 $\",Sonstiges,Monatlich,,,,,,\r\n";

    private static readonly Guid Anna = Guid.NewGuid();
    private readonly FakeApi _api = new();

    public ContractImportTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
        AddAuthorization().SetAuthorized("Anna").SetRoles(HouseholdRoles.Member);
        _api.OnJson("GET /api/info", new AppInfoDto("0.1.0", 100))
            .OnJson("GET /api/auth/me", new MeDto(Guid.NewGuid(), "anna@example.test", "Anna", false, HouseholdRoles.Member, Anna, 10))
            .OnJson("GET /api/persons", new List<PersonDto> { new(Anna, "Anna", null, Guid.NewGuid(), null) })
            .OnJson("GET /api/objects", new List<ObjectSummaryDto> { new(Guid.NewGuid(), "contract", "Vorhanden", null, Anna, null, DateTimeOffset.UtcNow, []) });
    }

    [Fact]
    public void RowsBecomeValidContractsAndNothingIsLost()
    {
        var account = Guid.NewGuid();
        var answers = new ContractImportAnswers { Accounts = { ["PayPal"] = account } };
        answers.Common.Set("noticePeriod", "months1");

        var contracts = ContractImport.Read(Csv)!.ConvertAll(r => ContractImport.ToContract(r, answers));

        Assert.All(contracts, c => Assert.Empty(MyDocsCatalog.Validate(MyDocsCatalog.Find("contract")!, c)));
        Assert.All(contracts, c => Assert.Equal("months1", c.Get("noticePeriod")));
        Assert.Equal(["17.70", "67.80", "103", ""], contracts.Select(c => c.Get("cost")));
        Assert.Equal(["quarterly", "twoYearly", "yearly", ""], contracts.Select(c => c.Get("frequency")));
        Assert.Equal(["Musik", "Schutz", "Altes Heft", "Vorhanden"], contracts.Select(c => c.Get("provider")));
        Assert.Equal(account.ToString(), contracts[0].Get("paymentAccount"));
        Assert.Equal(new DateOnly(2020, 11, 30), contracts[2].ExpiresOn);
        Assert.Contains("Zeile eins", contracts[0].Notes, StringComparison.Ordinal);
        Assert.Contains("Zeile zwei\nKategorie: Streaming\nZahlungskonto: PayPal\nURL: https://musik.example", contracts[0].Notes!.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Equal(["2025-01-15", "2024-01-02", "2019-12-01", ""], contracts.Select(c => c.Get("startDate")));
        Assert.Contains("Währung: USD", contracts[3].Notes, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Titel,Preis\r\nA,1")]
    [InlineData("Name,Preis\r\n\"offen,1")]
    public void OtherFilesAreRejected(string csv) => Assert.Null(ContractImport.Read(csv));

    [Fact]
    public void ImportAsksOnceAndCreatesOnlyTickedRowsAfterReview()
    {
        var requests = new List<ObjectSaveRequest>();
        _api.On("POST /api/objects", request =>
        {
            var body = request.Content!.ReadFromJsonAsync<ObjectSaveRequest>().GetAwaiter().GetResult()!;
            requests.Add(body);
            return new HttpResponseMessage { Content = JsonContent.Create(new ObjectDto(Guid.NewGuid(), "contract", body.Data, null, Anna, [], true, true, 1, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null)) };
        });
        Render<MudPopoverProvider>();
        var page = Render<ContractImportPage>();
        page.WaitForAssertion(() => Assert.False(page.Find("[data-testid=import-file] input").HasAttribute("disabled")));

        page.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText(Csv, "abos.csv"));
        page.WaitForElement("[data-testid=import-review]");
        var reminder = page.FindComponent<MyDocs.UI.Components.ReminderSelect>();
        page.InvokeAsync(() => reminder.Instance.ValueChanged.InvokeAsync(4));
        page.Find("[data-testid=import-review]").Click();

        // Bis hierher ist nichts gespeichert; der schon vorhandene Vertrag ist nicht angekreuzt.
        Assert.Contains("Importieren (3)", page.WaitForElement("[data-testid=import-run]").TextContent, StringComparison.Ordinal);
        Assert.Empty(requests);
        page.Find("[data-testid=import-run]").Click();

        page.WaitForAssertion(() => Assert.Contains("3 von 3", page.Find("[data-testid=import-result]").TextContent, StringComparison.Ordinal));
        Assert.Equal(["Musik - Familie", "Schutz", "Altes Heft (Magazin)"], requests.Select(r => r.Data.Title));
        Assert.All(requests, r => Assert.Equal((null, Anna, 4), (r.OwnerPersonId, r.ResponsiblePersonId, r.Data.ReminderWeeks)));
        Assert.Equal([null, null, new DateOnly(2020, 11, 30)], requests.Select(r => r.EndedOn));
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
