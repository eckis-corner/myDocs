using Microsoft.Extensions.Logging;
using Velopack;
using Velopack.Logging;
using Velopack.Sources;

namespace MyDocs.Desktop.Core.Updates;

/// <summary>Was der Updater von Velopack braucht; in Tests ersetzt.</summary>
public interface IUpdateEngine
{
    /// <summary>Nur ein installierter Client (Setup, .pkg, AppImage) aktualisiert sich, nicht der aus der Entwicklung.</summary>
    bool IsInstalled { get; }

    string? CurrentVersion { get; }

    /// <summary>Schon geladenes Update, das beim nächsten Start eingespielt wird.</summary>
    string? PendingVersion { get; }

    /// <summary>Sucht ein Update bis höchstens <paramref name="maximum"/> und lädt es; liefert dessen Version oder null.</summary>
    Task<string?> DownloadAsync(SemanticVersion maximum, CancellationToken ct);

    /// <summary>Beendet den Client, spielt das geladene Update ein und startet neu.</summary>
    void ApplyAndRestart();
}

/// <summary>
/// Automatische Aktualisierung (241, 242): beim Start und alle 6 Stunden nach einem neueren Release suchen, aber nur
/// bis zur Version des Servers, im Hintergrund laden und dann „Jetzt neu starten“ anbieten. Wer nicht neu startet,
/// bekommt das Update beim nächsten Start (Velopack spielt geladene Updates beim Start ein).
/// </summary>
public sealed partial class DesktopUpdater(IUpdateEngine engine, Func<CancellationToken, Task<string?>> serverVersion, TimeProvider time, ILogger<DesktopUpdater> logger)
{
    public static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    /// <summary>Erst kurz nach dem Start suchen, damit Anmeldung und Oberfläche Vorrang haben.</summary>
    public static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(30);

    /// <summary>Geladenes Update, das auf den Neustart wartet; null, solange keins da ist.</summary>
    public string? ReadyVersion { get; private set; }

    public string? CurrentVersion => engine.CurrentVersion;

    public event Action? Changed;

    public async Task RunAsync(CancellationToken ct)
    {
        if (!engine.IsInstalled)
        {
            return;
        }

        var delay = FirstDelay;
        while (await WaitAsync(delay, ct))
        {
            await CheckOnceAsync(ct);
            delay = Interval;
        }
    }

    /// <summary>Ein Durchlauf; liefert die Version, die zum Neustart bereitliegt, oder null.</summary>
    public async Task<string?> CheckOnceAsync(CancellationToken ct)
    {
        if (!engine.IsInstalled)
        {
            return null;
        }

        try
        {
            var ready = engine.PendingVersion;
            if (ready is null)
            {
                // Ohne Server keine Zielversion: Client und Server sollen zusammenpassen (242).
                if (await serverVersion(ct) is not { } text || !SemanticVersion.TryParse(text, out var maximum))
                {
                    return ReadyVersion;
                }

                ready = await engine.DownloadAsync(maximum, ct);
            }

            if (ready is not null && ready != ReadyVersion)
            {
                ReadyVersion = ready;
                LogReady(logger, ready);
                Changed?.Invoke();
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Kein Netz, GitHub nicht erreichbar, Paket beschädigt: beim nächsten Mal wieder.
            LogFailed(logger, exception.GetType().Name, exception.Message);
        }

        return ReadyVersion;
    }

    /// <summary>Version des verbundenen Servers aus <c>/api/info</c>; null ohne Verbindung.</summary>
    public static Func<CancellationToken, Task<string?>> ServerVersion(Auth.DeviceSession session) => async ct =>
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Server is null)
        {
            return null;
        }

        using var http = session.CreateApiClient();
        return (await new MyDocs.ApiClient.AppInfoClient(http).GetAsync(ct).ConfigureAwait(false))?.Version;
    };

    public void RestartNow()
    {
        if (ReadyVersion is not null)
        {
            engine.ApplyAndRestart();
        }
    }

    private async Task<bool> WaitAsync(TimeSpan delay, CancellationToken ct)
    {
        try
        {
            await Task.Delay(delay, time, ct);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Update {Version} geladen, wartet auf den Neustart.")]
    private static partial void LogReady(ILogger logger, string version);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Suche nach Updates fehlgeschlagen: {Type}: {Message}")]
    private static partial void LogFailed(ILogger logger, string type, string message);
}

/// <summary>
/// Releases nur bis zur Version des Servers (242): Kommt ein neues Release, bevor die Synology aktualisiert ist, bleibt
/// der Client auf dem Stand des Servers. Ältere Releases als der Client werden ohnehin nicht genommen (kein Downgrade).
/// </summary>
public sealed class ServerPinnedSource(IUpdateSource inner) : IUpdateSource
{
    public SemanticVersion? Maximum { get; set; }

    public async Task<VelopackAssetFeed> GetReleaseFeed(IVelopackLogger logger, string? appId, string channel, Guid? stagingId = null, VelopackAsset? latestLocalRelease = null)
    {
        var feed = await inner.GetReleaseFeed(logger, appId, channel, stagingId, latestLocalRelease).ConfigureAwait(false);
        return new VelopackAssetFeed { Assets = Filter(feed.Assets, Maximum) };
    }

    public Task DownloadReleaseEntry(IVelopackLogger logger, VelopackAsset releaseEntry, string localFile, Action<int> progress, CancellationToken cancelToken = default) =>
        inner.DownloadReleaseEntry(logger, releaseEntry, localFile, progress, cancelToken);

    public static VelopackAsset[] Filter(IEnumerable<VelopackAsset> assets, SemanticVersion? maximum) =>
        maximum is null ? [] : [.. assets.Where(a => a.Version is not null && a.Version <= maximum)];
}

/// <summary>Velopack mit den Releases des öffentlichen GitHub-Repositorys, je Plattform ein Kanal (win-x64, osx-arm64, …).</summary>
public sealed class VelopackEngine : IUpdateEngine
{
    public const string RepositoryUrl = "https://github.com/eckis-corner/myDocs";
    private readonly ServerPinnedSource _source;
    private readonly UpdateManager _manager;

    public VelopackEngine()
    {
        _source = new ServerPinnedSource(new GithubSource(RepositoryUrl, null, prerelease: false));
        _manager = new UpdateManager(_source);
    }

    public bool IsInstalled => _manager.IsInstalled;

    public string? CurrentVersion => _manager.CurrentVersion?.ToNormalizedString();

    public string? PendingVersion => _manager.UpdatePendingRestart?.Version?.ToNormalizedString();

    public async Task<string?> DownloadAsync(SemanticVersion maximum, CancellationToken ct)
    {
        _source.Maximum = maximum;
        if (await _manager.CheckForUpdatesAsync().ConfigureAwait(false) is not { } update)
        {
            return null;
        }

        await _manager.DownloadUpdatesAsync(update, null, ct).ConfigureAwait(false);
        return update.TargetFullRelease.Version.ToNormalizedString();
    }

    public void ApplyAndRestart()
    {
        if (_manager.UpdatePendingRestart is { } pending)
        {
            _manager.ApplyUpdatesAndRestart(pending);
        }
    }
}
