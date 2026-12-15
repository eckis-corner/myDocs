using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.JSInterop;

namespace MyDocs.UI.Help;

/// <summary>Die beiden Reiter des Hilfefensters.</summary>
public enum HelpTab
{
    /// <summary>Die Hilfe zur angezeigten Seite; sie folgt Seite, Reiter und Dialog.</summary>
    Help,

    /// <summary>Die Ersten Schritte zum Abhaken.</summary>
    FirstSteps,
}

public enum HelpContextKind
{
    Page,
    Dialog,

    /// <summary>Ein Reiter der Seite: Sein Thema steht oben und ist aufgeklappt.</summary>
    Tab,
}

/// <summary>Was eine Seite, ein Reiter oder ein Dialog an Hilfe anbietet: Name und Themen der Anleitung, das wichtigste zuerst.</summary>
public sealed record HelpContext(string? Title, IReadOnlyList<string> Topics, HelpContextKind Kind);

/// <summary>
/// Zustand des Hilfefensters rechts: ob es offen ist, welcher Reiter gilt, welche Seite gerade Hilfe anbietet und welche
/// Ersten Schritte abgehakt sind. Vorbild ist cleverProducts.
/// <para>
/// Offen, Reiter und Fortschritt liegen wie die Sprache im Browser, je Konto getrennt, nicht auf dem Server. Ohne
/// Anmeldung wird nichts gespeichert.
/// </para>
/// </summary>
public sealed partial class HelpState(IJSRuntime js)
{
    private readonly List<HelpContext> _contexts = [];
    private Dictionary<string, SortedSet<int>> _done = new(StringComparer.Ordinal);
    private string? _userId;

    /// <summary>Schon vor dem Laden bewusst geöffnet, etwa über <c>/tutorial</c>: Das Gespeicherte überschreibt die Ansicht dann nicht.</summary>
    private bool _chosen;

    public bool IsOpen { get; private set; }

    public HelpTab Tab { get; private set; } = HelpTab.Help;

    /// <summary>Das laufende Modul der Ersten Schritte; null zeigt die Auswahl.</summary>
    public string? ChapterId { get; private set; }

    public bool ShowsHelp => IsOpen && Tab == HelpTab.Help;

    public event Action? Changed;

    /// <summary>Wessen Hilfe gilt: der zuletzt geöffnete Dialog, sonst die Seite.</summary>
    public HelpContext? Current =>
        _contexts.LastOrDefault(c => c.Kind == HelpContextKind.Dialog) ?? _contexts.LastOrDefault(c => c.Kind == HelpContextKind.Page);

    /// <summary>Die Themen dazu; liegt kein Dialog darüber, steht das Thema des offenen Reiters zuerst.</summary>
    public IReadOnlyList<string> Topics
    {
        get
        {
            var topics = Current?.Topics ?? [];
            return Current is not { Kind: HelpContextKind.Dialog } && _contexts.LastOrDefault(c => c.Kind == HelpContextKind.Tab) is { } tab
                ? [.. tab.Topics, .. topics.Except(tab.Topics)]
                : topics;
        }
    }

    /// <summary>Meldet eine Seite, einen Reiter oder einen Dialog an; <paramref name="previous"/> wird an derselben Stelle ersetzt.</summary>
    public void Register(HelpContext context, HelpContext? previous = null)
    {
        var index = previous is null ? -1 : IndexOf(previous);
        if (index >= 0)
        {
            _contexts[index] = context;
        }
        else
        {
            _contexts.Add(context);
        }

        Changed?.Invoke();
    }

    public void Unregister(HelpContext context)
    {
        if (IndexOf(context) is >= 0 and var index)
        {
            _contexts.RemoveAt(index);
            Changed?.Invoke();
        }
    }

    /// <summary>Das Fragezeichen in der Kopfzeile und in den Dialogen: öffnet den Reiter „Hilfe“ oder schließt das Fenster.</summary>
    public Task ToggleHelpAsync() => ShowsHelp ? CloseAsync() : ShowAsync(HelpTab.Help);

    public Task CloseAsync()
    {
        IsOpen = false;
        Changed?.Invoke();
        return SaveAsync();
    }

    public async Task ShowAsync(HelpTab tab)
    {
        IsOpen = true;
        Tab = tab;
        _chosen = true;
        if (tab == HelpTab.Help)
        {
            Complete(step => step.Check == StepCheck.HelpOpened);
        }

        Changed?.Invoke();
        await SaveAsync();
    }

    /// <summary>Öffnet die Ersten Schritte mit einem Modul oder, ohne bekannten Kurznamen, mit der Auswahl.</summary>
    public Task ShowFirstStepsAsync(string? chapterId = null)
    {
        ChapterId = HelpContent.Current.Tutorial.Any(c => c.Id == chapterId) ? chapterId : null;
        return ShowAsync(HelpTab.FirstSteps);
    }

    public bool IsDone(string chapterId, int step) => _done.TryGetValue(chapterId, out var steps) && steps.Contains(step);

