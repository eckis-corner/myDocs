using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MyDocs.ApiClient;
using MyDocs.UI;
using MyDocs.UI.Components;
using MyDocs.UI.Services;

namespace MyDocs.Tests;

/// <summary>Download im Vorschaudialog (298): im Browser über den Link der API, im Desktop-Client in den Downloads-Ordner.</summary>
public sealed class DocumentPreviewDialogTests : BunitContext
{
    private const string Path = "api/documents/1/chapters/preview/2?download=true";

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
        parameters.Add(d => d.Url, "api/documents/1/chapters/preview/2");
        parameters.Add(d => d.ContentType, "application/pdf");
        await provider.InvokeAsync(() => dialogs.ShowAsync<DocumentPreviewDialog>("Vorschau", parameters));
        return provider;
    }

    [Fact]
    public async Task InTheBrowserTheDownloadIsALink()
    {
        var provider = await ShowAsync(new DialogParameters<DocumentPreviewDialog> { { d => d.DownloadPath, Path } });

        Assert.Equal(Path, provider.WaitForElement("[data-testid=preview-download]").GetAttribute("href"));
        Assert.Empty(provider.FindAll("[data-testid=preview-open]"));
    }

    [Fact]
    public async Task TheDesktopClientOffersOpeningAndDownloading()
    {
        var desktop = new FakeOfflineDesktop();
        Services.AddSingleton<IDesktopPlatform>(desktop);
        var provider = await ShowAsync(new DialogParameters<DocumentPreviewDialog> { { d => d.DownloadPath, Path }, { d => d.FileName, "Entwurf.pdf" } });

        var download = provider.WaitForElement("[data-testid=preview-download]");
        Assert.Null(download.GetAttribute("href"));
        download.Click();
        provider.Find("[data-testid=preview-open]").Click();

        Assert.Equal([Path], desktop.Downloads);
        Assert.Equal([(Path, "Entwurf.pdf")], desktop.Opened);
    }
}
