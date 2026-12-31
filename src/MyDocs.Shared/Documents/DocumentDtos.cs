namespace MyDocs.Shared.Documents;

public sealed record DocumentVersionDto(int Number, string FileName, string ContentType, long Size, DateTimeOffset CreatedAt, string CreatedByName)
{
    /// <summary>Änderungsnotiz der Fassung (200).</summary>
    public string? Note { get; init; }

    /// <summary>Name beim Hochladen (299); null, wenn die Version in myDocs entstanden ist.</summary>
    public string? OriginalName { get; init; }

    /// <summary>Name beim Herunterladen und Öffnen (299); <see cref="FileName"/> ist der interne.</summary>
    public string? DownloadName { get; init; }

    /// <summary>Stand der Verarbeitung im Worker (<see cref="ProcessingStates"/>).</summary>
    public string Processing { get; init; } = ProcessingStates.Pending;

    /// <summary>
    /// Typ der Vorschau im Browser: <c>application/pdf</c> für das PDF aus dem Worker, sonst der Typ des Originals,
    /// wenn er in <see cref="Previews.InlineTypes"/> steht; null ohne Vorschau.
    /// </summary>
    public string? PreviewType { get; init; }

    public bool HasThumbnail { get; init; }

    /// <summary>Status (<see cref="ReleaseStates"/>, 310); null bei Dateien ohne Freigabe, etwa Scans.</summary>
    public string? Status { get; init; }

    public DateTimeOffset? ReleasedAt { get; init; }

    public string? ReleasedByName { get; init; }

    /// <summary>Zählt, wie oft der Entwurf überschrieben wurde; die Nummer der Fassung bleibt dabei gleich.</summary>
    public int Revision { get; init; }
}

/// <summary>Stand der Verarbeitung (24): wartet, fertig (auch wenn ein Schritt nicht ging) oder aufgegeben.</summary>
public static class ProcessingStates
{
    public const string Pending = "pending";
    public const string Done = "done";
    public const string Failed = "failed";
}

/// <summary>Dokument mit allen Versionen (neueste zuerst), seinen Objekten und den Rechten des Aufrufers.</summary>
public sealed record DocumentDto(Guid Id, string Title, DateOnly? DocumentDate, string? Note, IReadOnlyList<DocumentVersionDto> Versions,
    IReadOnlyList<Guid> ObjectIds, bool CanEdit, DateTimeOffset UpdatedAt, DateTimeOffset? DeletedAt)
{
    public DocumentVersionDto Current => Versions[0];

    /// <summary>Status der aktuellen Fassung (<see cref="ReleaseStates"/>, 310); null ohne Freigabe.</summary>
    public string? Status => Current.Status;

    /// <summary>Freigegeben und damit nur zu lesen, bis eine neue Fassung entsteht (310).</summary>
    public bool IsReleased => Status == ReleaseStates.Released;

    /// <summary>Dokumentnummer (234) wie <c>D-000123</c>.</summary>
    public string? Number { get; init; }

    /// <summary>Dokumentart (<see cref="DocumentKinds"/>).</summary>
    public string? Kind { get; init; }

    /// <summary>Office-Datei mit Makros: Vorsicht beim Öffnen (49).</summary>
    public bool HasMacros { get; init; }

    /// <summary>Wer das Dokument gerade im Desktop-Client bearbeitet (17), seit wann, und ob man es selbst ist.</summary>
    public string? LockedByName { get; init; }

    public DateTimeOffset? LockedAt { get; init; }

    public bool LockedByMe { get; init; }

    /// <summary>Art der Sperre (<see cref="LockKinds"/>): Check-out im Desktop oder Editor.</summary>
    public string? LockKind { get; init; }

    /// <summary>Wie das Dokument bearbeitet wird (185): Kapitel-Editor, Texteditor oder Check-out.</summary>
    public string? EditMode { get; init; }

    /// <summary>Aufbewahren bis (28, 174): nach Regel oder von Hand; <see cref="RetentionRules.Forever"/> dauerhaft, null ohne Frist.</summary>
    public DateOnly? RetainUntil { get; init; }

    /// <summary>Von Hand gesetzt statt nach der Regel.</summary>
    public bool RetentionManual { get; init; }

    /// <summary>Geht als feste Kopie mit nach myLife (58).</summary>
    public bool ToMyLife { get; init; }

    /// <summary>Liegt im Archiv (259): von Hand oder weil alle Einträge nicht mehr laufen.</summary>
    public bool Archived { get; init; }

    /// <summary>Von Hand ins Archiv gelegt; nur dann lässt es sich auch von Hand zurückholen.</summary>
    public bool ArchivedManually { get; init; }

    /// <summary>Steuerjahr (180); gesetzt heißt: steuerlich relevant.</summary>
    public int? TaxYear { get; init; }

    /// <summary>Steuerkategorie (<see cref="TaxCategories"/>), nur mit Steuerjahr.</summary>
    public string? TaxCategory { get; init; }

    /// <summary>Vorschlag (207), solange das Dokument kein Steuerjahr hat und niemand ihn abgelehnt hat.</summary>
    public TaxSuggestionDto? TaxSuggestion { get; init; }

    /// <summary>
    /// Die Einträge aus <see cref="DocumentDto.ObjectIds"/> mit Titel und Typ (228), nach Titel sortiert. Alle sind
    /// gleichrangig: Es gibt keinen Haupteintrag, nur ein Dokument an mehreren Stellen.
    /// </summary>
    public IReadOnlyList<DocumentObjectRefDto> Objects { get; init; } = [];

    /// <summary>Wiedervorlage (266); null ohne.</summary>
    public DocumentReminderDto? Reminder { get; init; }
}

