using System.Text.RegularExpressions;
using MyDocs.Desktop.Core;
using Microsoft.Extensions.Localization;
using MyDocs.Desktop.Core.Auth;
using MyDocs.Desktop.Core.Checkout;
using MyDocs.UI.Resources;
using MyDocs.UI.Services;

namespace MyDocs.Desktop;

/// <summary>
/// Was die Oberfläche im Desktop-Client anders macht (37): Inhalte über <c>mydocs://</c> mit dem Gerätetoken,
/// Dateien mit der Standard-App, Abmelden durch Widerruf des Geräts. Ist der Server nicht erreichbar, zeigt der Client
/// „Offline“ statt der Anmeldung (38).
/// </summary>
public sealed partial class DesktopPlatform : IDesktopPlatform
{
    private readonly DeviceSession session;
    private readonly DesktopPaths paths;
    private readonly CheckoutEngine checkouts;
    private readonly IStringLocalizer<SharedResource> texts;
    private readonly DesktopSettingsStore settings;
    private readonly Core.Inbox.InboxFolderWatcher inbox;

    public DesktopPlatform(DeviceSession session, DesktopPaths paths, CheckoutEngine checkouts, IStringLocalizer<SharedResource> texts, DesktopSettingsStore settings,
        Core.Offline.OfflineStore offline)
    {
        this.session = session;
        OfflineStore = offline;
        offline.Changed += () => OfflineChanged?.Invoke();
        // Trennen oder Widerruf (251): Der Offline-Stand gehört zur Verbindung und geht mit ihr.
        session.Changed += () =>
        {
            if (session.State == ConnectionState.Disconnected)
            {
                _ = offline.ClearAsync(CancellationToken.None);
            }
        };
        this.paths = paths;
        this.checkouts = checkouts;
        this.texts = texts;
        this.settings = settings;
        inbox = new Core.Inbox.InboxFolderWatcher(session.CreateApiClient);
        inbox.Uploaded += name => Notify?.Invoke(name, texts["DesktopNoticeInbox"]);
        checkouts.Changed += () => CheckoutsChanged?.Invoke();
        checkouts.Notice += notice => Notify?.Invoke(notice.Title, notice.Kind switch
        {
            CheckoutNoticeKind.Uploaded => texts["DesktopNoticeUploaded"],
            CheckoutNoticeKind.Conflict => texts["DesktopNoticeConflict"],
            _ => texts["DesktopNoticeOffline"],
        });
    }

    /// <summary>Benachrichtigung des Systems (vom Fenster gesetzt).</summary>
    public Action<string, string>? Notify { get; set; }

    /// <summary>Ordnerauswahl des Systems (vom Fenster gesetzt).</summary>
    public Func<Task<string?>>? PickFolder { get; set; }

    public string? InboxFolder => settings.Load().InboxFolder;

    public async Task<bool> ChooseInboxFolderAsync()
    {
        if (PickFolder is null || await PickFolder() is not { Length: > 0 } folder)
        {
            return false;
        }

        settings.Update(s => s with { InboxFolder = folder });
        return true;
    }

    public void ClearInboxFolder() => settings.Update(s => s with { InboxFolder = null });

    public IReadOnlyList<CheckoutInfo> Checkouts =>
        [.. checkouts.Entries.OrderBy(e => e.CheckedOutAt).Select(e => new CheckoutInfo(e.DocumentId, e.Title, e.FileName, e.CheckedOutAt, e.Pending, e.Conflict, e.LastError))];

    public event Action? CheckoutsChanged;

    public async Task EditAsync(Guid documentId, Guid? entryId = null)
    {
        var entry = await checkouts.CheckOutAsync(documentId, entryId, CancellationToken.None);
        SystemShell.Open(entry.Path);
    }

    public async Task<bool> CheckInAsync(Guid documentId)
    {
        try
        {
            await checkouts.CheckInAsync(documentId, CancellationToken.None);
            return true;
        }
        catch (CheckInBlockedException)
        {
            return false;
        }
    }

    public Task DiscardAsync(Guid documentId) => checkouts.DiscardAsync(documentId, CancellationToken.None);

    /// <summary>Offline lesen (251): markierte Einträge mit Datenblatt und Dokumenten, verschlüsselt auf diesem Rechner.</summary>
    public Core.Offline.OfflineStore OfflineStore { get; }

