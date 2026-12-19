using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.JSInterop;

namespace MyDocs.UI.Help;

/// <summary>Die Bereiche des Hilfefensters (293); umgeschaltet wird oben im Fenster.</summary>
public enum HelpView
{
    /// <summary>Erste Schritte: zehn Punkte zum Abhaken.</summary>
    FirstSteps,

    /// <summary>Anleitungen: Abläufe Schritt für Schritt, mit Suche.</summary>
    Guides,

    /// <summary>Hilfe: die Funktionen des angezeigten Fensters; wechselt mit ihm.</summary>
    Window,
}

public enum HelpContextKind
{
    Page,
    Dialog,

    /// <summary>Ein Reiter der Seite: Sein Thema steht oben und ist aufgeklappt.</summary>
    Tab,
}

/// <summary>Was eine Seite, ein Reiter oder ein Dialog an Hilfe anbietet.</summary>
/// <param name="Title">Name, unter dem die Hilfe steht; null: der des Fensters aus <see cref="HelpWindow.Title"/>.</param>
/// <param name="Window">Kurzname der Hilfe (<see cref="HelpWindow.Id"/>).</param>
/// <param name="Topics">Passende Anleitungen, die wichtigste zuerst.</param>
public sealed record HelpContext(string? Title, string? Window, IReadOnlyList<string> Topics, HelpContextKind Kind);

/// <summary>
/// Zustand des Hilfefensters rechts (270, 293): ob es offen ist, welcher Bereich gewählt ist und welche Anleitung. Die
/// „Hilfe“ folgt immer dem angezeigten Fenster; eine geöffnete Anleitung bleibt stehen, auch wenn man die Seite wechselt
/// oder das Hilfefenster schließt.
/// <para>
/// Bereich und Anleitung liegen wie die Sprache im Browser, je Konto getrennt, nicht auf dem Server. Ohne Anmeldung wird
/// nichts gespeichert.
/// </para>
/// </summary>
public sealed partial class HelpState(IJSRuntime js)
{
    private readonly List<HelpContext> _contexts = [];
    private string? _userId;

    /// <summary>Schon vor dem Laden bewusst geöffnet, etwa über <c>/tutorial</c>: Das Gespeicherte überschreibt die Ansicht dann nicht.</summary>
    private bool _chosen;

    /// <summary>Aus welchem Bereich die Anleitung geöffnet wurde: „Zurück“ führt dorthin.</summary>
    private HelpView _cameFrom = HelpView.Guides;

    public bool IsOpen { get; private set; }

    public HelpView View { get; private set; } = HelpView.Window;

    /// <summary>Die geöffnete Anleitung; null zeigt die Liste.</summary>
    public string? TopicId { get; private set; }

    /// <summary>Eine Anleitung wurde gerade neu gewählt und beginnt oben; sonst gilt die gemerkte Leseposition.</summary>
    public bool StartsAtTop { get; private set; }

    public bool Shows(HelpView view) => IsOpen && View == view;

    public event Action? Changed;

    /// <summary>Wessen Hilfe gilt: der zuletzt geöffnete Dialog, sonst die Seite.</summary>
    public HelpContext? Current =>
        _contexts.LastOrDefault(c => c.Kind == HelpContextKind.Dialog) ?? _contexts.LastOrDefault(c => c.Kind == HelpContextKind.Page);

    /// <summary>Der offene Reiter der Seite, solange kein Dialog darüber liegt.</summary>
    private HelpContext? Tab =>
        Current is { Kind: HelpContextKind.Dialog } ? null : _contexts.LastOrDefault(c => c.Kind == HelpContextKind.Tab);

    /// <summary>Die Hilfe zum angezeigten Fenster: der Dialog, sonst der offene Reiter, sonst die Seite.</summary>
    public HelpWindow? Window => HelpContent.Window(Tab?.Window) ?? HelpContent.Window(Current?.Window);

    /// <summary>Wie das angezeigte Fenster heißt.</summary>
    public string? WindowTitle => HelpContent.Window(Tab?.Window)?.Title ?? Current?.Title ?? Window?.Title;

    /// <summary>Passende Anleitungen; das Thema des offenen Reiters steht zuerst.</summary>
    public IReadOnlyList<string> Topics => Tab is { } tab ? [.. tab.Topics, .. (Current?.Topics ?? []).Except(tab.Topics)] : Current?.Topics ?? [];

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

