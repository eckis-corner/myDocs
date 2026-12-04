using System.Globalization;
using System.Net.Http.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MyDocs.ApiClient;
using MyDocs.Shared;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Templates;
using MyDocs.UI;
using MyDocs.UI.Components;
using MyDocs.UI.Pages;

namespace MyDocs.Tests;

/// <summary>Oberfläche für Vorlagen und „Neues Dokument“ (M7.1).</summary>
public sealed class TemplatePageTests : BunitContext
{
    private static readonly Guid ObjectId = Guid.NewGuid();
    private static readonly Guid LetterId = Guid.NewGuid();
    private static readonly Guid BrokerId = Guid.NewGuid();
    private readonly FakeApi _api = new();
    private NewDocumentRequest? _request;

    public TemplatePageTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
        AddAuthorization().SetAuthorized("Anna").SetRoles(HouseholdRoles.Member);
        var now = DateTimeOffset.UtcNow;
        _api.OnJson("GET /api/formats", new List<FormatDto>
            {
                new("docx", null, FormatGroups.Microsoft, EditModes.Checkout, true, false, 2),
                new("xlsx", null, FormatGroups.Microsoft, EditModes.Checkout, true, false, 1),
                new("odt", null, FormatGroups.LibreOffice, EditModes.Checkout, false, false, 1),
            })
            .OnJson("GET /api/templates", new List<TemplateDto>
            {
                new(Guid.NewGuid(), TemplateKinds.File, "Leer", null, "docx", null, true, true, false, false, 1, "Leer.docx", now) { BuiltInKey = "blank-docx" },
                new(LetterId, TemplateKinds.File, "Kündigung", "Brief an Versicherungen", "docx", "cancellation", true, false, false, true, 3, "Kündigung.dotx", now)
                    { Placeholders = ["Empfänger.Adresse", "Betreff", "Foo"], UnknownPlaceholders = ["Foo"] },
                new(Guid.NewGuid(), TemplateKinds.File, "Haushaltsbuch", null, "xlsx", null, false, false, false, true, 1, "Haushaltsbuch.xltx", now),
                new(Guid.NewGuid(), TemplateKinds.File, "Leer", null, "odt", null, true, true, false, false, 1, "Leer.odt", now) { BuiltInKey = "blank-odt" },
                new(Guid.NewGuid(), TemplateKinds.Layout, "Firmenlayout", null, "docx", null, true, false, true, true, 1, "Firma.dotx", now),
            })
            .OnJson("GET /api/persons", new List<PersonDto> { new(Guid.NewGuid(), "Anna", null, null, null) { Address = "Weg 1\n12345 Ort" } })
            .OnJson("GET /api/templates/recipients", new List<RecipientDto>
            {
                new(BrokerId, "Maklerbüro Huber", "Hauptstraße 1\n80331 München", true),
                new(Guid.NewGuid(), "Zahnarzt", null, false),
            })
            .On("POST /api/documents/new", request =>
            {
                _request = request.Content!.ReadFromJsonAsync<NewDocumentRequest>().GetAwaiter().GetResult();
                return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new DocumentDto(Guid.NewGuid(), _request!.Title, null, null,
                        [new(1, "x.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", 1, now, "Anna")], [ObjectId], true, now, null)),
                };
            });
    }

    [Fact]
    public async Task NewDocumentOffersVisibleFormatsAndFillsLetterFieldsFromTheSuggestedContact()
    {
        var provider = Render<MudDialogProvider>();
        Render<MudPopoverProvider>();
        var dialogs = Services.GetRequiredService<IDialogService>();
        IDialogReference? reference = null;
        await provider.InvokeAsync(async () => reference = await dialogs.ShowAsync<NewDocumentDialog>("Neu",
            new DialogParameters<NewDocumentDialog> { { d => d.ObjectId, ObjectId }, { d => d.ObjectTitle, "Haftpflicht" } }));

        provider.WaitForAssertion(() => Assert.Equal(2, provider.FindAll("[data-testid=new-document-format]").Count));
        Assert.Contains("am Eintrag „Haftpflicht“", provider.Markup, StringComparison.Ordinal);
        // Ausgeblendete Formate (odt) erscheinen nicht, nur Word und Excel.
        Assert.DoesNotContain("Writer", provider.Markup, StringComparison.Ordinal);

        // Briefvorlage wählen: Empfänger aus dem vorgeschlagenen Kontakt, Dokumentart aus der Vorlage
        await provider.InvokeAsync(() => provider.FindComponents<MudSelect<Guid?>>()[0].Instance.ValueChanged.InvokeAsync(LetterId));
        provider.WaitForAssertion(() => Assert.Contains("Brief an Versicherungen", provider.Markup, StringComparison.Ordinal));
        Assert.Contains("Hauptstraße 1", provider.Markup, StringComparison.Ordinal);
        provider.Find("[data-testid=new-document-title] input, input[data-testid=new-document-title]").Input("Kündigung Haftpflicht");
        provider.Find("[data-testid=new-document-create]").Click();

        var result = await reference!.Result;
        var created = Assert.IsType<NewDocumentDialog.CreatedDocument>(result!.Data);
        Assert.Equal(EditModes.Checkout, created.EditMode);
        Assert.NotNull(_request);
        Assert.Equal((LetterId, ObjectId, "cancellation", BrokerId), (_request!.TemplateId, _request.ObjectId, _request.Kind, _request.RecipientObjectId));
        Assert.Equal("Maklerbüro Huber", _request.RecipientName);
    }

    [Fact]
    public async Task NewDocumentPreselectsTheChapterDocument()
    {
        var now = DateTimeOffset.UtcNow;
        _api.OnJson("GET /api/formats", new List<FormatDto>
            {
                new("docx", null, FormatGroups.Microsoft, EditModes.Checkout, true, false, 2),
                new("md", null, FormatGroups.Text, EditModes.Chapters, true, false, 1),
            })
            .OnJson("GET /api/templates", new List<TemplateDto>
            {
                new(Guid.NewGuid(), TemplateKinds.File, "Leer", null, "docx", null, true, true, false, false, 1, "Leer.docx", now) { BuiltInKey = "blank-docx" },
                new(Guid.NewGuid(), TemplateKinds.Chapter, "Leer", null, "md", null, true, true, false, false, 1, "Leer.md", now) { BuiltInKey = "blank-md" },
            });
        var provider = Render<MudDialogProvider>();
        Render<MudPopoverProvider>();
        var dialogs = Services.GetRequiredService<IDialogService>();
        await provider.InvokeAsync(() => dialogs.ShowAsync<NewDocumentDialog>("Neu"));

        provider.WaitForAssertion(() => Assert.Equal(2, provider.FindAll("[data-testid=new-document-format]").Count));
        // Die Vorlagenauswahl zeigt die Kapitelvorlage, also ist das Format md vorbelegt.
        Assert.Contains("Leeres Kapiteldokument", provider.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void TemplatesPageListsTemplatesOfTheSelectedKindAndWarnsAboutUnknownPlaceholders()
    {
        var page = Render<TemplatesPage>();

        page.WaitForAssertion(() => Assert.Equal(4, page.FindAll("[data-testid=template-row]").Count));
        Assert.Contains("Leeres Word-Dokument", page.Markup, StringComparison.Ordinal);
        Assert.Contains("mitgeliefert", page.Markup, StringComparison.Ordinal);
        Assert.Contains("privat", page.Markup, StringComparison.Ordinal);
        Assert.Contains("{{Foo}}", page.Find("[data-testid=template-unknown]").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("Firmenlayout", page.Markup, StringComparison.Ordinal);
    }
    [Fact]
    public async Task RenamingABuiltInTemplateKeepsTheTranslatedNameUntilItChanges()
    {
        var provider = Render<MudDialogProvider>();
        Render<MudPopoverProvider>();
        var template = new TemplateDto(Guid.NewGuid(), TemplateKinds.Layout, "myDocs Standard", null, "docx", null, true, true, false, true, 1, "x.dotx", DateTimeOffset.UtcNow) { BuiltInKey = "blank-docx" };
        async Task<TemplateUpdateRequest> SaveAsync(string? name)
        {
            IDialogReference? reference = null;
            await provider.InvokeAsync(async () => reference = await Services.GetRequiredService<IDialogService>()
                .ShowAsync<TemplateDialog>("x", new DialogParameters<TemplateDialog> { { d => d.Template, template } }));
            var input = provider.WaitForElement("input[data-testid=template-name], [data-testid=template-name] input");
            Assert.Equal("Leeres Word-Dokument", input.GetAttribute("value"));
            if (name is not null)
            {
                input.Input(name);
            }

            provider.Find("[data-testid=template-save]").Click();
            return Assert.IsType<TemplateDialog.Result>((await reference!.Result)!.Data).Update;
        }

        Assert.True((await SaveAsync(null)).KeepBuiltInName);
        var renamed = await SaveAsync("Briefpapier");
        Assert.Equal(("Briefpapier", false), (renamed.Name, renamed.KeepBuiltInName));
    }
}
