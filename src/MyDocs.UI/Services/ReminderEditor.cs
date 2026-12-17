using Microsoft.Extensions.Localization;
using MudBlazor;
using MyDocs.ApiClient;
using MyDocs.Shared.Documents;
using MyDocs.UI.Components;
using MyDocs.UI.Resources;

namespace MyDocs.UI.Services;

/// <summary>Öffnet den Dialog „Wiedervorlage“ (266) für eine oder mehrere Dateien und speichert; gleich für Liste, Vorschau, Posteingang und Mehrfachauswahl.</summary>
public sealed class ReminderEditor(IDialogService dialogs, DocumentClient documents, SessionService session, BulkRunner runner, ISnackbar snackbar, IStringLocalizer<SharedResource> texts)
{
    /// <returns>Ob gespeichert wurde; dann lädt der Aufrufer neu.</returns>
    public async Task<bool> EditAsync(IReadOnlyList<Guid> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        DocumentDto? single;
        ReminderOptionsDto options;
        try
        {
            single = ids.Count == 1 ? await documents.GetAsync(ids[0]) : null;
            options = await documents.ReminderOptionsAsync(ids);
        }
        catch (ApiException exception)
        {
            snackbar.Add(texts[$"DocumentError_{exception.Code}"], Severity.Error);
            return false;
        }
        catch (HttpRequestException)
        {
            snackbar.Add(texts["DesktopOffline"], Severity.Warning);
            return false;
        }

        if (single is { CanEdit: false })
        {
            snackbar.Add(texts["DocumentError_forbidden"], Severity.Warning);
            return false;
        }

        var parameters = new DialogParameters<ReminderDialog>
        {
            { d => d.Current, single?.Reminder },
            { d => d.Count, ids.Count },
            { d => d.Options, options },
            { d => d.DefaultPerson, session.Me?.PersonId },
        };
        var title = single is null ? texts["FileReminderTitleMany", ids.Count] : texts["FileReminderTitle", single.Title];
        var dialog = await dialogs.ShowAsync<ReminderDialog>(title, parameters, new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true });
        if (await dialog.Result is not { Canceled: false, Data: DocumentReminderRequest request })
        {
            return false;
        }

        await runner.RunAsync(ids, id => documents.SetReminderAsync(id, request), "DocumentError",
            () => request.On is { } on ? texts["FileReminderSaved", on.ToString("d", System.Globalization.CultureInfo.CurrentCulture)] : texts["FileReminderRemoved"]);
        return true;
    }
}
