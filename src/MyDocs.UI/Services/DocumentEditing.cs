using Microsoft.AspNetCore.Components;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Templates;

namespace MyDocs.UI.Services;

/// <summary>Wohin „Bearbeiten“ führt (185): Office per Check-out im Desktop-Client, sonst nichts (im Browser nur ansehen).</summary>
public static class DocumentEditing
{
    public static async Task OpenAsync(DocumentDto document, string editMode, IDesktopPlatform? desktop, NavigationManager navigation)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(navigation);
        if (editMode == EditModes.Checkout && desktop is not null)
        {
            await desktop.EditAsync(document.Id);
        }
    }
}