    public IReadOnlyList<OfflineInfo> OfflineEntries =>
        [.. OfflineStore.Entries.Select(e => new OfflineInfo(e.Id, e.Title, e.Item.TypeKey, e.Documents.Count, e.Documents.Sum(d => d.Size)))];

    public DateTimeOffset? OfflineSyncedAt => OfflineStore.LastSync;

    public string? OfflineError => OfflineStore.LastError;

    public bool IsAvailableOffline(Guid objectId) => OfflineStore.IsMarked(objectId);

    public async Task SetAvailableOfflineAsync(Guid objectId, bool available)
    {
        try
        {
            await OfflineStore.SetMarkedAsync(objectId, available, CancellationToken.None);
        }
        catch (Exception exception) when (exception is Core.Secrets.SecretStoreUnavailableException or IOException or UnauthorizedAccessException)
        {
            Notify?.Invoke(texts["OfflineTitle"], texts["OfflineStoreFailed"]);
        }
    }

    public Task<bool> SyncOfflineAsync() => OfflineStore.SyncAsync(CancellationToken.None);

    public event Action? OfflineChanged;

    /// <summary>Offline-Kopie entschlüsseln und schreibgeschützt mit der Standard-App öffnen; beim nächsten Start wieder weg.</summary>
    public async Task OpenOfflineAsync(Core.Offline.OfflineDocument document)
    {
        DesktopPaths.EnsurePrivateDirectory(paths.Open);
        var folder = Path.Combine(paths.Open, Guid.NewGuid().ToString("N"));
        DesktopPaths.EnsurePrivateDirectory(folder);
        var path = await OfflineStore.ExtractAsync(document, folder, CancellationToken.None);
        File.SetAttributes(path, FileAttributes.ReadOnly);
        SystemShell.Open(path);
    }

