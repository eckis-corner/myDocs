namespace MyDocs.Server.Data;

/// <summary>
/// Arbeitsstand eines Kapiteldokuments (192) oder einer Textdatei (dort ein einziges Kapitel): entsteht beim Bearbeiten und
/// wird verzögert im Hintergrund gesichert (312). „Speichern“ schreibt ihn in den Entwurf und verwirft ihn.
/// </summary>
public sealed class DocumentDraft
{
    public Guid DocumentId { get; set; }

    /// <summary>Version, aus der der Arbeitsstand entstand.</summary>
    public int BaseVersion { get; set; }

    /// <summary>Stand des Entwurfs (<see cref="DocumentVersion.Revision"/>), aus dem der Arbeitsstand entstand.</summary>
    public int BaseRevision { get; set; }

    public string Title { get; set; } = string.Empty;

    /// <summary>Vorspann (<see cref="MyDocs.Shared.Documents.ChapterFrontDto"/>) als JSON.</summary>
    public string Front { get; set; } = "{}";

    /// <summary>Geändert gegenüber der letzten Fassung seit; null ohne Änderungen.</summary>
    public DateTimeOffset? ChangedSince { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public Guid UpdatedBy { get; set; }
}

/// <summary>Ein Kapitel des Arbeitsstands (191).</summary>
public sealed class DocumentChapter
{
    public Guid Id { get; set; }

    public Guid DocumentId { get; set; }

    public int SortOrder { get; set; }

    public string Key { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public int Level { get; set; } = 1;

    public string Body { get; set; } = string.Empty;
}

/// <summary>Bild im Editor (194): verschlüsselter Blob wie jede Datei, verwiesen als <c>anlage:{Id}</c>.</summary>
public sealed class DocumentAttachment
{
    public Guid Id { get; set; }

    public Guid DocumentId { get; set; }

    public string BlobHash { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string ContentType { get; set; } = "image/png";

    public long Size { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid CreatedBy { get; set; }
}
