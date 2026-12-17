using System.Globalization;
using Microsoft.Extensions.Localization;
using MyDocs.Shared.Documents;
using MyDocs.UI.Resources;

namespace MyDocs.UI.Components;

/// <summary>Anzeige einer Wiedervorlage: „01.03.2027 · alle 12 Monate“ und die Seite der Datei.</summary>
public static class ReminderView
{
    public static string When(DocumentReminderDto reminder, IStringLocalizer<SharedResource> l)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        ArgumentNullException.ThrowIfNull(l);
        var date = reminder.On.ToString("d", CultureInfo.CurrentCulture);
        return reminder.Months switch
        {
            null => date,
            1 => $"{date} · {l["FileReminderMonthly"].Value}",
            { } months => $"{date} · {l["ReviewEvery", months].Value}",
        };
    }

    /// <summary>Eintrag, an dem die Datei liegt, sonst der Posteingang.</summary>
    public static string Href(Guid documentId, Guid? objectId) => objectId is { } id && id != Guid.Empty ? $"object/{id}" : $"inbox?document={documentId}";
}
