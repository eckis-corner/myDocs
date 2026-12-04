using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;
using MudBlazor;
using MyDocs.Shared.Documents;
using MyDocs.UI.Resources;

namespace MyDocs.UI.Services;

public enum WebDavTarget
{
    Office,
    LibreOffice,
    Copy,
}

/// <summary>Öffnet eine Adresse zum Bearbeiten (252) in Office oder LibreOffice oder kopiert sie; für Dokumente und Vorlagen (264).</summary>
public sealed class WebDavOpener(NavigationManager navigation, IJSRuntime js, ISnackbar snackbar, IStringLocalizer<SharedResource> texts)
{
    /// <summary>Name des Programms für „In … bearbeiten“.</summary>
    public static string OfficeName(string fileName) => WebDavApps.OfficeScheme(fileName) switch
    {
        "ms-excel" => "Excel",
        "ms-powerpoint" => "PowerPoint",
        _ => "Word",
    };

    public async Task OpenAsync(WebDavLinkDto link, WebDavTarget target)
    {
        ArgumentNullException.ThrowIfNull(link);
        switch (target)
        {
            case WebDavTarget.Copy:
                snackbar.Add(await js.InvokeAsync<bool>("myDocs.copyText", link.Url) ? texts["DocumentWebDavCopied"] : texts["DocumentWebDavCopyFailed", link.Url], Severity.Info);
                break;
            case WebDavTarget.LibreOffice:
                snackbar.Add(texts["DocumentWebDavOpening", "LibreOffice"], Severity.Info);
                navigation.NavigateTo(WebDavApps.LibreOfficeLink(link), forceLoad: true);
                break;
            default:
                snackbar.Add(texts["DocumentWebDavOpening", OfficeName(link.FileName)], Severity.Info);
                navigation.NavigateTo(WebDavApps.OfficeLink(link)!, forceLoad: true);
                break;
        }
    }
}
