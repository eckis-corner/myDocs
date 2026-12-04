namespace MyDocs.Shared.Templates;

/// <summary>Arten von Vorlagen (187); Texte unter <c>TemplateKind_{Schlüssel}</c>.</summary>
public static class TemplateKinds
{
    /// <summary>Beliebiges Format, wird kopiert; docx und odt mit Platzhaltern (201).</summary>
    public const string File = "file";

    /// <summary>Kapitelgerüst mit Mustertext für Kapiteldokumente (.md).</summary>
    public const string Chapter = "chapter";

    /// <summary>.dotx/.docx mit Design und Branding für das PDF der Kapiteldokumente.</summary>
    public const string Layout = "layout";

    public static IReadOnlyList<string> All { get; } = [File, Chapter, Layout];

    public static bool IsValid(string? kind) => kind is not null && All.Contains(kind);
}

/// <summary>Eine Vorlage mit ihrer aktuellen Version und den Rechten des Aufrufers.</summary>
public sealed record TemplateDto(Guid Id, string Kind, string Name, string? Description, string Format, string? DocumentKind, bool Household,
    bool BuiltIn, bool Hidden, bool CanEdit, int Version, string FileName, DateTimeOffset UpdatedAt)
{
    /// <summary>Schlüssel einer mitgelieferten Vorlage (190); ihr Name steht dann unter <c>BuiltInTemplate_{Schlüssel}</c>. Leer, wenn sie einen eigenen Namen hat (264).</summary>
    public string? BuiltInKey { get; init; }

    /// <summary>Womit sich der Inhalt bearbeiten lässt (<see cref="EditModes"/>, 264).</summary>
    public string? EditMode { get; init; }

    /// <summary>Mitgelieferte Vorlage mit eigenen Änderungen; sie lässt sich zurücksetzen (264).</summary>
    public bool Customized { get; init; }

    /// <summary>myDocs liefert einen neueren Stand mit, den die eigenen Änderungen verdecken (264).</summary>
    public bool UpdateAvailable { get; init; }

    /// <summary>Mitgelieferte Vorlagen lassen sich nur ausblenden.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool CanDelete => CanEdit && !BuiltIn;

    /// <summary>Wem eine private Vorlage gehört.</summary>
    public string? OwnerName { get; init; }

    /// <summary>Platzhalter in der Datei (201) und die darunter, die myDocs nicht kennt.</summary>
    public IReadOnlyList<string> Placeholders { get; init; } = [];

    public IReadOnlyList<string> UnknownPlaceholders { get; init; } = [];

    /// <summary>Bei Kapitelvorlagen: die Layoutvorlage für das PDF.</summary>
    public Guid? LayoutTemplateId { get; init; }

    /// <summary>Bei Layoutvorlagen: PDF-Einstellungen der Vorlage (199) und das Ergebnis der Prüfung (223).</summary>
    public MyDocs.Shared.Documents.PdfSettingsDto? PdfSettings { get; init; }

    public TemplateCheckDto? Check { get; init; }

    /// <summary>Standard-Layoutvorlage des Haushalts.</summary>
    public bool IsDefaultLayout { get; init; }
}

public sealed record TemplateUpdateRequest(string Name, string? Description, string? DocumentKind, bool Household)
{
    public Guid? LayoutTemplateId { get; init; }

    /// <summary>Mitgelieferte Vorlage: den übersetzten Namen behalten, statt <see cref="Name"/> zu übernehmen (264).</summary>
    public bool KeepBuiltInName { get; init; }
}

/// <summary>Eine Version einer Vorlage (264); <see cref="Person"/> ist leer, wenn myDocs sie mitgeliefert hat.</summary>
public sealed record TemplateVersionDto(int Number, string FileName, long Size, DateTimeOffset CreatedAt, string? Person);

/// <summary>Inhalt einer Vorlage für den Editor (264): Kapitel bei Markdown, sonst Text.</summary>
public sealed record TemplateContentDto(int Version, string Title, string? Text)
{
    public MyDocs.Shared.Documents.ChapterFrontDto Front { get; init; } = new();

