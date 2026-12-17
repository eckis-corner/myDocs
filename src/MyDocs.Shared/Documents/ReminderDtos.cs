namespace MyDocs.Shared.Documents;

/// <summary>Grenzen und Rechnung der Wiedervorlage von Dateien (266, 267).</summary>
public static class DocumentReminderRules
{
    public const int MaxMonths = 120;

    public const int MaxNoteLength = 200;

    /// <summary>
    /// Nächster Termin nach <paramref name="current"/>, der in der Zukunft liegt. Gezählt wird ab dem ersten Termin der
    /// Reihe, nicht ab dem Erledigen: Der Rhythmus bleibt fest, und aus dem 31. wird nicht dauerhaft der 28.
    /// </summary>
    public static DateOnly Next(DateOnly start, DateOnly current, int months, DateOnly today)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(months, 1);
        var after = current > today ? current : today;
        for (var step = months; ; step += months)
        {
            if (start.AddMonths(step) is var next && next > after)
            {
                return next;
            }
        }
    }
}

/// <summary>Wiedervorlage einer Datei (266): eine je Datei, auf Wunsch alle <paramref name="Months"/> Monate.</summary>
public sealed record DocumentReminderDto(DateOnly On, int? Months, Guid? PersonId, string? Note)
{
    /// <summary>Der Termin ist da, sein Vorgang ist offen.</summary>
    public bool TaskOpen { get; init; }
}

/// <summary>Wiedervorlage setzen; ohne Datum wird sie entfernt. Ein neues Datum verwirft einen offenen Vorgang.</summary>
public sealed record DocumentReminderRequest(DateOnly? On, int? Months = null, Guid? PersonId = null, string? Note = null);

/// <summary>Dokumente, für die eine Wiedervorlage gesetzt werden soll.</summary>
public sealed record ReminderOptionsRequest(IReadOnlyList<Guid> DocumentIds);

/// <summary>Wer alle diese Dokumente sehen darf und damit zuständig sein kann, und wie viele schon eine Wiedervorlage haben.</summary>
public sealed record ReminderOptionsDto(IReadOnlyList<Guid> PersonIds, int Existing);

/// <summary>Geplante, noch nicht fällige Wiedervorlage (269) mit dem ersten Eintrag, den die Person sieht; ohne Eintrag im Posteingang.</summary>
public sealed record PlannedReminderDto(Guid DocumentId, string Title, string Number, DocumentReminderDto Reminder, bool CanEdit, Guid? ObjectId, string? ObjectTitle, string? ObjectTypeKey);
