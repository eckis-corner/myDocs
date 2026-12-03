namespace MyDocs.UI.Services;

/// <summary>Mehrfachauswahl einer Liste: ob der Auswahlmodus an ist und welche Zeilen angekreuzt sind.</summary>
public sealed class ListSelection<TKey>
    where TKey : notnull
{
    private readonly HashSet<TKey> _keys = [];

    public bool Active { get; private set; }

    /// <summary>Ein- oder ausschalten; die bisherige Auswahl entfällt.</summary>
    public void SetActive(bool active)
    {
        Active = active;
        _keys.Clear();
    }

    public void Clear() => _keys.Clear();

    public bool Contains(TKey key) => _keys.Contains(key);

    public void Toggle(TKey key)
    {
        if (!_keys.Remove(key))
        {
            _keys.Add(key);
        }
    }

    /// <summary>Die angekreuzten unter den sichtbaren Zeilen; was ein Filter ausblendet, ist nie mit betroffen.</summary>
    public List<TKey> Of(IEnumerable<TKey> visible) => [.. visible.Where(_keys.Contains).Distinct()];

    /// <summary>Alle sichtbaren ankreuzen; sind es schon alle, keine.</summary>
    public void ToggleAll(IReadOnlyCollection<TKey> visible)
    {
        var all = visible.All(_keys.Contains);
        _keys.Clear();
        if (!all)
        {
            _keys.UnionWith(visible);
        }
    }
}
