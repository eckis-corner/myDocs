namespace MyDocs.Shared.Objects;

/// <summary>Muster des Lebenszyklus (9). Jeder Typ wählt eines; Typen ohne Muster haben keinen Lebenszyklus.</summary>
public enum LifecyclePattern
{
    None,

    /// <summary>in Abschluss → aktiv → gekündigt (läuft bis …) → beendet → archiviert.</summary>
    Contract,

    /// <summary>Verträge &amp; Abos (309): aktiv, gekündigt, ruhend, beendet. Beendete liegen von selbst im Archiv.</summary>
    Subscription,

    /// <summary>gültig → läuft ab → abgelaufen → ersetzt → archiviert; „läuft ab“ und „abgelaufen“ setzt das System.</summary>
    Validity,

    /// <summary>vorhanden → abgegeben/verkauft → archiviert.</summary>
    Asset,

    /// <summary>Steuerjahr (180): in Arbeit → abgegeben → beschieden → bestandskräftig → archiviert.</summary>
    TaxReturn,

    /// <summary>Angelegenheit, etwa Korrespondenz (236): offen → erledigt → archiviert.</summary>
    Matter,

    /// <summary>Selbst betriebener Service (305): aktiv → beendet → archiviert.</summary>
    Service,
}

/// <summary>Zustände aller Muster. Texte unter <c>Lifecycle_{Zustand}</c>. Werte landen in der Datenbank: nur ergänzen.</summary>
public static class LifecycleStates
{
    public const string Draft = "draft";
    public const string Active = "active";
    public const string Cancelled = "cancelled";
    public const string Ended = "ended";
    public const string Valid = "valid";
    public const string Expiring = "expiring";
    public const string Expired = "expired";
    public const string Replaced = "replaced";
    public const string Present = "present";
    public const string Disposed = "disposed";
    public const string Archived = "archived";
    public const string InProgress = "inProgress";
    public const string Filed = "filed";
    public const string Assessed = "assessed";
    public const string Final = "final";
    public const string Open = "open";
    public const string Done = "done";
    public const string Paused = "paused";

    /// <summary>Zustände, die nur der Wiedervorlage-Dienst setzt (aus dem Ablaufdatum).</summary>
    public static IReadOnlySet<string> Automatic { get; } = new HashSet<string>(StringComparer.Ordinal) { Expiring, Expired };

    /// <summary>Zustände, in denen ein Objekt nicht mehr läuft: keine Wiedervorlage, keine Zahlungen.</summary>
    public static IReadOnlySet<string> Inactive { get; } = new HashSet<string>(StringComparer.Ordinal) { Ended, Replaced, Disposed, Archived, Final, Done };

    /// <summary>Sind alle Einträge eines Dokuments in einem dieser Zustände, liegt es von selbst im Archiv (259).</summary>
    public static IReadOnlySet<string> ArchivesDocuments { get; } = new HashSet<string>(StringComparer.Ordinal) { Ended, Replaced, Disposed, Archived, Done };
}

/// <summary>Ein Wechsel im Lebenszyklus, den eine Person auslöst: Zustand, Datum (etwa „gekündigt zum“) und Nachfolger.</summary>
public sealed record LifecycleChangeRequest(string State, DateOnly? Date, Guid? ReplacedById, uint Version);

/// <summary>Lebenszyklus je Muster: Anfangszustand und erlaubte Wechsel von Hand (9).</summary>
public static class Lifecycle
{
    private static readonly Dictionary<LifecyclePattern, (string Initial, Dictionary<string, string[]> Next)> Patterns = new()
    {
        [LifecyclePattern.Contract] = (LifecycleStates.Active, new()
        {
            [LifecycleStates.Draft] = [LifecycleStates.Active, LifecycleStates.Archived],
            [LifecycleStates.Active] = [LifecycleStates.Cancelled, LifecycleStates.Ended],
            [LifecycleStates.Cancelled] = [LifecycleStates.Active, LifecycleStates.Ended],
            [LifecycleStates.Ended] = [LifecycleStates.Archived, LifecycleStates.Active],
            [LifecycleStates.Archived] = [LifecycleStates.Ended],
        }),
        [LifecyclePattern.Subscription] = (LifecycleStates.Active, new()
        {
            [LifecycleStates.Active] = [LifecycleStates.Ended, LifecycleStates.Cancelled, LifecycleStates.Paused],
            [LifecycleStates.Cancelled] = [LifecycleStates.Active, LifecycleStates.Ended],
            [LifecycleStates.Paused] = [LifecycleStates.Active, LifecycleStates.Ended, LifecycleStates.Cancelled],
            [LifecycleStates.Ended] = [LifecycleStates.Active],
        }),
        [LifecyclePattern.Validity] = (LifecycleStates.Valid, new()
        {
            [LifecycleStates.Valid] = [LifecycleStates.Replaced, LifecycleStates.Archived],
            [LifecycleStates.Expiring] = [LifecycleStates.Replaced, LifecycleStates.Archived],
            [LifecycleStates.Expired] = [LifecycleStates.Replaced, LifecycleStates.Archived],
            [LifecycleStates.Replaced] = [LifecycleStates.Archived],
            [LifecycleStates.Archived] = [LifecycleStates.Valid],
        }),
        [LifecyclePattern.Asset] = (LifecycleStates.Present, new()
        {
            [LifecycleStates.Present] = [LifecycleStates.Disposed],
            [LifecycleStates.Disposed] = [LifecycleStates.Archived, LifecycleStates.Present],
            [LifecycleStates.Archived] = [LifecycleStates.Disposed],
        }),
        [LifecyclePattern.TaxReturn] = (LifecycleStates.InProgress, new()
        {
            [LifecycleStates.InProgress] = [LifecycleStates.Filed],
            [LifecycleStates.Filed] = [LifecycleStates.Assessed, LifecycleStates.InProgress],
            // Nach einem Einspruch oder einer Änderung kommt ein neuer Bescheid: zurück zu „abgegeben“.
            [LifecycleStates.Assessed] = [LifecycleStates.Final, LifecycleStates.Filed],
            [LifecycleStates.Final] = [LifecycleStates.Archived, LifecycleStates.Assessed],
            [LifecycleStates.Archived] = [LifecycleStates.Final],
        }),
        [LifecyclePattern.Matter] = (LifecycleStates.Open, new()
        {
            [LifecycleStates.Open] = [LifecycleStates.Done],
            // Kommt doch noch ein Brief, geht die Angelegenheit wieder auf.
            [LifecycleStates.Done] = [LifecycleStates.Archived, LifecycleStates.Open],
            [LifecycleStates.Archived] = [LifecycleStates.Done],
        }),
        [LifecyclePattern.Service] = (LifecycleStates.Active, new()
        {
            [LifecycleStates.Active] = [LifecycleStates.Ended],
            [LifecycleStates.Ended] = [LifecycleStates.Archived, LifecycleStates.Active],
            [LifecycleStates.Archived] = [LifecycleStates.Ended],
        }),
    };