/// <summary>Ein Eintrag, zu dem ein Dokument gehört (228).</summary>
public sealed record DocumentObjectRefDto(Guid Id, string Title, string TypeKey);

/// <summary>Check-out (17, 156): ausgecheckte Version und wie lange die Sperre hält.</summary>
public sealed record CheckoutDto(DocumentDto Document, int BaseVersion, DateTimeOffset ExpiresAt)
{
    /// <summary>Stand des Entwurfs beim Auschecken (<see cref="DocumentVersionDto.Revision"/>).</summary>
    public int BaseRevision { get; init; }
}

/// <summary>
/// Ergebnis eines Uploads aus dem Check-out. Bei <see cref="Conflict"/> gab es inzwischen eine neuere Version oder die
/// Sperre war weg; die Datei liegt dann als eigenes Dokument vor, an dem weitergearbeitet wird.
/// </summary>
public sealed record CheckoutUploadResult(DocumentDto Document, bool Conflict, int BaseVersion)
{
    public int BaseRevision { get; init; }
}

/// <summary>Art einer Sperre (156, 193).</summary>
public static class LockKinds
{
    public const string Checkout = "checkout";
    public const string Editor = "editor";

    /// <summary>Bearbeiten in Office oder LibreOffice über WebDAV (252).</summary>
    public const string WebDav = "webdav";
}

/// <summary>Adresse zum Bearbeiten über WebDAV (252): gilt nur für dieses Dokument und diese Person.</summary>
public sealed record WebDavLinkDto(string Url, string FileName, DateTimeOffset ExpiresAt);

/// <summary>Welche Dateien sich über WebDAV bearbeiten lassen und mit welchem Programm (252).</summary>
public static class WebDavApps
{
    private static readonly Dictionary<string, string> Office = new(StringComparer.OrdinalIgnoreCase)
    {
        [".doc"] = "ms-word", [".docx"] = "ms-word", [".docm"] = "ms-word", [".dot"] = "ms-word", [".dotx"] = "ms-word", [".rtf"] = "ms-word", [".odt"] = "ms-word",
        [".xls"] = "ms-excel", [".xlsx"] = "ms-excel", [".xltx"] = "ms-excel", [".xlsm"] = "ms-excel", [".csv"] = "ms-excel", [".ods"] = "ms-excel",
        [".ppt"] = "ms-powerpoint", [".pptx"] = "ms-powerpoint", [".pptm"] = "ms-powerpoint", [".odp"] = "ms-powerpoint",
    };

