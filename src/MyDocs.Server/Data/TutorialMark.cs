namespace MyDocs.Server.Data;

/// <summary>Was eine Person im Tutorial von Hand gesetzt hat (275); die Automatik liest das Protokoll und speichert nichts.</summary>
public sealed class TutorialMark
{
    public Guid UserId { get; set; }

    public string Key { get; set; } = string.Empty;

    public string State { get; set; } = string.Empty;

    public DateTimeOffset At { get; set; }
}