    public int DoneCount(TutorialChapter chapter) => Enumerable.Range(0, chapter.Steps.Length).Count(i => IsDone(chapter.Id, i));

    public Task SetDoneAsync(string chapterId, int step, bool done)
    {
        if (!_done.TryGetValue(chapterId, out var steps))
        {
            _done[chapterId] = steps = [];
        }

        if (!(done ? steps.Add(step) : steps.Remove(step)))
        {
            return Task.CompletedTask;
        }

        Changed?.Invoke();
        return SaveAsync();
    }

    public Task RestartAsync(string chapterId)
    {
        _done.Remove(chapterId);
        Changed?.Invoke();
        return SaveAsync();
    }

    /// <summary>Hakt im laufenden Modul ab, was mit dem Öffnen dieser Seite erledigt ist.</summary>
    public async Task PageOpenedAsync(string relativeAddress)
    {
        if (IsOpen && Complete(step => step.Check == StepCheck.PageOpened && PageMatches(step.Page, relativeAddress)))
        {
            Changed?.Invoke();
            await SaveAsync();
        }
    }

    /// <summary>Ob die Adresse (relativ zur Basis, mit oder ohne Abfrage) zu einem der Muster passt, siehe <see cref="TutorialStep.Page"/>.</summary>
    public static bool PageMatches(string? patterns, string relativeAddress)
    {
        var actual = relativeAddress.Split('?', '#')[0].Trim('/').Split('/');
        return patterns is not null && patterns.Split('|').Any(pattern =>
        {
            var expected = pattern.Split('/');
            return expected.Length == actual.Length
                && expected.Zip(actual).All(pair => pair.First == "*" || string.Equals(pair.First, pair.Second, StringComparison.OrdinalIgnoreCase));
        });
    }

    /// <summary>
    /// Nach der Anmeldung: lädt Ansicht und Fortschritt dieses Kontos. Beim allerersten Mal gehen die Ersten Schritte von
    /// selbst auf. Auf schmalen Bildschirmen, wo das Fenster alles verdecken würde, bleibt es zu. Nach der Abmeldung
    /// (<paramref name="userId"/> leer) ist alles zurückgesetzt.
    /// </summary>
    public async Task LoadAsync(string? userId)
    {
        if (userId == _userId)
        {
            return;
        }

        _userId = userId;
        _done = new(StringComparer.Ordinal);
        if (userId is null)
        {
            (IsOpen, Tab, ChapterId, _chosen) = (false, HelpTab.Help, null, false);
            Changed?.Invoke();
            return;
        }

        var stored = Parse(await js.InvokeAsync<string?>("myDocs.getHelpState", userId));
        var wide = await js.InvokeAsync<bool>("myDocs.hasRoomForHelp");
        if (_userId != userId)
        {
            return;
        }

        _done = new((stored?.Done ?? []).Select(d => KeyValuePair.Create(d.Key, new SortedSet<int>(d.Value))), StringComparer.Ordinal);
        if (!_chosen && stored is not null)
        {
            (IsOpen, Tab, ChapterId) = (stored.Open && wide, stored.FirstSteps ? HelpTab.FirstSteps : HelpTab.Help, stored.Chapter);
        }
        else if (!_chosen && wide)
        {
            (IsOpen, Tab, ChapterId) = (true, HelpTab.FirstSteps, HelpContent.WelcomeChapter);
            await SaveAsync();
        }

        Changed?.Invoke();
    }

    /// <summary>Nach Referenz, nicht nach Wert: Alte und neue Seite können beim Wechsel kurz dasselbe anbieten.</summary>
    private int IndexOf(HelpContext context) => _contexts.FindIndex(c => ReferenceEquals(c, context));

    private bool Complete(Func<TutorialStep, bool> matches)
    {
        if (HelpContent.Current.Tutorial.FirstOrDefault(c => c.Id == ChapterId) is not { } chapter)
        {
            return false;
        }

        var found = Enumerable.Range(0, chapter.Steps.Length).Where(i => matches(chapter.Steps[i]) && !IsDone(chapter.Id, i)).ToList();
        if (found.Count == 0)
        {
            return false;
        }

        _done[chapter.Id] = [.. _done.GetValueOrDefault(chapter.Id) ?? [], .. found];
        return true;
    }

    private async Task SaveAsync()
    {
        if (_userId is not null)
        {
            var stored = new Stored(IsOpen, Tab == HelpTab.FirstSteps, ChapterId, _done.ToDictionary(d => d.Key, d => d.Value.ToArray()));
            await js.InvokeVoidAsync("myDocs.setHelpState", _userId, JsonSerializer.Serialize(stored, StoredJson.Default.Stored));
        }
    }

    private static Stored? Parse(string? json)
    {
        try
        {
            return string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize(json, StoredJson.Default.Stored);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal sealed record Stored(bool Open, bool FirstSteps, string? Chapter, Dictionary<string, int[]>? Done);

    [JsonSerializable(typeof(Stored))]
    internal sealed partial class StoredJson : JsonSerializerContext;
}