    /// <summary>Das Fragezeichen in der Kopfzeile: öffnet das Fenster dort, wo man zuletzt war, oder schließt es.</summary>
    public Task ToggleAsync() => IsOpen ? CloseAsync() : ShowAsync(View);

    /// <summary>Wechselt den Bereich und öffnet dafür das Fenster. Das Fragezeichen eines Dialogs ruft so die Hilfe auf.</summary>
    public Task ShowAsync(HelpView view)
    {
        _cameFrom = HelpView.Guides;
        return OpenAsync(view);
    }

    /// <summary>Öffnet eine Anleitung; einen unbekannten Kurznamen beantwortet die Liste.</summary>
    public Task ShowTopicAsync(string topicId)
    {
        _cameFrom = IsOpen ? View : HelpView.Guides;
        TopicId = HelpContent.Topic(topicId)?.Id;
        return OpenAsync(HelpView.Guides, startsAtTop: true);
    }

    /// <summary>„Zurück“ aus einer Anleitung: zur Liste oder in den Bereich, aus dem sie geöffnet wurde.</summary>
    public Task LeaveTopicAsync()
    {
        TopicId = null;
        return ShowAsync(_cameFrom);
    }

    public Task CloseAsync()
    {
        IsOpen = false;
        Changed?.Invoke();
        return SaveAsync();
    }

    /// <summary>Ein Verweis im Fenster hat die Seite gewechselt: Auf schmalen Bildschirmen, wo es sie verdeckt, geht es zu.</summary>
    public async Task PageLinkFollowedAsync()
    {
        if (IsOpen && !await js.InvokeAsync<bool>("myDocs.hasRoomForHelp"))
        {
            await CloseAsync();
        }
    }

    private Task OpenAsync(HelpView view, bool startsAtTop = false)
    {
        (IsOpen, View, StartsAtTop, _chosen) = (true, view, startsAtTop, true);
        Changed?.Invoke();
        return SaveAsync();
    }

    /// <summary>
    /// Nach der Anmeldung: lädt die Ansicht dieses Kontos. Beim allerersten Mal gehen die Ersten Schritte von selbst auf. Auf
    /// schmalen Bildschirmen, wo das Fenster alles verdecken würde, bleibt es zu. Nach der Abmeldung
    /// (<paramref name="userId"/> leer) ist alles zurückgesetzt.
    /// </summary>
    public async Task LoadAsync(string? userId)
    {
        if (userId == _userId)
        {
            return;
        }

        _userId = userId;
        if (userId is null)
        {
            (IsOpen, View, TopicId, _chosen, _cameFrom) = (false, HelpView.Window, null, false, HelpView.Guides);
            Changed?.Invoke();
            return;
        }

        var stored = Parse(await js.InvokeAsync<string?>("myDocs.getHelpState", userId));
        var wide = await js.InvokeAsync<bool>("myDocs.hasRoomForHelp");
        if (_userId != userId)
        {
            return;
        }

        if (!_chosen && stored is not null)
        {
            TopicId = stored.Topic is { } topic ? HelpContent.Topic(topic)?.Id : null;
            (IsOpen, View, StartsAtTop) = (stored.Open && wide, stored.ViewOf(), false);
        }
        else if (!_chosen && wide)
        {
            (IsOpen, View) = (true, HelpView.FirstSteps);
            await SaveAsync();
        }

        Changed?.Invoke();
    }

    /// <summary>Nach Referenz, nicht nach Wert: Alte und neue Seite können beim Wechsel kurz dasselbe anbieten.</summary>
    private int IndexOf(HelpContext context) => _contexts.FindIndex(c => ReferenceEquals(c, context));

    private async Task SaveAsync()
    {
        if (_userId is not null)
        {
            var stored = new Stored(IsOpen, View.ToString(), TopicId);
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

    /// <param name="FirstSteps">Nur in Ständen bis 1.8, als es noch zwei Ansichten gab.</param>
    internal sealed record Stored(bool Open, string? View, string? Topic = null, bool FirstSteps = false)
    {
        public HelpView ViewOf() =>
            Enum.TryParse<HelpView>(View, out var view) && Enum.IsDefined(view) ? view
            : FirstSteps ? HelpView.FirstSteps
            : Topic is null ? HelpView.Window
            : HelpView.Guides;
    }

    [JsonSerializable(typeof(Stored))]
    internal sealed partial class StoredJson : JsonSerializerContext;
}
