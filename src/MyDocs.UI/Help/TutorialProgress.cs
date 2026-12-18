using MyDocs.ApiClient;
using MyDocs.Shared.Tutorial;

namespace MyDocs.UI.Help;

/// <summary>Wie weit eine Aufgabe im Tutorial ist.</summary>
public enum TutorialStepState
{
    Open,

    /// <summary>Von Hand abgehakt.</summary>
    Done,

    /// <summary>Von selbst abgehakt: Das Protokoll zeigt die Handlung (276).</summary>
    Recognised,

    /// <summary>„Brauche ich nicht“, für die Aufgabe oder ihr ganzes Kapitel.</summary>
    Skipped,
}

/// <summary>
/// Fortschritt im Tutorial (275–277). Marken liegen am Konto auf dem Server; abgehakt ist eine Aufgabe, wenn sie von Hand
/// abgehakt oder übersprungen ist oder das Protokoll ihre Handlung zeigt. Ein herausgenommener Haken bleibt weg, bis die
/// Handlung danach noch einmal geschieht; „Von vorn beginnen“ wirkt so für alle Aufgaben.
/// </summary>
public sealed class TutorialProgress(IServiceProvider services)
{
    private readonly TimeProvider _time = services.GetService(typeof(TimeProvider)) as TimeProvider ?? TimeProvider.System;

    /// <summary>Höchstens so oft wird beim Seitenwechsel neu geladen.</summary>
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(15);

    private Func<string, bool> _hasRole = _ => true;
    private string? _userId;
    private DateTimeOffset _loadedAt;
    private Dictionary<string, TutorialMarkDto> _marks = [];
    private Dictionary<string, DateTimeOffset> _facts = [];

    /// <summary>Geladen; vorher zeigt die Oberfläche keine Haken und keine Zahl am Doktorhut.</summary>
    public bool IsLoaded { get; private set; }

    public bool LoadFailed { get; private set; }

    public event Action? Changed;

    /// <summary>Die letzte offene Aufgabe wurde gerade erledigt.</summary>
    public event Action? Completed;

    /// <summary>Kapitel für die angemeldete Person, ohne die Aufgaben fremder Rollen. Ohne Anmeldung alle.</summary>
    public IReadOnlyList<TutorialChapter> Chapters =>
        [.. HelpContent.Current.Tutorial.Where(c => c.Role is null || _hasRole(c.Role))
            .Select(c => c with { Steps = [.. c.Steps.Where(s => s.Role is null || _hasRole(s.Role))] })
            .Where(c => c.Steps.Length > 0)];

    public static string KeyOf(TutorialChapter chapter, TutorialStep step) => $"{chapter.Id}:{step.Id}";

    public bool IsSkipped(TutorialChapter chapter) => Mark(chapter.Id)?.State == TutorialMarks.Skipped;

    public TutorialStepState StateOf(TutorialChapter chapter, TutorialStep step)
    {
        var mark = Mark(KeyOf(chapter, step));
        if (IsSkipped(chapter) || mark?.State == TutorialMarks.Skipped)
        {
            return TutorialStepState.Skipped;
        }

        if (mark?.State == TutorialMarks.Done)
        {
            return TutorialStepState.Done;
        }

        var since = Mark(TutorialMarks.ResetKey)?.At ?? DateTimeOffset.MinValue;
        if (mark?.State == TutorialMarks.Open && mark.At > since)
        {
            since = mark.At;
        }

        return step.Check?.Split('|').Any(check => _facts.TryGetValue(check, out var at) && at > since) == true
            ? TutorialStepState.Recognised
            : TutorialStepState.Open;
    }

    public static bool IsFinished(TutorialStepState state) => state != TutorialStepState.Open;

    public (int Finished, int Total) CountOf(TutorialChapter chapter) =>
        (chapter.Steps.Count(s => IsFinished(StateOf(chapter, s))), chapter.Steps.Length);

    public bool IsFinished(TutorialChapter chapter) => CountOf(chapter) is var (finished, total) && finished == total;

    public (int Finished, int Total) Total =>
        Chapters.Select(CountOf).Aggregate((0, 0), (sum, c) => (sum.Item1 + c.Finished, sum.Item2 + c.Total));

    /// <summary>Für die Zahl am Doktorhut.</summary>
    public int OpenChapters => IsLoaded ? Chapters.Count(c => !IsFinished(c)) : 0;

    public bool IsComplete => IsLoaded && OpenChapters == 0;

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

    public Task SetAsync(TutorialChapter chapter, TutorialStep step, bool done) =>
        CallAsync(client => client.MarkAsync(KeyOf(chapter, step), done ? TutorialMarks.Done : TutorialMarks.Open));

    public Task SkipAsync(TutorialChapter chapter, TutorialStep step, bool skip) =>
        CallAsync(client => client.MarkAsync(KeyOf(chapter, step), skip ? TutorialMarks.Skipped : TutorialMarks.Open));

    public Task SkipAsync(TutorialChapter chapter, bool skip) =>
        CallAsync(client => client.MarkAsync(chapter.Id, skip ? TutorialMarks.Skipped : TutorialMarks.Open));

    public Task RestartAsync() => CallAsync(client => client.ResetAsync());

    /// <summary>Die Anleitung wurde geöffnet: hakt die Aufgaben ab, die genau darauf warten.</summary>
    public async Task HelpOpenedAsync()
    {
        foreach (var chapter in IsLoaded ? Chapters : [])
        {
            foreach (var step in chapter.Steps.Where(s => s.Check == TutorialStep.HelpOpened && StateOf(chapter, s) == TutorialStepState.Open))
            {
                await SetAsync(chapter, step, true);
            }
        }
    }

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
        if (!wasComplete && IsComplete && Total.Total > 0 && _loadedBefore)
        {
            Completed?.Invoke();
        }

        _loadedBefore = IsLoaded;
    }

    /// <summary>Der Glückwunsch kommt nur, wenn die letzte Aufgabe in dieser Sitzung erledigt wurde, nicht schon beim Laden.</summary>
    private bool _loadedBefore;
}