    /// <summary>
    /// Im Hintergrund: Eingangsordner alle 10 Sekunden durchsehen, Vorgemerktes alle 30 Sekunden nachladen, Sperren
    /// alle 10 Minuten verlängern, den Offline-Stand nach 30 Sekunden und dann stündlich abgleichen.
    /// </summary>
    public async Task RunBackgroundAsync(CancellationToken ct)
    {
        try
        {
            await OfflineStore.LoadAsync(ct);
        }
        catch (Core.Secrets.SecretStoreUnavailableException)
        {
            // Ohne Schlüsselspeicher kein Offline-Stand; alles andere läuft weiter.
        }

        await checkouts.ResumeAsync(ct);
        var rounds = 0;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));
        while (await timer.WaitForNextTickAsync(ct))
        {
            if (session.State != ConnectionState.Connected)
            {
                continue;
            }

            try
            {
                await inbox.ScanOnceAsync(InboxFolder, ct);
                rounds++;
                if (rounds % 3 == 0)
                {
                    await checkouts.SyncAllAsync(ct);
                }

                if (rounds % 60 == 0)
                {
                    await checkouts.RenewAllAsync(ct);
                }

                if (rounds % 360 == 3 && !Offline)
                {
                    await OfflineStore.SyncAsync(ct);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Core.Secrets.SecretStoreUnavailableException)
            {
                // Ordner nicht lesbar (etwa ausgehängtes Laufwerk): beim nächsten Mal.
            }
        }
    }
    public const string Scheme = "mydocs";

    /// <summary>
    /// Adresse, unter der die WebView Inhalte über <see cref="Resource"/> lädt. WebView2 (Windows) gibt nur http(s) an
    /// Photino weiter, ein eigenes Schema wie <c>mydocs:</c> erreicht den Handler dort nie; darum unter Windows ein
    /// eigener Host neben dem der Oberfläche (<c>http://localhost/</c>), sonst das Schema.
    /// </summary>
    public static readonly string Origin = OperatingSystem.IsWindows() ? "http://mydocs.localhost/" : $"{Scheme}://local/";

    /// <summary>Nur diese Pfade beantwortet das Schema; alles andere bleibt leer.</summary>
    [GeneratedRegex("^(api/documents/[0-9a-fA-F-]{36}/((content|preview|thumbnail)(\\?version=[0-9]{1,6})?|chapters/preview/[0-9a-fA-F-]{36})|api/account/picture\\?v=[0-9a-f]{16})$")]
    private static partial Regex AllowedResource();

    /// <summary>Server antwortet nicht: Seite „Offline“ statt der Oberfläche.</summary>
    public bool Offline { get; private set; }

    public event Action? Changed;

    public string ResourceUrl(string apiPath) => Origin + apiPath;

    public Task OpenAsync(Guid documentId, int? version, string fileName) =>
        OpenResourceAsync($"api/documents/{documentId}/content?download=true{(version is { } v ? $"&version={v}" : string.Empty)}", fileName);

    public async Task OpenResourceAsync(string apiPath, string fileName)
    {
        using var api = session.CreateApiClient();
        using var response = await api.GetAsync(new Uri(apiPath, UriKind.Relative));
        response.EnsureSuccessStatusCode();
        DesktopPaths.EnsurePrivateDirectory(paths.Open);
        var folder = Path.Combine(paths.Open, Guid.NewGuid().ToString("N"));
        DesktopPaths.EnsurePrivateDirectory(folder);
        var path = Path.Combine(folder, Path.GetFileName(ServerName(response) is { Length: > 0 } name ? name : fileName));
        await using (var file = File.Create(path))
        {
            await response.Content.CopyToAsync(file);
        }

        // Schreibgeschützt: Änderungen gehören in einen Check-out (17), nicht in eine Kopie.
        File.SetAttributes(path, FileAttributes.ReadOnly);
        SystemShell.Open(path);
    }

    public async Task<string> DownloadAsync(string apiPath)
    {
        using var api = session.CreateApiClient();
        using var response = await api.GetAsync(new Uri(apiPath, UriKind.Relative), HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        // Den Namen gibt der Server vor, wie im Browser.
        return await DownloadFolder.SaveAsync(DownloadFolder.Locate(), ServerName(response), stream => response.Content.CopyToAsync(stream));
    }

    private static string ServerName(HttpResponseMessage response)
    {
        var disposition = response.Content.Headers.ContentDisposition;
        return disposition?.FileNameStar ?? disposition?.FileName?.Trim('"') ?? string.Empty;
    }

    public void ShowInFolder(string path) => SystemShell.Reveal(path);

    /// <summary>Offline-Kopie entschlüsselt in den Downloads-Ordner legen.</summary>
    public async Task<string> DownloadOfflineAsync(Core.Offline.OfflineDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return await DownloadFolder.SaveAsync(DownloadFolder.Locate(), document.FileName, stream => OfflineStore.ExtractAsync(document, stream, CancellationToken.None));
    }

    public Task DisconnectAsync() => session.DisconnectAsync(CancellationToken.None);

    public void ShowConnect()
    {
        if (session.State == ConnectionState.Connected)
        {
            Offline = true;
        }

        Changed?.Invoke();
    }

    public void Retry()
    {
        Offline = false;
        Changed?.Invoke();
    }

    /// <summary>Antwort für <c>mydocs://local/api/…</c> bzw. <c>http://mydocs.localhost/api/…</c> (Vorschau, Vorschaubild); läuft aus einem Rückruf der WebView, darum synchron.</summary>
    public Stream Resource(string url, out string contentType)
    {
        contentType = "text/plain";
        var path = url.StartsWith(Origin, StringComparison.OrdinalIgnoreCase) ? url[Origin.Length..] : string.Empty;
        if (!AllowedResource().IsMatch(path) || session.State != ConnectionState.Connected)
        {
            return new MemoryStream();
        }

        // Eigener Thread ohne den Synchronisationskontext der Oberfläche, sonst blockiert sich der Aufruf selbst.
        var (type, bytes) = Task.Run(async () =>
        {
            using var api = session.CreateApiClient();
            using var response = await api.GetAsync(new Uri(path, UriKind.Relative));
            return response.IsSuccessStatusCode
                ? (response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream", await response.Content.ReadAsByteArrayAsync())
                : ("text/plain", Array.Empty<byte>());
        }).GetAwaiter().GetResult();
        contentType = type;
        return new MemoryStream(bytes);
    }

    /// <summary>Beim Start: Kopien schreibgeschützt geöffneter Dateien entfernen.</summary>
    public void CleanOpenFolder()
    {
        if (!Directory.Exists(paths.Open))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(paths.Open, "*", SearchOption.AllDirectories))
        {
            try
            {
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
            catch (IOException)
            {
                // Noch geöffnet; beim nächsten Start.
            }
        }
    }
}
