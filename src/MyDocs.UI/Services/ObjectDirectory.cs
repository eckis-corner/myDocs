using MyDocs.ApiClient;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;

namespace MyDocs.UI.Services;

/// <summary>
/// Was Formulare und Datenblätter nachschlagen: alle sichtbaren Objekte (für Verweise und Ablageorte) und die Personen.
/// Wird je Seite einmal geladen; nach dem Speichern lädt die Seite neu.
/// </summary>
public sealed class ObjectDirectory(ObjectClient objects, PersonClient persons)
{
    private Dictionary<Guid, ObjectSummaryDto> _objects = [];
    private Dictionary<Guid, PersonDto> _persons = [];

    public IReadOnlyCollection<ObjectSummaryDto> Objects => _objects.Values;

    public IReadOnlyCollection<PersonDto> Persons => _persons.Values;

    /// <summary>Personen mit Konto: für Zuständigkeit und Freigaben.</summary>
    public IEnumerable<PersonDto> Accounts => _persons.Values.Where(p => p.UserId is not null).OrderBy(p => p.DisplayName, StringComparer.CurrentCultureIgnoreCase);

    public async Task LoadAsync(CancellationToken ct = default)
    {
        var objectsTask = objects.ListAsync(ct: ct);
        var personsTask = persons.GetAllAsync(ct);
        _objects = (await objectsTask).ToDictionary(o => o.Id);
        _persons = (await personsTask).ToDictionary(p => p.Id);
    }

    /// <summary>Ohne Server füllen, etwa aus dem Offline-Stand des Desktop-Clients (251).</summary>
    public void Fill(IEnumerable<ObjectSummaryDto> items, IEnumerable<PersonDto> people)
    {
        _objects = items.DistinctBy(o => o.Id).ToDictionary(o => o.Id);
        _persons = people.DistinctBy(p => p.Id).ToDictionary(p => p.Id);
    }

    /// <summary>Anzeigename eines Eintrags, auf den etwas verweist (<see cref="ObjectSummaryDto.ReferenceName"/>).</summary>
    public string? TitleOf(Guid id) => _objects.TryGetValue(id, out var item) ? item.ReferenceName : null;

    public ObjectSummaryDto? Find(Guid id) => _objects.GetValueOrDefault(id);

    public string? PersonName(Guid? id) => id is { } p && _persons.TryGetValue(p, out var person) ? person.DisplayName : null;

    public IEnumerable<ObjectSummaryDto> OfTypes(IReadOnlyList<string> types, Guid? except = null) =>
        _objects.Values.Where(o => o.Id != except && (types.Count == 0 || types.Contains(o.TypeKey)))
            .OrderBy(o => o.ReferenceName, StringComparer.CurrentCultureIgnoreCase);

    public IEnumerable<ObjectSummaryDto> Locations => OfTypes([MyCommon.Catalog.ObjectCatalog.LocationType]);

    public IEnumerable<ObjectSummaryDto> Companies => OfTypes([MyCommon.Catalog.ObjectCatalog.CompanyType]);

    /// <summary>Einen gerade angelegten Eintrag aufnehmen, etwa eine Firma aus der Auswahl eines Felds (284).</summary>
    public void Add(ObjectSummaryDto item) => _objects[item.Id] = item;

    /// <summary>Objekte, die per Verweisfeld, Ablageort oder Firma auf <paramref name="id"/> zeigen (Verknüpfung in beide Richtungen).</summary>
    public IEnumerable<ObjectSummaryDto> ReferencesTo(Guid id)
    {
        var text = id.ToString();
        return _objects.Values.Where(o => o.Id != id && (o.Fields.ContainsValue(text) || o.Locations.ContainsValue(id)))
            .OrderBy(o => o.Title, StringComparer.CurrentCultureIgnoreCase);
    }
}