    public static bool Supports(string? fileName) => OfficeScheme(fileName) is not null;

    /// <summary>Protokoll von Microsoft Office für die Datei (<c>ms-word</c>, <c>ms-excel</c>, <c>ms-powerpoint</c>); null, wenn keins passt.</summary>
    public static string? OfficeScheme(string? fileName) => Office.GetValueOrDefault(Path.GetExtension(fileName ?? string.Empty));

    /// <summary>Link, der Word, Excel oder PowerPoint mit der Adresse zum Bearbeiten öffnet.</summary>
    public static string? OfficeLink(WebDavLinkDto link) =>
        link is null ? null : OfficeScheme(link.FileName) is { } scheme ? $"{scheme}:ofe|u|{link.Url}" : null;

    /// <summary>Link, der LibreOffice mit der Adresse zum Bearbeiten öffnet.</summary>
    public static string LibreOfficeLink(WebDavLinkDto link) => $"vnd.libreoffice.command:ofe|u|{link?.Url}";
}

public static class CheckoutRules
{
    /// <summary>So lange hält eine Sperre ohne Lebenszeichen des Clients (Upload oder Heartbeat).</summary>
    public static readonly TimeSpan LockLifetime = TimeSpan.FromHours(24);
}

public sealed record DocumentUpdateRequest(string Title, DateOnly? DocumentDate, string? Note)
{
    /// <summary>Dokumentart; null lässt sie leer.</summary>
    public string? Kind { get; init; }

    /// <summary>Steuerjahr (180); null: nicht steuerlich relevant.</summary>
    public int? TaxYear { get; init; }

    /// <summary>Steuerkategorie (<see cref="TaxCategories"/>); verlangt ein Steuerjahr.</summary>
    public string? TaxCategory { get; init; }
}

/// <summary>
/// Eingebaute Dokumentarten (20); Texte unter <c>DocumentKind_{Schlüssel}</c>. Daran hängen die Aufbewahrungsfristen (28,
/// <see cref="RetentionRules"/>). Name, Frist und ob aktiv stellt die Verwaltung ein, dazu eigene Arten (253,
/// <see cref="DocumentKindCatalog"/>).
/// </summary>
public static class DocumentKinds
{
    public const string Other = "other";

    /// <summary>Schlüssel eigener Arten beginnen so, gefolgt von 16 Hexziffern (die Spalten fassen 30 Zeichen).</summary>
    public const string CustomPrefix = "custom-";

    public const int MaxNameLength = 60;

    public const int MaxYears = 30;

    public static IReadOnlyList<string> BuiltIn { get; } =
    [
        "invoice", "letter", "contract", "policy", "notice", "statement", "cancellation", "certificate", "receipt", "payslip",
        "warranty", "manual", "medicalReport", "installation", "configuration", "update", "whitePaper", Other,
    ];

    public static bool IsBuiltIn(string? kind) => kind is not null && BuiltIn.Contains(kind);

    public static bool IsCustom(string? kind) => kind?.StartsWith(CustomPrefix, StringComparison.Ordinal) == true;

    public static string NewCustomKey() => CustomPrefix + Guid.NewGuid().ToString("N")[..16];
}

/// <summary>Kamera-Upload (23): so viele Seiten höchstens in einem Dokument.</summary>
public static class CameraLimits
{
    public const int MaxPages = 50;
}

/// <summary>Eingangskanäle (19); Texte unter <c>DocumentSource_{Schlüssel}</c>.</summary>
public static class DocumentSources
{
    public const string Upload = "upload";
    public const string Camera = "camera";
    public const string Scan = "scan";
    public const string Mail = "mail";
    public const string Desktop = "desktop";

    /// <summary>In der App aus einer Vorlage angelegt (184).</summary>
    public const string Template = "template";
}

/// <summary>
/// Ein Dokument, das die hochgeladene Datei vermutlich schon enthält (300). <see cref="SameContent"/>: sicher dieselbe
/// Datei, sonst nur der gleiche Name beim Hochladen.
/// </summary>
public sealed record DuplicateDto(Guid Id, string Number, string Title, string? OriginalName, DateTimeOffset UploadedAt, bool SameContent,
    DocumentObjectRefDto? Entry, bool CanAddVersion);

