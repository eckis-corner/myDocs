using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MyDocs.UI.Resources;

namespace MyDocs.UI.Services;

/// <summary>
/// Herunterladen überall gleich (298): im Browser ein Link auf die API, im Desktop-Client legt der Host die Datei in den
/// Downloads-Ordner und die Meldung bietet an, sie dort zu zeigen.
/// </summary>
public sealed class Downloader(IServiceProvider services, ISnackbar snackbar, IStringLocalizer<SharedResource> texts)
{
    private IDesktopPlatform? Desktop => services.GetService<IDesktopPlatform>();

    /// <summary>Adresse für den Link; null im Desktop-Client, dort <see cref="SaveAsync"/>.</summary>
    public string? Href(string apiPath) => Desktop is null ? apiPath : null;

    /// <summary>Im Desktop-Client speichern; im Browser folgt der Link selbst.</summary>
    public async Task SaveAsync(string apiPath)
    {
        if (Desktop is not { } desktop)
        {
            return;
        }

        try
        {
            var path = await desktop.DownloadAsync(apiPath);
            snackbar.Add(texts["DownloadSaved", Path.GetFileName(path)], Severity.Success, options =>
            {
                options.Action = texts["DownloadShow"];
                options.OnClick = _ =>
                {
                    desktop.ShowInFolder(path);
                    return Task.CompletedTask;
                };
            });
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            snackbar.Add(texts["DownloadFailed"], Severity.Error);
        }
    }
}