    /// <summary>Muster je Typ (objekttypen.md, Abschnitt 3); Typen ohne Eintrag haben keinen Lebenszyklus.</summary>
    private static readonly Dictionary<string, LifecyclePattern> ByType = new(StringComparer.Ordinal)
    {
        ["bankAccount"] = LifecyclePattern.Contract,
        ["depot"] = LifecyclePattern.Contract,
        ["safeDeposit"] = LifecyclePattern.Contract,
        ["loan"] = LifecyclePattern.Contract,
        ["insurance"] = LifecyclePattern.Contract,
        ["contract"] = LifecyclePattern.Subscription,
        ["domain"] = LifecyclePattern.Contract,
        ["employment"] = LifecyclePattern.Contract,
        ["pension"] = LifecyclePattern.Contract,
        ["idDocument"] = LifecyclePattern.Validity,
        ["card"] = LifecyclePattern.Validity,
        ["legalDocument"] = LifecyclePattern.Validity,
        ["property"] = LifecyclePattern.Asset,
        ["vehicle"] = LifecyclePattern.Asset,
        ["asset"] = LifecyclePattern.Asset,
        ["onlineAccount"] = LifecyclePattern.Asset,
        ["cryptoWallet"] = LifecyclePattern.Asset,
        ["device"] = LifecyclePattern.Asset,
        ["purchase"] = LifecyclePattern.Asset,
        ["techDevice"] = LifecyclePattern.Asset,
        ["taxYear"] = LifecyclePattern.TaxReturn,
        ["correspondence"] = LifecyclePattern.Matter,
        ["service"] = LifecyclePattern.Service,
    };

    public static LifecyclePattern PatternOf(string typeKey) => ByType.GetValueOrDefault(typeKey, LifecyclePattern.None);

    public static string? InitialState(string typeKey) => Patterns.TryGetValue(PatternOf(typeKey), out var p) ? p.Initial : null;

    public static IReadOnlyList<string> StatesOf(string typeKey) =>
        Patterns.TryGetValue(PatternOf(typeKey), out var p) ? [.. p.Next.Keys] : [];

    /// <summary>Wechsel, die eine Person von <paramref name="state"/> aus auslösen darf.</summary>
    public static IReadOnlyList<string> NextStates(string typeKey, string? state) =>
        state is not null && Patterns.TryGetValue(PatternOf(typeKey), out var p) && p.Next.TryGetValue(state, out var next) ? next : [];

    public static bool CanChange(string typeKey, string? from, string to) => NextStates(typeKey, from).Contains(to);

    /// <summary>Braucht der Zustand ein Datum? „gekündigt zum“, „beendet am“, „abgegeben am“, „erledigt am“, „ruht seit“.</summary>
    public static bool NeedsDate(string state) => state is LifecycleStates.Cancelled or LifecycleStates.Ended or LifecycleStates.Disposed or LifecycleStates.Done or LifecycleStates.Paused;

    /// <summary>Steht der Eintrag im Archiv statt in der Liste? Archivierte (29), bei Verträgen &amp; Abos schon beendete (309).</summary>
    public static bool InArchive(string typeKey, string? state) =>
        state == LifecycleStates.Archived || (state == LifecycleStates.Ended && PatternOf(typeKey) == LifecyclePattern.Subscription);
}
