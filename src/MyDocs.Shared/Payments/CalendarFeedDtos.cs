namespace MyDocs.Shared.Payments;

/// <summary>Was das Kalender-Abo enthält (263).</summary>
public sealed record CalendarFeedOptions(bool Cancellations = true, bool Ends = true, bool Debits = false, bool Reminders = false);

/// <summary>Kalender-Abo des eigenen Kontos. Die Adresse ist nur direkt nach dem Anlegen dabei; gespeichert ist nur ihr Hash.</summary>
public sealed record CalendarFeedDto(bool Active, DateTimeOffset? CreatedAt, CalendarFeedOptions Options, string? Url = null);