    public IReadOnlyList<MyDocs.Shared.Documents.ChapterDto>? Chapters { get; init; }

    /// <summary>Was beim Lesen der Datei verloren ging (204).</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

public sealed record TemplateHiddenRequest(bool Hidden);

/// <summary>
/// Neues Dokument aus einer Vorlage (184): an einem Eintrag oder ohne im eigenen Posteingang. Absender und Empfänger
/// füllen die Platzhalter (201, 202); fehlt der Empfänger-Eintrag, gelten Name und Anschrift wie eingetippt.
/// </summary>
public sealed record NewDocumentRequest(Guid TemplateId, string Title)
{
    public Guid? ObjectId { get; init; }

    public string? Kind { get; init; }

    public DateOnly? DocumentDate { get; init; }

    public Guid? SenderPersonId { get; init; }

    public Guid? RecipientObjectId { get; init; }

    public string? RecipientName { get; init; }

    public string? RecipientAddress { get; init; }

    public string? Subject { get; init; }
}

/// <summary>Möglicher Empfänger: ein Kontakt; vorgeschlagen, wenn ein Verweisfeld des Eintrags auf ihn zeigt (202).</summary>
public sealed record RecipientDto(Guid ObjectId, string Name, string? Address, bool Suggested);

/// <summary>Fehlercodes; Texte unter <c>TemplateError_{Code}</c>.</summary>
public static class TemplateErrors
{
    public const string NotFound = "not-found";
    public const string Forbidden = "forbidden";
    public const string NoFile = "no-file";
    public const string Macros = "macros";
    public const string UnknownFormat = "unknown-format";
    public const string WrongFormat = "wrong-format";
    public const string NameRequired = "name-required";
    public const string BuiltIn = "built-in";

    /// <summary>Beim Speichern im Editor: Inzwischen gibt es eine neuere Version (264).</summary>
    public const string Changed = "changed";
    public const string NotEditable = "not-editable";
    public const string TitleRequired = "title-required";
    public const string InvalidKind = "invalid-kind";
    public const string InvalidLayout = "invalid-layout";
    public const string InvalidExtension = "invalid-extension";
    public const string FormatInUse = "format-in-use";
    public const string WorkerUnavailable = "worker-unavailable";
}

/// <summary>Platzhalter <c>{{Name}}</c> (201), die myDocs füllt; dazu <c>{{Eintrag.&lt;Feldschlüssel&gt;}}</c>.</summary>
public static class PlaceholderNames
{
    public const string Content = "Inhalt";
    public const string EntryPrefix = "Eintrag.";

    public static IReadOnlyList<string> Known { get; } =
    [
        "Titel", "Untertitel", "Datum", "Autor", "Fassung", "Dokumentnummer", Content, "Betreff",
        "Absender.Name", "Absender.Adresse", "Absender.Zeile", "Empfänger.Name", "Empfänger.Adresse", "Eintrag.Titel",
    ];

    public static bool IsKnown(string name) =>
        Known.Contains(name, StringComparer.OrdinalIgnoreCase) || (name.StartsWith(EntryPrefix, StringComparison.OrdinalIgnoreCase) && name.Length > EntryPrefix.Length);
}

/// <summary>Grundeinstellungen für PDF (Verwaltung, 199): Standard-Layoutvorlage und globale Schalter.</summary>
public sealed record PdfDefaultsDto
{
    /// <summary>Standard-Layoutvorlage; null heißt „myDocs Standard“.</summary>
    public Guid? DefaultLayoutId { get; init; }

    public MyDocs.Shared.Documents.PdfSettingsDto Settings { get; init; } = new();
}

/// <summary>Ergebnis der Prüfung einer Layoutvorlage (203, 223).</summary>
public sealed record TemplateCheckDto
{
    /// <summary>Hinweise: <c>missing-style:caption</c>, <c>font-substituted:Titillium Web</c>, <c>no-content-anchor</c>, <c>header-frame-last</c>, <c>worker-unavailable</c>.</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>Es gibt ein Probe-PDF zum Herunterladen.</summary>
    public string? ProbeHash { get; init; }

    public DateTimeOffset CheckedAt { get; init; }
}
