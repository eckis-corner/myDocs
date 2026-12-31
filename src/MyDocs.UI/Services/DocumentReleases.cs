using Microsoft.Extensions.Localization;
using MudBlazor;
using MyDocs.ApiClient;
using MyDocs.Shared.Documents;
using MyDocs.UI.Components;
using MyDocs.UI.Resources;

namespace MyDocs.UI.Services;

/// <summary>
/// Statuswechsel eines Dokuments (310) mit Rückfrage und Meldung; gleich für Liste, Editoren und Mehrfachauswahl. Null als
/// Ergebnis heißt abgebrochen oder abgelehnt; die Meldung dazu ist dann schon gezeigt.
/// </summary>
public sealed class DocumentReleases(IDialogService dialogs, DocumentClient documents, BulkRunner runner, ISnackbar snackbar, IStringLocalizer<SharedResource> texts)
{
    /// <summary>Fragt nach der Änderungsnotiz; null: abgebrochen.</summary>
    public async Task<string?> AskNoteAsync(string title, string? note)
    {
        var dialog = await dialogs.ShowAsync<ReleaseDialog>(texts["ReleaseTitle", title], new DialogParameters<ReleaseDialog> { { d => d.Note, note } }, Options);
        return await dialog.Result is { Canceled: false, Data: string text } ? text : null;
    }

    public async Task<DocumentDto?> ReleaseAsync(DocumentDto document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return await AskNoteAsync(document.Title, document.Current.Note) is { } note ? await ReleaseAsync(document.Id, note) : null;
    }

    /// <summary>Freigeben mit schon erfragter Notiz, etwa nachdem der Editor gespeichert hat.</summary>
    public Task<DocumentDto?> ReleaseAsync(Guid id, string note) => RunAsync(() => documents.ReleaseAsync(id, note), d => texts["ReleaseDone", d.Title]);

    public async Task<DocumentDto?> WithdrawAsync(DocumentDto document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return await ConfirmAsync("ReleaseWithdraw", texts["ReleaseWithdrawConfirm", document.Title, document.Current.Number])
            ? await RunAsync(() => documents.WithdrawReleaseAsync(document.Id), d => texts["ReleaseWithdrawn", d.Title])
            : null;
    }

    public Task<DocumentDto?> NewDraftAsync(Guid id) => RunAsync(() => documents.NewDraftAsync(id), d => texts["NewDraftCreated", d.Title, d.Current.Number]);

    public async Task<DocumentDto?> DiscardDraftAsync(DocumentDto document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return await ConfirmAsync("DraftDiscard", texts["DraftDiscardConfirm", document.Title, document.Current.Number])
            ? await RunAsync(() => documents.DiscardDraftAsync(document.Id), d => texts["DraftDiscarded", d.Title, d.Current.Number])
            : null;
    }

    /// <summary>Mehrere auf einmal; was kein Entwurf ist, bleibt unberührt.</summary>
    /// <returns>Ob etwas geschehen ist; dann lädt der Aufrufer neu.</returns>
    public async Task<bool> ReleaseAsync(IReadOnlyList<Guid> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dialog = await dialogs.ShowAsync<ReleaseDialog>(texts["ReleaseTitleMany", ids.Count], new DialogParameters<ReleaseDialog> { { d => d.Many, true } }, Options);
        if (await dialog.Result is not { Canceled: false, Data: string note })
        {
            return false;
        }

        var released = 0;
        await runner.RunAsync(ids, async id =>
        {
            var document = await documents.GetAsync(id);
            if (document.Status == ReleaseStates.Draft)
            {
                await documents.ReleaseAsync(id, string.IsNullOrWhiteSpace(note) ? document.Current.Note : note);
                released++;
            }
        }, "DocumentError", () => texts["ReleaseDoneMany", released, ids.Count - released]);
        return true;
    }

    private static DialogOptions Options => new() { MaxWidth = MaxWidth.Small, FullWidth = true };

    private async Task<bool> ConfirmAsync(string action, string text) =>
        await dialogs.ShowMessageBoxAsync(texts[action], text, texts[action], texts["Cancel"]) == true;

    private async Task<DocumentDto?> RunAsync(Func<Task<DocumentDto>> action, Func<DocumentDto, string> done)
    {
        try
        {
            var document = await action();
            snackbar.Add(done(document), Severity.Success);
            return document;
        }
        catch (ApiException exception)
        {
            snackbar.Add(texts[$"DocumentError_{exception.Code}"], Severity.Error);
        }
        catch (HttpRequestException)
        {
            snackbar.Add(texts["DesktopOffline"], Severity.Warning);
        }

        return null;
    }
}
