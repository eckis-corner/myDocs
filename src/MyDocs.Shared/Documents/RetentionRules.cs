namespace MyDocs.Shared.Documents;

/// <summary>Bezugspunkt einer Aufbewahrungsfrist (28, 174); Texte unter <c>RetentionBasis_{Wert}</c>.</summary>
public enum RetentionBasis
{
    /// <summary>Ab dem Dokumentdatum (ohne Datum: ab dem Eingang).</summary>
    DocumentDate,

    /// <summary>Ab dem Ende des Jahres des Dokumentdatums (Steuer, Kontoauszüge, Rechnungen).</summary>
    EndOfYear,

    /// <summary>Ab dem Ende der zugeordneten Einträge (Police, Vertrag, Kündigung); solange einer läuft, keine Frist.</summary>
    ObjectEnd,

    /// <summary>Dauerhaft aufbewahren.</summary>
    Forever,
}

/// <summary>Vorgeschlagene Aufbewahrung einer Dokumentart (28, 174). Nie automatisch löschen: Nach Ablauf entsteht „Aufräumen“.</summary>
public sealed record RetentionRule(string Kind, int Years, RetentionBasis Basis);

public static class RetentionRules
{
    /// <summary>Behalten ohne Frist (von Hand gesetzt).</summary>
    public static readonly DateOnly Forever = DateOnly.MaxValue;

    /// <summary>
    /// Vorschläge je Dokumentart (174), auf der sicheren Seite. „Sonstiges“ und Dokumente ohne Art haben keine Frist.
    /// </summary>
    public static IReadOnlyDictionary<string, RetentionRule> ByKind { get; } = new Dictionary<string, RetentionRule>(StringComparer.Ordinal)
    {
        ["invoice"] = new("invoice", 2, RetentionBasis.EndOfYear),
        ["receipt"] = new("receipt", 2, RetentionBasis.DocumentDate),
        ["letter"] = new("letter", 3, RetentionBasis.DocumentDate),
        ["contract"] = new("contract", 3, RetentionBasis.ObjectEnd),
        ["policy"] = new("policy", 3, RetentionBasis.ObjectEnd),
        ["cancellation"] = new("cancellation", 3, RetentionBasis.ObjectEnd),
        ["notice"] = new("notice", 10, RetentionBasis.EndOfYear),
        ["statement"] = new("statement", 10, RetentionBasis.EndOfYear),
        ["certificate"] = new("certificate", 0, RetentionBasis.Forever),
        ["payslip"] = new("payslip", 0, RetentionBasis.Forever),
        ["warranty"] = new("warranty", 0, RetentionBasis.ObjectEnd),
        ["manual"] = new("manual", 0, RetentionBasis.ObjectEnd),
        ["medicalReport"] = new("medicalReport", 0, RetentionBasis.Forever),
        ["installation"] = new("installation", 0, RetentionBasis.ObjectEnd),
        ["configuration"] = new("configuration", 0, RetentionBasis.ObjectEnd),
        ["update"] = new("update", 0, RetentionBasis.ObjectEnd),
        ["whitePaper"] = new("whitePaper", 0, RetentionBasis.ObjectEnd),
    };

    /// <summary>
    /// Typen, an denen Rechnungen und Belege so lange bleiben, wie der Eintrag läuft: Der Kaufbeleg einer Anschaffung
    /// braucht man für Garantie, Gewährleistung und Hausrat, solange man das Gerät hat (objekttypen.md, Abschnitt 6); ebenso
    /// beim Technikgerät (249).
    /// </summary>
    public static IReadOnlySet<string> KeepWhileObjectRuns { get; } = new HashSet<string>(StringComparer.Ordinal) { "purchase", "techDevice" };

    /// <summary>Vorschlag des Grundbestands; was gilt, steht im <see cref="DocumentKindCatalog"/> (253).</summary>
    public static RetentionRule? For(string? kind) => kind is not null && ByKind.TryGetValue(kind, out var rule) ? rule : null;

    /// <summary>Wie <see cref="Adjust"/> für den Vorschlag des Grundbestands.</summary>
    public static RetentionRule? For(string? kind, IEnumerable<string> linkedTypeKeys) => Adjust(For(kind), linkedTypeKeys);

    /// <summary>
    /// Die Regel für ein Dokument an Einträgen dieser Typen: Was ab Dokumentdatum oder Jahresende zählt (etwa Rechnung und
    /// Beleg), zählt an einer Anschaffung oder einem Technikgerät ab deren Ende, mit derselben Dauer. Gilt auch für eigene Arten (253).
    /// </summary>
    public static RetentionRule? Adjust(RetentionRule? rule, IEnumerable<string> linkedTypeKeys)
    {
        ArgumentNullException.ThrowIfNull(linkedTypeKeys);
        return rule is { Basis: RetentionBasis.DocumentDate or RetentionBasis.EndOfYear } && linkedTypeKeys.Any(KeepWhileObjectRuns.Contains)
            ? rule with { Basis = RetentionBasis.ObjectEnd }
            : rule;
    }
}

/// <summary>Ein Dokument, dessen Aufbewahrung abgelaufen ist (Seite „Aufräumen“).</summary>
public sealed record CleanupItemDto(Guid Id, string Title, string? Kind, DateOnly? DocumentDate, DateOnly RetainUntil, RetentionBasis? Basis, int Years,
    IReadOnlyList<Guid> ObjectIds, bool CanEdit);

/// <summary>Aufbewahrung von Hand: bis zu einem Tag, dauerhaft oder (beides leer) wieder nach der Regel.</summary>
public sealed record RetentionRequest(DateOnly? Until, bool Forever = false);
