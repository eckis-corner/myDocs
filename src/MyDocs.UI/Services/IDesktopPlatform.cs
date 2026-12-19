namespace MyDocs.UI.Services;

/// <summary>
/// Was nur der Desktop-Client kann (37, 36): Inhalte über das eigene Schema laden, Dateien mit der Standard-App
/// öffnen, abmelden durch Widerruf des Geräts. Im Browser ist kein Dienst registriert.
/// </summary>
public interface IDesktopPlatform
{
    /// <summary>Adresse für <c>img</c> und <c>iframe</c> zu einem API-Pfad wie <c>api/documents/{id}/preview</c>.</summary>
    string ResourceUrl(string apiPath);

    /// <summary>Lädt eine Version herunter und öffnet sie schreibgeschützt mit der Standard-App. Den Namen gibt der Server vor, <paramref name="fileName"/> ist der Ersatz.</summary>
    Task OpenAsync(Guid documentId, int? version, string fileName);

    /// <summary>Lädt eine Datei der API (etwa das Entwurfs-PDF) und öffnet sie schreibgeschützt mit der Standard-App.</summary>
    Task OpenResourceAsync(string apiPath, string fileName);

    /// <summary>Lädt eine Datei der API in den Downloads-Ordner (298) und gibt ihren Pfad zurück; überschreibt nie.</summary>
    Task<string> DownloadAsync(string apiPath);

    /// <summary>Zeigt eine heruntergeladene Datei im Dateimanager.</summary>
    void ShowInFolder(string path);

    /// <summary>Widerruft das Gerät und zeigt wieder „Verbinden“.</summary>
    Task DisconnectAsync();

    /// <summary>Zur Seite „Verbinden“, etwa wenn die Anmeldung abgelaufen ist.</summary>
    void ShowConnect();

    /// <summary>Ausgecheckte Dateien auf diesem Gerät (17).</summary>
    IReadOnlyList<CheckoutInfo> Checkouts { get; }

    event Action? CheckoutsChanged;

    /// <summary>Auschecken und mit der Standard-App öffnen; ist sie schon ausgecheckt, nur öffnen.</summary>
    /// <param name="entryId">Eintrag, an dem geöffnet wird; er steht im Dateinamen (299).</param>
    Task EditAsync(Guid documentId, Guid? entryId = null);

    /// <summary>Letzte Änderungen hochladen, Sperre aufheben, lokale Kopie entfernen; false, wenn noch nicht alles oben ist.</summary>
    Task<bool> CheckInAsync(Guid documentId);

    /// <summary>Lokale Änderungen verwerfen und die Sperre aufheben.</summary>
    Task DiscardAsync(Guid documentId);

    /// <summary>Eingangsordner auf diesem Rechner (19); null, wenn keiner gewählt ist.</summary>
    string? InboxFolder { get; }

    /// <summary>Ordner wählen (Dialog des Systems); false, wenn abgebrochen.</summary>
    Task<bool> ChooseInboxFolderAsync();

    void ClearInboxFolder();

    /// <summary>Auf diesem Gerät offline verfügbare Einträge (251).</summary>
    IReadOnlyList<OfflineInfo> OfflineEntries { get; }

    /// <summary>Letzter erfolgreicher Abgleich des Offline-Stands; null, wenn noch keiner lief.</summary>
    DateTimeOffset? OfflineSyncedAt { get; }

    /// <summary>Fehler des letzten Abgleichs (etwa kein Netz); null, wenn er geklappt hat.</summary>
    string? OfflineError { get; }

    bool IsAvailableOffline(Guid objectId);

    /// <summary>Markiert einen Eintrag für dieses Gerät oder hebt die Markierung auf; markiert lädt sofort.</summary>
    Task SetAvailableOfflineAsync(Guid objectId, bool available);

    /// <summary>Jetzt abgleichen; false, wenn der Server nicht erreichbar war.</summary>
    Task<bool> SyncOfflineAsync();

    event Action? OfflineChanged;
}

/// <summary>Ein offline verfügbarer Eintrag für die Anzeige.</summary>
public sealed record OfflineInfo(Guid ObjectId, string Title, string TypeKey, int Documents, long Size);

/// <summary>Eine ausgecheckte Datei für die Anzeige.</summary>
public sealed record CheckoutInfo(Guid DocumentId, string Title, string FileName, DateTimeOffset CheckedOutAt, bool Pending, bool Conflict, string? Error);
