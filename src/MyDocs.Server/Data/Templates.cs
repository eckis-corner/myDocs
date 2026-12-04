namespace MyDocs.Server.Data;

/// <summary>
/// Vorlage (187): Datei-, Kapitel- oder Layoutvorlage. Gehört dem Haushalt (<see cref="OwnerPersonId"/> leer) oder
/// einer Person (privat, 188). Mitgelieferte Vorlagen (190) tragen <see cref="BuiltInKey"/>; sie lassen sich
/// ändern und zurücksetzen, aber nicht löschen (264).
/// </summary>
public sealed class DocTemplate
{
    public Guid Id { get; set; }

    /// <summary><see cref="MyDocs.Shared.Templates.TemplateKinds"/>.</summary>
    public string Kind { get; set; } = MyDocs.Shared.Templates.TemplateKinds.File;

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>Endung des Formats, das daraus entsteht (docx, xlsx, md …).</summary>
    public string Format { get; set; } = string.Empty;

    /// <summary>Dokumentart, die die Vorlage beim Anlegen setzt (187).</summary>
    public string? DocumentKind { get; set; }

    /// <summary>Privat für diese Person; leer heißt Haushalt.</summary>
    public Guid? OwnerPersonId { get; set; }

    public string? BuiltInKey { get; set; }

    /// <summary>Stand der mitgelieferten Datei; ist der Code neuer, kommt eine neue Version dazu, außer jemand hat den Inhalt geändert (264).</summary>
    public int BuiltInRevision { get; set; }

    /// <summary>Mitgelieferte Vorlage mit eigenem Namen (264); sonst gilt der übersetzte.</summary>
    public bool Renamed { get; set; }

    /// <summary>Mitgelieferte Vorlage mit eigenen Angaben (264): neue Revisionen lassen sie stehen.</summary>
    public bool Customized { get; set; }

    /// <summary>Ausgeblendet: erscheint nicht bei „Neues Dokument“.</summary>
    public bool Hidden { get; set; }

    /// <summary>Kapitelvorlagen: Layoutvorlage für das PDF (187).</summary>
    public Guid? LayoutTemplateId { get; set; }

    /// <summary>PDF-Einstellungen der Vorlage als JSON (199); leer heißt „wie übergeordnet“.</summary>
    public string? PdfSettings { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid CreatedBy { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public bool IsDeleted { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }
}

/// <summary>Unveränderliche Version einer Vorlage (189); der Inhalt ist ein verschlüsselter Blob wie bei Dokumenten.</summary>
public sealed class DocTemplateVersion
{
    public Guid Id { get; set; }

    public Guid TemplateId { get; set; }

    public int Number { get; set; }

    public string BlobHash { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public long Size { get; set; }

    /// <summary>Platzhalter in der Datei (201), beim Hochladen gelesen.</summary>
    public List<string> Placeholders { get; set; } = [];

    /// <summary>Ergebnis der Prüfung einer Layoutvorlage als JSON (203, 223).</summary>
    public string? Check { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Leer bei Versionen, die myDocs mitliefert.</summary>
    public Guid CreatedBy { get; set; }
}
