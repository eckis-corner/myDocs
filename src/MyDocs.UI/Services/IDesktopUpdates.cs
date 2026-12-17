namespace MyDocs.UI.Services;

/// <summary>Automatische Aktualisierung des Desktop-Clients (241); im Browser nicht vorhanden.</summary>
public interface IDesktopUpdates
{
    /// <summary>Version des Clients selbst; die des Servers kann davon abweichen (274).</summary>
    string? CurrentVersion { get; }

    /// <summary>Geladene Version, die auf den Neustart wartet; null, solange keine da ist.</summary>
    string? ReadyVersion { get; }

    event Action? Changed;

    /// <summary>Beendet den Client, spielt das Update ein und startet neu.</summary>
    void RestartNow();
}
