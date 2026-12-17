using MyDocs.Shared.Documents;

namespace MyDocs.UI.Components;

/// <summary>Eingaben der Wiedervorlage (266) im Dialog und beim Zuordnen.</summary>
public sealed class ReminderDraft
{
    public DateTime? On { get; set; }

    public int? Months { get; set; }

    public Guid? PersonId { get; set; }

    public string? Note { get; set; }

    public static ReminderDraft From(DocumentReminderDto? reminder, Guid? defaultPerson) => reminder is null
        ? new ReminderDraft { PersonId = defaultPerson }
        : new ReminderDraft { On = reminder.On.ToDateTime(TimeOnly.MinValue), Months = reminder.Months, PersonId = reminder.PersonId, Note = reminder.Note };

    public DocumentReminderRequest ToRequest() =>
        new(On is { } on ? DateOnly.FromDateTime(on) : null, Months, PersonId, string.IsNullOrWhiteSpace(Note) ? null : Note.Trim());
}
