using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MyDocs.ApiClient;
using MyDocs.UI;
using MyDocs.UI.Components;

namespace MyDocs.Tests;

/// <summary>Download im Vorschaudialog: Dokumente über die API, das Entwurfs-PDF des Kapiteleditors als Blob oder im Desktop.</summary>
public sealed class DocumentPreviewDialogTests : BunitContext
{
    public DocumentPreviewDialogTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(new FakeApi()) { BaseAddress = new Uri("http://localhost/") });
    }

    private async Task<IRenderedComponent<MudDialogProvider>> ShowAsync(DialogParameters<DocumentPreviewDialog> parameters)
    {
        var provider = Render<MudDialogProvider>();
        var dialogs = Services.GetRequiredService<IDialogService>();
        parameters.Add(d => d.Url, "blob:http://localhost/vorschau");
        parameters.Add(d => d.ContentType, "application/pdf");
        await provider.InvokeAsync(() => dialogs.ShowAsync<DocumentPreviewDialog>("Vorschau", parameters));
        return provider;
    }

    [Fact]
    public async Task TheDraftPdfIsSavedFromTheBlobUnderItsName()
    {
        var provider = await ShowAsync(new DialogParameters<DocumentPreviewDialog>
        {
            { d => d.DownloadUrl, "blob:http://localhost/vorschau" },
            { d => d.DownloadName, "Gartenhaus (Entwurf).pdf" },
        });

        var download = provider.WaitForElement("[data-testid=preview-download]");
        Assert.Equal("blob:http://localhost/vorschau", download.GetAttribute("href"));
        Assert.Equal("Gartenhaus (Entwurf).pdf", download.GetAttribute("download"));
    }

    [Fact]
    public async Task ADocumentDownloadKeepsTheNameFromTheServer()
    {
        var provider = await ShowAsync(new DialogParameters<DocumentPreviewDialog>
        {
            { d => d.DownloadUrl, "api/documents/1/content?download=true" },
        });

        Assert.False(provider.WaitForElement("[data-testid=preview-download]").HasAttribute("download"));
    }

    [Fact]
    public async Task WithoutALinkTheDownloadOpensWhatTheCallerGives()
    {
        var opened = false;
        var provider = await ShowAsync(new DialogParameters<DocumentPreviewDialog>
        {
            { d => d.Open, () => { opened = true; return Task.CompletedTask; } },
        });

        provider.WaitForElement("[data-testid=preview-download]").Click();

        Assert.True(opened);
    }
}
