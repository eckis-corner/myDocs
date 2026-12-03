namespace MyDocs.Shared.Documents;

/// <summary>Ein Kapitel (191): Kennung, Titel, Ebene 1–4 und Text in Markdown. Die Nummer wird berechnet.</summary>
public sealed record ChapterDto(string Key, string Title, int Level, string Body);

/// <summary>Eintrag im Änderungsverzeichnis (200): aus den Fassungen.</summary>
public sealed record ChangeLogEntryDto(int Number, DateOnly Date, string Person, string? Note);

/// <summary>
/// Ein verlinktes Dokument für „Mitgeltende Dokumente“ (196), beim Speichern der Fassung festgehalten. <see cref="Guid.Empty"/>
/// bei einem Link per Nummer auf ein Dokument, das die speichernde Person nicht sieht.
/// </summary>
public sealed record RelatedDocumentDto(Guid Id, string Title, DateOnly? Date)
{
    /// <summary>Dokumentnummer (234) wie <c>D-000123</c>; fehlt in Fassungen von davor.</summary>
    public string? Number { get; init; }
}

/// <summary>Angaben für Briefe (199 Brief-Modus, 201, 202).</summary>
public sealed record LetterDto
{
    public string? SenderName { get; init; }

    public string? SenderAddress { get; init; }

    public string? RecipientName { get; init; }

    public string? RecipientAddress { get; init; }

    public string? Subject { get; init; }
}

/// <summary>
/// PDF-Einstellungen (199). Jede Stufe – global, Layoutvorlage, Dokument – setzt nur, was sie ändert; null heißt
/// „wie übergeordnet“.
/// </summary>
public sealed record PdfSettingsDto
{
    public bool? ChapterOnNewPage { get; init; }

    /// <summary>Größte einstellbare Tiefe des Inhaltsverzeichnisses.</summary>
    public const int MaxTocDepth = 5;

    /// <summary>Tiefe des Inhaltsverzeichnisses 1–<see cref="MaxTocDepth"/>; 0 heißt kein Verzeichnis.</summary>
    public int? TocDepth { get; init; }

    public bool? Numbering { get; init; }

    public bool? Cover { get; init; }

    public bool? RelatedDocuments { get; init; }

    public bool? HideEmptyRelated { get; init; }

    public bool? ChangeLog { get; init; }

    public bool? BandedTables { get; init; }

    public bool? HideEmptyChapters { get; init; }

    public bool? DraftWatermark { get; init; }

    public bool? LetterMode { get; init; }

    /// <summary>Darüber legen: was <paramref name="over"/> setzt, gilt.</summary>
    public PdfSettingsDto With(PdfSettingsDto? over) => over is null ? this : new()
    {
        ChapterOnNewPage = over.ChapterOnNewPage ?? ChapterOnNewPage,
        TocDepth = over.TocDepth ?? TocDepth,
        Numbering = over.Numbering ?? Numbering,
        Cover = over.Cover ?? Cover,
        RelatedDocuments = over.RelatedDocuments ?? RelatedDocuments,
        HideEmptyRelated = over.HideEmptyRelated ?? HideEmptyRelated,
        ChangeLog = over.ChangeLog ?? ChangeLog,
        BandedTables = over.BandedTables ?? BandedTables,
        HideEmptyChapters = over.HideEmptyChapters ?? HideEmptyChapters,
        DraftWatermark = over.DraftWatermark ?? DraftWatermark,
        LetterMode = over.LetterMode ?? LetterMode,
    };

    public bool IsEmpty => this == new PdfSettingsDto();

    /// <summary>Grundwerte, wenn niemand etwas setzt.</summary>
    public static PdfSettingsDto Defaults { get; } = new()
    {
        ChapterOnNewPage = true,
        TocDepth = 3,
        Numbering = true,
        Cover = true,
        RelatedDocuments = true,
        HideEmptyRelated = true,
        ChangeLog = true,
        BandedTables = true,
        HideEmptyChapters = false,
        DraftWatermark = true,
        LetterMode = false,
    };
}

/// <summary>Was außer den Kapiteln im Vorspann einer Fassung steht (192).</summary>
public sealed record ChapterFrontDto
{
    public string? Subtitle { get; init; }

    /// <summary>Layoutvorlage für das PDF; null heißt die Standard-Layoutvorlage (187).</summary>
    public Guid? LayoutTemplateId { get; init; }

    /// <summary>Version der Layoutvorlage, mit der die Fassung gespeichert wurde (189).</summary>
    public int? LayoutVersion { get; init; }

    public PdfSettingsDto? Settings { get; init; }

    public LetterDto? Letter { get; init; }

    public IReadOnlyList<RelatedDocumentDto> Related { get; init; } = [];

    public IReadOnlyList<ChangeLogEntryDto> History { get; init; } = [];
}

/// <summary>Arbeitsstand oder letzte Fassung eines Kapiteldokuments für den Editor.</summary>
public sealed record ChapterDocumentDto(Guid DocumentId, string Title, ChapterFrontDto Front, IReadOnlyList<ChapterDto> Chapters, int BaseVersion)
{
    /// <summary>Der Aufrufer hält die Sperre und bearbeitet den Arbeitsstand.</summary>
    public bool Editing { get; init; }

    /// <summary>Ungespeicherte Änderungen seit (192); null, wenn der Arbeitsstand der letzten Fassung entspricht.</summary>
    public DateTimeOffset? ChangedSince { get; init; }

    public IReadOnlyList<AttachmentDto> Attachments { get; init; } = [];

    /// <summary>Was beim Lesen der Datei verloren ging (204): relative Bilder, HTML, Trennlinien …</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

/// <summary>Arbeitsstand speichern (automatisch, verzögert).</summary>
public sealed record ChapterSaveRequest(string Title, ChapterFrontDto Front, IReadOnlyList<ChapterDto> Chapters);

/// <summary>Fassung speichern mit Änderungsnotiz (192, 200).</summary>
public sealed record ChapterCommitRequest(string? Note);

/// <summary>Erzeugtes Entwurfs-PDF (199), abrufbar unter <c>api/documents/{id}/chapters/preview/{Token}</c>.</summary>
public sealed record DraftPreviewDto(Guid Token);

/// <summary>Bild im Editor (194): Anlage des Dokuments.</summary>
public sealed record AttachmentDto(Guid Id, string Name, int Width, int Height);

/// <summary>Textdatei im Texteditor (205).</summary>
public sealed record TextDocumentDto(Guid DocumentId, string Title, string Text, int Version, bool Editing);

public sealed record TextSaveRequest(string Text, int BaseVersion);

public static class ChapterRules
{
    public const int MaxChapters = 500;
    public const int MaxBodyLength = 200_000;
    public const int MaxImageBytes = 5 * 1024 * 1024;
    public const int MaxTextLength = 2_000_000;
}

/// <summary>Fehlercodes rund um Kapitel- und Textdokumente; Texte unter <c>ChapterError_{Code}</c>.</summary>
public static class ChapterErrors
{
    public const string NotChapterDocument = "not-chapter-document";
    public const string NotLocked = "not-locked";
    public const string Locked = "locked";
    public const string InvalidStructure = "invalid-structure";
    public const string InvalidKey = "invalid-key";
    public const string DuplicateKey = "duplicate-key";
    public const string TitleRequired = "title-required";
    public const string TooLong = "too-long";
    public const string InvalidImage = "invalid-image";
    public const string NoDraft = "no-draft";
    public const string Conflict = "conflict";
}
