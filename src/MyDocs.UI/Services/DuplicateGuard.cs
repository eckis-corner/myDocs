using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MyDocs.ApiClient;
using MyDocs.Shared.Documents;
using MyDocs.UI.Components;
using MyDocs.UI.Resources;

namespace MyDocs.UI.Services;

/// <summary>Trotzdem hochladen (<see cref="VersionOf"/> null) oder als neue Version dieses Dokuments.</summary>
public sealed record DuplicateChoice(Guid? VersionOf);

/// <summary>Hochladen von Hand mit Rückfrage, wenn die Datei vermutlich schon vorhanden ist (300).</summary>
public sealed class DuplicateGuard(IDialogService dialogs, DocumentClient documents, ISnackbar snackbar, IStringLocalizer<SharedResource> texts)
{
    /// <param name="upload">Lädt hoch; das zweite Argument verlangt die Prüfung.</param>
    /// <returns>Ergebnis des Hochladens; null, wenn die Person es lässt oder eine neue Version daraus wurde.</returns>
    public async Task<T?> UploadAsync<T>(IBrowserFile file, long maxBytes, Func<Stream, bool, Task<T>> upload)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(upload);
        IReadOnlyList<DuplicateDto> matches;
        try
        {
            await using var stream = file.OpenReadStream(maxBytes);
            return await upload(stream, true);
        }
        catch (ApiException exception) when (exception.Code == DocumentErrors.Duplicate)
        {
            matches = exception.Duplicates;
        }

        var parameters = new DialogParameters<DuplicateDialog> { { d => d.FileName, file.Name }, { d => d.Matches, matches } };
        var dialog = await dialogs.ShowAsync<DuplicateDialog>(texts["DuplicateTitle"], parameters, new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true });
        if (await dialog.Result is not { Canceled: false, Data: DuplicateChoice choice })
        {
            return null;
        }

        await using var again = file.OpenReadStream(maxBytes);
        if (choice.VersionOf is { } id)
        {
            var document = await documents.AddVersionAsync(id, again, file.Name, file.ContentType);
            snackbar.Add(texts["DuplicateVersionAdded", document.Title], Severity.Success);
            return null;
        }

        return await upload(again, false);
    }
}
