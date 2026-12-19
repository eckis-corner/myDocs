using MyDocs.ApiClient;
using MyDocs.Shared.Tutorial;

namespace MyDocs.UI.Help;

/// <summary>Wie weit ein Punkt der Ersten Schritte ist.</summary>
public enum FirstStepState
{
    Open,

    /// <summary>Von Hand abgehakt.</summary>
    Done,

    /// <summary>Von selbst abgehakt: Das Protokoll zeigt die Handlung (276).</summary>
    Recognised,
}

/// <summary>
/// Fortschritt in den Ersten Schritten (276, 293). Die Haken liegen am Konto auf dem Server (<c>/api/account/tutorial</c>, so
/// benannt, als es noch Tutorial hieß). Ein herausgenommener Haken bleibt weg, bis die Handlung danach noch einmal
/// geschieht; „Von vorn beginnen“ wirkt so für alle Punkte.
/// </summary>
public sealed class FirstStepsProgress(IServiceProvider services)
{
    private readonly TimeProvider _time = services.GetService(typeof(TimeProvider)) as TimeProvider ?? TimeProvider.System;

    /// <summary>Höchstens so oft wird beim Seitenwechsel neu geladen.</summary>
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(15);

    private Func<string, bool> _hasRole = _ => true;
    private string? _userId;
    private DateTimeOffset _loadedAt;
    private Dictionary<string, TutorialMarkDto> _marks = [];
    private Dictionary<string, DateTimeOffset> _facts = [];

    /// <summary>Der Glückwunsch kommt nur, wenn der letzte Punkt in dieser Sitzung erledigt wurde, nicht schon beim Laden.</summary>
    private bool _loadedBefore;

    /// <summary>Geladen; vorher zeigt die Oberfläche keine Haken und keine Zahl am Fragezeichen.</summary>
    public bool IsLoaded { get; private set; }

    public bool LoadFailed { get; private set; }

    public event Action? Changed;

    /// <summary>Der letzte offene Punkt wurde gerade erledigt.</summary>
    public event Action? Completed;

    /// <summary>Die Punkte für die angemeldete Person, ohne die fremder Rollen. Ohne Anmeldung alle.</summary>
    public IReadOnlyList<FirstStep> Steps => [.. HelpContent.Current.FirstSteps.Where(s => s.Role is null || _hasRole(s.Role))];

    public FirstStepState StateOf(FirstStep step)
    {
        var mark = Mark(step.Id);

        // „Übersprungen“ gab es bis 1.8, für Punkte und ganze Kapitel; es zählt weiter als erledigt.
        if (mark?.State is TutorialMarks.Done or TutorialMarks.Skipped
            || (mark is null && Mark(step.Id.Split(':')[0])?.State == TutorialMarks.Skipped))
        {
            return FirstStepState.Done;
        }

        var since = Mark(TutorialMarks.ResetKey)?.At ?? DateTimeOffset.MinValue;
        if (mark?.State == TutorialMarks.Open && mark.At > since)
        {
            since = mark.At;
        }

        return step.Check?.Split('|').Any(check => _facts.TryGetValue(check, out var at) && at > since) == true
            ? FirstStepState.Recognised
            : FirstStepState.Open;
    }

    public int Finished => Steps.Count(s => StateOf(s) != FirstStepState.Open);

    /// <summary>Für die Zahl am Fragezeichen.</summary>
    public int Open => IsLoaded ? Steps.Count - Finished : 0;

    public bool IsComplete => IsLoaded && Open == 0;

    /// <summary>Nach der Anmeldung: Rollen und Fortschritt dieser Person; ohne Anmeldung vergessen.</summary>
    public async Task SetUserAsync(string? userId, Func<string, bool> hasRole)
    {
        _hasRole = hasRole;
        if (userId == _userId)
        {
            return;
        }

        (_userId, IsLoaded, LoadFailed, _loadedBefore, _marks, _facts) = (userId, false, false, false, [], []);
        Changed?.Invoke();
        if (userId is not null)
        {
            await RefreshAsync(force: true);
        }
    }

    /// <summary>Lädt neu, etwa nach einem Seitenwechsel; ohne <paramref name="force"/> höchstens alle <see cref="RefreshInterval"/>.</summary>
    public Task RefreshAsync(bool force = false) =>
        _userId is null || (!force && _time.GetUtcNow() - _loadedAt < RefreshInterval) ? Task.CompletedTask : CallAsync(client => client.GetAsync());

    public Task SetAsync(FirstStep step, bool done) =>
        CallAsync(client => client.MarkAsync(step.Id, done ? TutorialMarks.Done : TutorialMarks.Open));

    public Task RestartAsync() => CallAsync(client => client.ResetAsync());

    private TutorialMarkDto? Mark(string key) => _marks.GetValueOrDefault(key);

    private async Task CallAsync(Func<TutorialClient, Task<TutorialProgressDto>> call)
    {
        if (_userId is not { } userId || services.GetService(typeof(TutorialClient)) is not TutorialClient client)
        {
            return;
        }

        var wasComplete = IsComplete;
        try
        {
            var progress = await call(client);
            if (userId != _userId)
            {
                return;
            }

            (_marks, _facts, _loadedAt, IsLoaded, LoadFailed) =
                (progress.Marks.ToDictionary(m => m.Key, StringComparer.Ordinal), new Dictionary<string, DateTimeOffset>(progress.Facts, StringComparer.Ordinal), _time.GetUtcNow(), true, false);
        }
        catch (Exception exception) when (exception is ApiException or HttpRequestException or TaskCanceledException)
        {
            // Ohne Server (Desktop-Client offline) bleibt der letzte Stand; die Hilfe funktioniert trotzdem.
            LoadFailed = !IsLoaded;
        }

        Changed?.Invoke();
        if (!wasComplete && IsComplete && Steps.Count > 0 && _loadedBefore)
        {
            Completed?.Invoke();
        }

        _loadedBefore = IsLoaded;
    }
}
