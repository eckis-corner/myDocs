using Microsoft.Extensions.Localization;
using MudBlazor;
using MyDocs.ApiClient;
using MyDocs.UI.Resources;

namespace MyDocs.UI.Services;

/// <summary>
/// Führt eine Mehrfachaktion Zeile für Zeile aus. Rechte und Regeln prüft der Server je Zeile; geht eine nicht, laufen
/// die übrigen weiter, und die Meldung nennt am Ende Anzahl und ersten Grund.
/// </summary>
public sealed class BulkRunner(ISnackbar snackbar, IStringLocalizer<SharedResource> texts)
{
    /// <param name="errorPrefix">Gruppe der Fehlertexte, etwa <c>DocumentError</c>.</param>
    /// <param name="summary">Meldung, wenn alles geklappt hat; sonst steht dort nur die Anzahl.</param>
    public async Task RunAsync<T>(IEnumerable<T> items, Func<T, Task> action, string errorPrefix, Func<string>? summary = null)
    {
        List<T> all = [.. items];
        var done = 0;
        string? error = null;
        foreach (var item in all)
        {
            try
            {
                await action(item);
                done++;
            }
            catch (ApiException exception)
            {
                error ??= texts[$"{errorPrefix}_{exception.Code}"] is { ResourceNotFound: false } text ? text.Value : texts["ErrorUnhandled"].Value;
            }
            catch (ObjectValidationException)
            {
                error ??= texts["BulkObjectInvalid"].Value;
            }
            catch (HttpRequestException)
            {
                error = texts["DesktopOffline"].Value;
                break;
            }
        }

        if (error is null)
        {
            snackbar.Add(summary?.Invoke() ?? texts["BulkDone", done], Severity.Success);
        }
        else
        {
            snackbar.Add(texts["BulkPartly", done, all.Count, error], Severity.Warning);
        }
    }
}
