using MyCommon.Catalog;

namespace MyDocs.Shared.Objects;

/// <summary>
/// Inhalt eines Objekts: Titel, Felder des Katalogs in kanonischer Form (<see cref="FieldValues"/>), gewählte
/// Ablageorte, Notizen und Ablaufdatum. Gemeinsam für Formular, API und den späteren Abgleich mit myLife (56).
/// </summary>
public sealed class ObjectData : IEditableFieldValues
{
    public string Title { get; set; } = string.Empty;

    public Dictionary<string, string> Fields { get; set; } = [];

    /// <summary>
    /// Ablageort- und Firmenfelder: Feldschlüssel → ID des Ablageorts oder der Firma; der Name steht zusätzlich im Feld
    /// (wie myLife, 143, 284). Ohne Eintrag hier ist der Feldwert Freitext.
    /// </summary>
    public Dictionary<string, Guid> Locations { get; set; } = [];

    public string? Notes { get; set; }

    /// <summary>Ablaufdatum, Bedeutung je Typ (Vertragsende, Gültigkeit …).</summary>
    public DateOnly? ExpiresOn { get; set; }

    /// <summary>„An Kündigung erinnern“ bei Verträgen: so viele Wochen vorher; null heißt nicht (261).</summary>
    public int? ReminderWeeks { get; set; }

    /// <summary>Preisliste eines Vertrags (262), nach Datum sortiert.</summary>
    public List<PriceEntry> Prices { get; set; } = [];

    public string Get(string key) => Fields.TryGetValue(key, out var value) ? value : string.Empty;

    public void Set(string key, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            Fields.Remove(key);
        }
        else
        {
            Fields[key] = value.Trim();
        }
    }

    public void SetLocation(string key, Guid? id, string? name)
    {
        if (id is { } location && !string.IsNullOrWhiteSpace(name))
        {
            Locations[key] = location;
            Set(key, name);
        }
        else
        {
            Locations.Remove(key);
            Set(key, null);
        }
    }

    public ObjectData Clone() => new()
    {
        Title = Title,
        Fields = new(Fields),
        Locations = new(Locations),
        Notes = Notes,
        ExpiresOn = ExpiresOn,
        ReminderWeeks = ReminderWeeks,
        Prices = [.. Prices],
    };
}

/// <summary>Eintrag in Listen: genug für Tabelle, Suche und Verweise.</summary>
public sealed record ObjectSummaryDto(Guid Id, string TypeKey, string Title, Guid? OwnerPersonId, Guid? ResponsiblePersonId,
    DateOnly? ExpiresOn, DateTimeOffset UpdatedAt, Dictionary<string, string> Fields, string? LifecycleState = null, DateOnly? LifecycleDate = null,
    DateOnly? LastReviewedOn = null, DateOnly? OverdueSince = null)
{
    /// <summary>
    /// Name, unter dem andere Einträge auf diesen verweisen (307): bei einer Domain der Domainname, denn ihr Titel ist frei
    /// und heißt bei mehreren oft gleich; sonst der Titel.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string ReferenceName => TypeKey == "domain" && Fields.GetValueOrDefault("domainName") is { Length: > 0 } name ? name : Title;

    /// <summary>Preisliste eines Vertrags (262).</summary>
    public List<PriceEntry> Prices { get; init; } = [];

    /// <summary>Verknüpfte Ablageorte und Firmen (wie <see cref="ObjectData.Locations"/>), für „Verwendet in“ (284).</summary>
    public Dictionary<string, Guid> Locations { get; init; } = [];
}

/// <summary>Ein Objekt mit allem, was die Objektseite braucht, und den Rechten des Aufrufers.</summary>
public sealed record ObjectDto(Guid Id, string TypeKey, ObjectData Data, Guid? OwnerPersonId, Guid? ResponsiblePersonId,
    IReadOnlyList<ObjectShareDto> Shares, bool CanEdit, bool CanManage, uint Version, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    DateTimeOffset? DeletedAt, string? LifecycleState = null, DateOnly? LifecycleDate = null, Guid? ReplacedById = null)
{
    /// <summary>Stand der Prüfung (13–16); null bei Einträgen ohne Prüfung.</summary>
    public ReviewInfoDto? Review { get; init; }

    /// <summary>„In myLife führen“ (57).</summary>
    public bool MyLife { get; init; } = true;
}

/// <summary>Neu anlegen oder speichern. <paramref name="OwnerPersonId"/> null heißt Haushalt.</summary>
public sealed record ObjectSaveRequest(string TypeKey, ObjectData Data, Guid? OwnerPersonId, Guid? ResponsiblePersonId, uint Version = 0)
{
    /// <summary>Nur beim Anlegen eines Vertrags: schon beendet, etwa beim Import (260). Ohne Folgevorgänge.</summary>
    public DateOnly? EndedOn { get; init; }
}

/// <summary>Freigabe eines privaten Objekts an ein Konto (33).</summary>
public sealed record ObjectShareDto(Guid UserId, bool CanEdit);

/// <summary>Eine Änderung der Historie (27): ein Feld von alt auf neu, wer, wann.</summary>
public sealed record ObjectHistoryDto(DateTimeOffset At, string ActorName, string Field, string? OldValue, string? NewValue);

/// <summary>Fehlercodes rund um Objekte; Texte unter <c>ObjectError_{Code}</c>, Feldfehler unter <c>FieldError_</c>.</summary>
public static class ObjectErrors
{
    public const string TypeUnknown = "type-unknown";
    public const string Invalid = "invalid";
    public const string NotFound = "not-found";
    public const string Forbidden = "forbidden";
    public const string Conflict = "conflict";
    public const string ResponsibleRequired = "responsible-required";
    public const string OwnerInvalid = "owner-invalid";
    public const string TypeOnlyInMyLife = "type-only-in-mylife";
    public const string LifecycleInvalid = "lifecycle-invalid";
    public const string LifecycleDateRequired = "lifecycle-date-required";
    public const string ReplacementInvalid = "replacement-invalid";
}

/// <summary>Validierungsfehler eines Objekts: Feldschlüssel (oder <c>title</c>) → Fehlercode.</summary>
public sealed record ObjectValidationProblem(string Title, Dictionary<string, string> Errors);