/// <summary>Ein Dokument im Posteingang (20).</summary>
public sealed record InboxItemDto(Guid Id, string Title, string? Kind, DateOnly? DocumentDate, string Source, string? SourceDetail,
    bool Household, DateTimeOffset CreatedAt, DocumentVersionDto Current, DateTimeOffset? DeletedAt)
{
    /// <summary>Dokumentnummer (234) wie <c>D-000123</c>.</summary>
    public string? Number { get; init; }

    public bool HasMacros { get; init; }

    /// <summary>Zuordnungsvorschläge aus dem erkannten Text (20, 175), der beste zuerst; nur in der Liste des Posteingangs.</summary>
    public IReadOnlyList<InboxSuggestionDto> Suggestions { get; init; } = [];

    /// <summary>Steuerlich relevant? (207) Füllt beim Zuordnen Steuerjahr und Kategorie vor.</summary>
    public TaxSuggestionDto? TaxSuggestion { get; init; }

    /// <summary>Datumsangaben aus dem erkannten Text (256) zur Auswahl als Dokumentdatum; nur in der Liste des Posteingangs.</summary>
    public IReadOnlyList<DateOnly> DateSuggestions { get; init; } = [];

    /// <summary>Vermutlich schon vorhanden (300); nur in der Liste des Posteingangs.</summary>
    public IReadOnlyList<DuplicateDto> Duplicates { get; init; } = [];

    /// <summary>Wiedervorlage (266); bleibt beim Zuordnen erhalten.</summary>
    public DocumentReminderDto? Reminder { get; init; }
}

/// <summary>
/// Ein Eintrag, dessen Nummern oder IBAN im Text des Dokuments stehen, mit den Feldern, die passen; oder den eine
/// Regel für den Posteingang (254) vorschlägt, dann ohne Felder und mit dem Namen der Regel.
/// </summary>
public sealed record InboxSuggestionDto(Guid ObjectId, string Title, string TypeKey, IReadOnlyList<string> Fields)
{
    /// <summary>Name der Regel (254), die den Eintrag vorschlägt; die Zuordnung wählt ihn gleich aus.</summary>
    public string? Rule { get; init; }
}

/// <summary>
/// Zuordnen aus dem Posteingang: Angaben, mindestens ein Eintrag und auf Wunsch ein Vorgang dazu (zuständig ist,
/// wer zuordnet).
/// </summary>
public sealed record InboxAssignRequest(string Title, string? Kind, DateOnly? DocumentDate, IReadOnlyList<Guid> ObjectIds, string? TaskTitle, DateOnly? TaskDueOn)
{
    /// <summary>Steuerjahr (180); null: nicht steuerlich relevant. Lag ein Vorschlag vor, gilt er damit als abgelehnt (207).</summary>
    public int? TaxYear { get; init; }

    public string? TaxCategory { get; init; }

    /// <summary>Wiedervorlage setzen oder (ohne Datum) entfernen; null lässt sie, wie sie ist.</summary>
    public DocumentReminderRequest? Reminder { get; init; }
}

/// <summary>Ergebnis der erneuten Analyse (258).</summary>
public static class DocumentAnalysisOutcomes
{
    /// <summary>Keine Regel passt, oder es steht schon alles so da.</summary>
    public const string Unchanged = "unchanged";
    public const string Changed = "changed";
    public const string Assigned = "assigned";

    /// <summary>Der Text wird erst (neu) erkannt, danach greifen die Regeln.</summary>
    public const string Waiting = "waiting";
}

public sealed record DocumentAnalysisDto(string Outcome);

/// <summary>Von einer Posteingangsregel automatisch zugeordnet (258), mit den Einträgen, die die Person sieht.</summary>
public sealed record AutoAssignedDto(Guid Id, string Title, string Number, DateTimeOffset AssignedAt, string Rule, IReadOnlyList<DocumentObjectRefDto> Objects);

/// <summary>In den Posteingang des Haushalts geben oder ihn selbst übernehmen.</summary>
public sealed record InboxOwnerRequest(bool Household);

