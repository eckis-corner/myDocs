using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.JSInterop;

namespace MyDocs.UI.Help;

/// <summary>Was das Hilfefenster zeigt; umgeschaltet wird mit den beiden Symbolen in der Kopfzeile.</summary>
public enum HelpView
{
    /// <summary>Die Anleitung: Themen zur angezeigten Seite, Suche und alle Teile, oder ein geöffnetes Thema.</summary>
    Guide,

    /// <summary>Das Tutorial: Kapitel mit Aufgaben zum Abhaken (275).</summary>
    Tutorial,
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
/// Zustand des Hilfefensters rechts (265, 270): ob es offen ist und was es zeigt. Die Übersicht der Anleitung folgt der
/// angezeigten Seite; ein geöffnetes Thema bleibt stehen, auch wenn man die Seite wechselt oder das Fenster schließt.
/// <para>
/// Ansicht und Thema liegen wie die Sprache im Browser, je Konto getrennt, nicht auf dem Server. Ohne Anmeldung wird
/// nichts gespeichert.
/// </para>
/// </summary>
public sealed partial class HelpState(IJSRuntime js)
{
    private readonly List<HelpContext> _contexts = [];
    private string? _userId;

    /// <summary>Schon vor dem Laden bewusst geöffnet, etwa über <c>/tutorial</c>: Das Gespeicherte überschreibt die Ansicht dann nicht.</summary>
    private bool _chosen;

    /// <summary>Das Thema wurde aus einem Kapitel der Tutorial geöffnet: „Zurück“ führt dorthin.</summary>
    private bool _fromTutorial;

    public bool IsOpen { get; private set; }

    public HelpView View { get; private set; } = HelpView.Guide;

    /// <summary>Das geöffnete Thema der Anleitung; null zeigt die Übersicht.</summary>
    public string? TopicId { get; private set; }

    /// <summary>Das geöffnete Kapitel der Tutorial; null zeigt die Auswahl.</summary>
    public string? ChapterId { get; private set; }

    /// <summary>Ein Thema oder Kapitel wurde gerade neu gewählt und beginnt oben; sonst gilt die gemerkte Leseposition.</summary>
    public bool StartsAtTop { get; private set; }

    public bool ShowsGuide => IsOpen && View == HelpView.Guide;

    public bool ShowsTutorial => IsOpen && View == HelpView.Tutorial;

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

    /// <summary>
    /// Das Fragezeichen in der Kopfzeile: öffnet das Fenster, bei einem angefangenen Thema wieder an dessen Stelle. Ist es
    /// offen, führt es vom Thema zur Übersicht der Seite und schließt von dort.
    /// </summary>
    public Task ToggleGuideAsync() => !ShowsGuide ? ShowAsync(HelpView.Guide) : TopicId is null ? CloseAsync() : ShowOverviewAsync();

    /// <summary>Der Doktorhut: öffnet die Tutorial dort, wo man war, oder schließt das Fenster.</summary>
    public Task ToggleTutorialAsync() => ShowsTutorial ? CloseAsync() : ShowAsync(HelpView.Tutorial);

    /// <summary>Die Übersicht zur angezeigten Seite. Das Fragezeichen eines Dialogs nimmt sie und schließt deshalb nie.</summary>
    public Task ShowOverviewAsync()
    {
        TopicId = null;
        return ShowAsync(HelpView.Guide);
    }

    /// <summary>Öffnet ein Thema der Anleitung; einen unbekannten Kurznamen beantwortet die Übersicht.</summary>
    public Task ShowTopicAsync(string topicId)
    {
        _fromTutorial = ShowsTutorial;
        TopicId = HelpContent.Topic(topicId)?.Id;
        return ShowAsync(HelpView.Guide, startsAtTop: true);
    }

    /// <summary>„Zurück“ aus einem Thema: zur Übersicht oder zum Kapitel, aus dem es geöffnet wurde.</summary>
    public Task LeaveTopicAsync()
    {
        TopicId = null;
        return ShowAsync(_fromTutorial ? HelpView.Tutorial : HelpView.Guide);
    }

    /// <summary>Öffnet die Tutorial mit einem Kapitel oder, ohne bekannten Kurznamen, mit der Auswahl.</summary>
    public Task ShowTutorialAsync(string? chapterId = null)
    {
        ChapterId = HelpContent.Current.Tutorial.Any(c => c.Id == chapterId) ? chapterId : null;
        return ShowAsync(HelpView.Tutorial, startsAtTop: ChapterId is not null);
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

    private Task ShowAsync(HelpView view, bool startsAtTop = false)
    {
        (IsOpen, View, StartsAtTop, _chosen) = (true, view, startsAtTop, true);
        Changed?.Invoke();
        return SaveAsync();
    }

    /// <summary>
    /// Nach der Anmeldung: lädt die Ansicht dieses Kontos. Beim allerersten Mal gehen die Tutorial von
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
        if (userId is null)
        {
            (IsOpen, View, TopicId, ChapterId, _chosen, _fromTutorial) = (false, HelpView.Guide, null, null, false, false);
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
            (IsOpen, View, ChapterId) = (stored.Open && wide, stored.FirstSteps ? HelpView.Tutorial : HelpView.Guide, stored.Chapter);
            TopicId = stored.Topic is { } topic ? HelpContent.Topic(topic)?.Id : null;
            StartsAtTop = false;
        }
        else if (!_chosen && wide)
        {
            (IsOpen, View, ChapterId) = (true, HelpView.Tutorial, HelpContent.WelcomeChapter);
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
            var stored = new Stored(IsOpen, View == HelpView.Tutorial, ChapterId, TopicId);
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

    /// <summary>„FirstSteps“ heißt so seit 1.7.3 und bleibt, damit gespeicherte Stände gültig bleiben; gemeint ist das Tutorial.</summary>
    internal sealed record Stored(bool Open, bool FirstSteps, string? Chapter, string? Topic = null);

    [JsonSerializable(typeof(Stored))]
    internal sealed partial class StoredJson : JsonSerializerContext;
}
