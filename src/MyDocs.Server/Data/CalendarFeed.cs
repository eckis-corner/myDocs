namespace MyDocs.Server.Data;

/// <summary>Kalender-Abo einer Person (263). Die geheime Adresse steht nur als SHA-256 hier; eine neue Adresse ersetzt die alte.</summary>
public sealed class CalendarFeed
{
    public Guid UserId { get; set; }

    public byte[] TokenHash { get; set; } = [];

    public bool Cancellations { get; set; } = true;

    public bool Ends { get; set; } = true;

    public bool Debits { get; set; }

    /// <summary>Wiedervorlagen von Dateien mit Titel (269); aus, bis die Person sie einschaltet.</summary>
    public bool Reminders { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
