using Microsoft.AspNetCore.Components;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Templates;

namespace MyDocs.UI.Services;

/// <summary>
/// Wohin „Bearbeiten“ führt (185): Kapiteldokumente und Textdateien in den eingebauten Editor (Browser und Desktop),
/// Office per Check-out im Desktop-Client; im Browser bleibt Office zum Ansehen.
/// </summary>
public static class DocumentEditing
{
    public static async Task OpenAsync(DocumentDto document, string editMode, IDesktopPlatform? desktop, NavigationManager navigation)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(navigation);
        switch (editMode)
        {
            case EditModes.Chapters:
                navigation.NavigateTo($"documents/{document.Id}/edit");
                break;
            case EditModes.Text:
                navigation.NavigateTo($"documents/{document.Id}/text");
                break;
            case EditModes.Checkout when desktop is not null:
                await desktop.EditAsync(document.Id);
                break;
        }
    }
}
