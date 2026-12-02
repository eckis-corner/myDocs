namespace MyDocs.Shared.Documents;

/// <summary>
/// Gespeicherte Einstellung einer Dokumentart (253): bei eingebauten nur, wenn sie vom Grundbestand abweicht, eigene
/// immer. <see cref="Name"/> null heißt die eingebaute Übersetzung, <see cref="Basis"/> null keine Frist.
/// </summary>
public sealed record DocumentKindSetting(string Key, string? Name, bool Active, RetentionBasis? Basis, int Years);

/// <summary>Einstellungen zu den Dokumentarten als JSON in <c>system_settings</c>.</summary>
public sealed record DocumentKindSettingsDto
{
    public List<DocumentKindSetting> Kinds { get; init; } = [];
}

/// <summary>
/// Eine Dokumentart, wie sie gilt (253). <see cref="Name"/> null: der Text <c>DocumentKind_{Key}</c> der Oberfläche.
/// <see cref="Basis"/> null: keine Frist.
/// </summary>
public sealed record DocumentKindDto(string Key, string? Name, bool BuiltIn, bool Active, RetentionBasis? Basis, int Years)
{
    /// <summary>Eingebaut und vom Grundbestand abweichend: „Zurücksetzen“ ist möglich.</summary>
    public bool Customized { get; init; }

    /// <summary>
    /// Dokumente mit dieser Art (nicht gelöscht); in der Liste für alle nur 0 oder 1, gezählt nur in der Verwaltung.
    /// Deaktivierte Arten mit Dokumenten bleiben damit im Suchfilter.
    /// </summary>
    public int Documents { get; init; }

    /// <summary>Vorlagen, die diese Art setzen (nur in der Verwaltung gezählt).</summary>
    public int Templates { get; init; }
}

/// <summary>Dokumentart ändern oder anlegen (253).</summary>
public sealed record DocumentKindRequest(string? Name, bool Active, RetentionBasis? Basis, int Years);

/// <summary>Was eine neue Frist bewirkt: so viele Dokumente werden dadurch sofort fällig.</summary>
public sealed record DocumentKindImpactDto(int DueNow);

/// <summary>Fehler der Verwaltung der Dokumentarten.</summary>
public static class DocumentKindErrors
{
    public const string NotFound = "kind-not-found";
    public const string NameRequired = "kind-name-required";
    public const string NameTaken = "kind-name-taken";
    public const string InvalidRetention = "kind-invalid-retention";
    public const string BuiltIn = "kind-built-in";
    public const string InUse = "kind-in-use";
}

/// <summary>
/// Alle Dokumentarten mit den Einstellungen der Verwaltung (253): der Grundbestand mit seinen Vorschlagsfristen
/// (<see cref="RetentionRules.ByKind"/>), darüber die gespeicherten Abweichungen und die eigenen Arten.
/// </summary>
public sealed class DocumentKindCatalog
{
    private readonly Dictionary<string, DocumentKindDto> _kinds = new(StringComparer.Ordinal);

    public DocumentKindCatalog(DocumentKindSettingsDto? settings)
    {
        var stored = (settings?.Kinds ?? []).GroupBy(k => k.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);
        foreach (var key in DocumentKinds.BuiltIn)
        {
            var standard = Standard(key);
            _kinds[key] = stored.TryGetValue(key, out var setting)
                ? new DocumentKindDto(key, string.IsNullOrWhiteSpace(setting.Name) ? null : setting.Name, true, setting.Active, setting.Basis, Years(setting))
                    { Customized = !IsStandard(setting, standard) }
                : standard;
        }

        foreach (var setting in stored.Values.Where(s => DocumentKinds.IsCustom(s.Key)))
        {
            _kinds[setting.Key] = new DocumentKindDto(setting.Key, setting.Name?.Trim() ?? setting.Key, false, setting.Active, setting.Basis, Years(setting));
        }
    }

    /// <summary>Nur der Grundbestand, ohne Einstellungen.</summary>
    public static DocumentKindCatalog Default { get; } = new(null);

    /// <summary>Eingebaute zuerst in fester Reihenfolge, dann die eigenen; sortiert wird in der Oberfläche nach Namen.</summary>
    public IReadOnlyCollection<DocumentKindDto> All => _kinds.Values;

    public DocumentKindDto? Find(string? key) => key is not null && _kinds.TryGetValue(key, out var kind) ? kind : null;

    /// <summary>Eigener Name der Art (für Suchtext und Export), null bei der eingebauten Übersetzung oder ohne Art.</summary>
    public string? CustomName(string? key) => Find(key)?.Name;

    /// <summary>
    /// Darf ein Dokument oder eine Vorlage diese Art bekommen? Leer geht immer, sonst nur aktive Arten; die bisherige
    /// Art darf bleiben, auch wenn sie inzwischen deaktiviert ist (253).
    /// </summary>
    public bool CanAssign(string? kind, string? current = null) =>
        kind is null || (Find(kind) is { } found && (found.Active || string.Equals(kind, current, StringComparison.Ordinal)));

    /// <summary>Frist der Art ohne die Sonderregel für Anschaffungen; null ohne Art oder ohne Frist.</summary>
    public RetentionRule? RuleFor(string? kind) => Find(kind) is { Basis: { } basis } found ? new RetentionRule(found.Key, found.Years, basis) : null;

    /// <summary>Frist für ein Dokument an Einträgen dieser Typen (<see cref="RetentionRules.Adjust"/>).</summary>
    public RetentionRule? RuleFor(string? kind, IEnumerable<string> linkedTypeKeys) => RetentionRules.Adjust(RuleFor(kind), linkedTypeKeys);

    /// <summary>Gültig: Jahre im Rahmen; bei „dauerhaft“ und „keine Frist“ zählen sie nicht.</summary>
    public static bool IsValidRetention(RetentionBasis? basis, int years) =>
        basis is null || (Enum.IsDefined(basis.Value) && years is >= 0 and <= DocumentKinds.MaxYears);

    /// <summary>Eine eingebaute Art im Grundbestand.</summary>
    public static DocumentKindDto Standard(string key) =>
        RetentionRules.ByKind.TryGetValue(key, out var rule)
            ? new DocumentKindDto(key, null, true, true, rule.Basis, rule.Years)
            : new DocumentKindDto(key, null, true, true, null, 0);

    private static int Years(DocumentKindSetting setting) =>
        setting.Basis is null or RetentionBasis.Forever ? 0 : Math.Clamp(setting.Years, 0, DocumentKinds.MaxYears);

    private static bool IsStandard(DocumentKindSetting setting, DocumentKindDto standard) =>
        string.IsNullOrWhiteSpace(setting.Name) && setting.Active && setting.Basis == standard.Basis && Years(setting) == standard.Years;
}