/// <summary>Zuordnung zu Objekten (21); mindestens eines.</summary>
public sealed record DocumentObjectsRequest(IReadOnlyList<Guid> ObjectIds);

/// <summary>Fehlercodes; Texte unter <c>DocumentError_{Code}</c>.</summary>
public static class DocumentErrors
{
    public const string TooLarge = "too-large";
    public const string NoFile = "no-file";

    /// <summary>Vermutlich schon vorhanden (300); nur auf Verlangen geprüft.</summary>
    public const string Duplicate = "duplicate";
    public const string NotFound = "not-found";
    public const string Forbidden = "forbidden";
    public const string NeedsObject = "needs-object";
    public const string TitleRequired = "title-required";
    public const string InvalidKind = "invalid-kind";
    public const string InvalidTaxYear = "invalid-tax-year";
    public const string InvalidTaxCategory = "invalid-tax-category";
    public const string TaskTitleRequired = "task-title-required";
    public const string InvalidImage = "invalid-image";
    public const string TooManyPages = "too-many-pages";
    public const string Locked = "locked";
    public const string NotLocked = "not-locked";
    public const string WebDavType = "webdav-type";
    public const string ReminderDate = "reminder-date";
    public const string ReminderInvalid = "reminder-invalid";

    /// <summary>Die gewählte Person darf das Dokument nicht sehen (268).</summary>
    public const string ReminderPerson = "reminder-person";

    /// <summary>Im Archiv, weil alle Einträge nicht mehr laufen (259); von Hand nicht zurückzuholen.</summary>
    public const string ArchivedByEntry = "archived-by-entry";

    /// <summary>Freigegeben (310): Bearbeiten geht erst mit einer neuen Fassung.</summary>
    public const string Released = "released";

    /// <summary>Verlangt ein freigegebenes Dokument, dieses ist noch Entwurf (310).</summary>
    public const string NotReleased = "not-released";

    /// <summary>Dateien dieser Art haben keine Freigabe (310), etwa Scans.</summary>
    public const string NoRelease = "no-release";

    /// <summary>Verwerfen geht nur, wenn es eine frühere Fassung gibt (310).</summary>
    public const string OnlyVersion = "only-version";

    /// <summary>Der Stempel „ENTWURF“ ließ sich nicht setzen; ohne ihn zeigt myDocs das PDF nicht (311).</summary>
    public const string StampFailed = "stamp-failed";
}

/// <summary>Ins Archiv legen oder zurückholen (259).</summary>
public sealed record DocumentArchiveRequest(bool Archived);

/// <summary>Ansicht einer Liste (259). Werte stehen in Adressen.</summary>
public static class ListViews
{
    public const string Current = "current";
    public const string Archive = "archive";
    public const string Trash = "trash";
}

/// <summary>Was Archiv und Papierkorb zeigen (259): eingegrenzt wie die Liste, aus der man wechselt; ohne Angabe alles Sichtbare.</summary>
public sealed record ShelfFilter(string? Query = null, int? Area = null, int? TaxYear = null, string? Kind = null, string? TaxCategory = null, Guid? ObjectId = null);

/// <summary>Dokument im Archiv oder Papierkorb (259).</summary>
public sealed record ShelfDocumentDto(Guid Id, string Number, string Title, string? Kind, DateOnly? DocumentDate, string FileName, string ContentType, string? PreviewType,
    IReadOnlyList<DocumentObjectRefDto> Objects, bool CanEdit, bool ArchivedManually, DateTimeOffset? DeletedAt)
{
    /// <summary>Status der aktuellen Fassung (<see cref="ReleaseStates"/>, 310).</summary>
    public string? Status { get; init; }
}

/// <summary>Was der Browser direkt anzeigen darf. Alles andere nur als Download, vor allem kein SVG und kein HTML.</summary>
public static class Previews
{
    public static IReadOnlySet<string> InlineTypes { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf", "image/png", "image/jpeg", "image/gif", "image/webp",
    };

    public static bool IsImage(string contentType) => contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) && InlineTypes.Contains(contentType);
}
