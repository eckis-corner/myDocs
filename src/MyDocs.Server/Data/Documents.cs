namespace MyDocs.Server.Data;

/// <summary>Verschlüsselte Datei im Volume (22); mehrere Versionen mit gleichem Inhalt teilen sich einen Blob.</summary>
public sealed class Blob
{
    /// <summary>HMAC-SHA-256 des Klartexts, hex; zugleich der Dateiname.</summary>
    public string Hash { get; set; } = string.Empty;

    /// <summary>Dateischlüssel, verpackt mit dem Server-Hauptschlüssel.</summary>
    public byte[] WrappedKey { get; set; } = [];

    public long Size { get; set; }

    public int RefCount { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Dokument mit Versionen (27), zugeordnet zu einem oder mehreren Objekten (21).</summary>
public sealed class Document
{
    public Guid Id { get; set; }

    /// <summary>Dokumentnummer (234) aus der Sequenz <c>document_numbers</c>, von der Datenbank vergeben.</summary>
    public long Number { get; set; }

    public string Title { get; set; } = string.Empty;

    public DateOnly? DocumentDate { get; set; }

    public string? Note { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid CreatedBy { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public bool IsDeleted { get; set; }

    /// <summary>Suchtext (25), beim Speichern berechnet; null heißt: beim nächsten Start neu berechnen.</summary>
    public string? SearchText { get; set; }

    /// <summary>Volltextindex aus <see cref="SearchText"/> (PostgreSQL, Konfiguration <c>german</c>), von der Datenbank berechnet.</summary>
    public NpgsqlTypes.NpgsqlTsVector? SearchVector { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }

    /// <summary>Erkannter Text der aktuellen Version (OCR bzw. Textebene, M3); null, solange nichts erkannt ist.</summary>
    public string? ContentText { get; set; }

    /// <summary>Dokumentart (<see cref="MyDocs.Shared.Documents.DocumentKinds"/>), etwa Rechnung oder Bescheid.</summary>
    public string? Kind { get; set; }

    /// <summary>Liegt im Posteingang (20): noch keinem Eintrag zugeordnet.</summary>
    public bool InInbox { get; set; }

    /// <summary>Wessen Posteingang: eine Person (privat) oder null für den Haushalt.</summary>
    public Guid? InboxPersonId { get; set; }

    /// <summary>Eingangskanal (<see cref="MyDocs.Shared.Documents.DocumentSources"/>).</summary>
    public string Source { get; set; } = MyDocs.Shared.Documents.DocumentSources.Upload;

    /// <summary>Herkunft in Worten, etwa Absender und Betreff einer Mail; ohne Inhalt.</summary>
    public string? SourceDetail { get; set; }

    /// <summary>Office-Datei mit Makros (49): markiert, nicht entfernt.</summary>
    public bool HasMacros { get; set; }

    /// <summary>Ausgecheckt von (17, 156); gilt bis <see cref="LockExpiresAt"/>.</summary>
    public Guid? LockedBy { get; set; }

    public DateTimeOffset? LockedAt { get; set; }

    public DateTimeOffset? LockExpiresAt { get; set; }

    /// <summary>„PDF mit aktueller Vorlage neu erzeugen“ (189): die Ausgabe nimmt die neueste Version der Layoutvorlage statt der gemerkten.</summary>
    public bool RenderCurrentLayout { get; set; }

    /// <summary>Art der Sperre: Check-out im Desktop-Client oder Editor (193); <see cref="MyDocs.Shared.Documents.LockKinds"/>.</summary>
    public string? LockKind { get; set; }

    /// <summary>Aufbewahrung von Hand (174): bis zu diesem Tag, <see cref="DateOnly.MaxValue"/> dauerhaft; null heißt nach der Regel der Dokumentart.</summary>
    public DateOnly? RetainUntil { get; set; }

    /// <summary>Geht als feste Kopie der aktuellen Version mit nach myLife (58).</summary>
    public bool ToMyLife { get; set; }

    /// <summary>Steuerjahr (180); gesetzt heißt steuerlich relevant. Die Seite „Steuern“ listet danach.</summary>
    public int? TaxYear { get; set; }

    /// <summary>Steuerkategorie (<see cref="MyDocs.Shared.Documents.TaxCategories"/>), nur mit Steuerjahr.</summary>
    public string? TaxCategory { get; set; }

    /// <summary>Vorschlag (207) aus Titel, Dateinamen und erkanntem Text, mit dem Suchtext berechnet; null ohne Vorschlag.</summary>
    public int? SuggestedTaxYear { get; set; }

    public string? SuggestedTaxCategory { get; set; }

    /// <summary>Stichwort des Vorschlags, etwa „Lohnsteuerbescheinigung“, oder der Name der Posteingangsregel (255).</summary>
    public string? SuggestedTaxHint { get; set; }

    /// <summary>Der Vorschlag stammt aus einer Posteingangsregel (255), nicht aus den Stichwörtern.</summary>
    public bool SuggestedTaxByRule { get; set; }

    /// <summary>Jemand hat den Vorschlag abgelehnt; er kommt nicht wieder.</summary>
    public bool TaxSuggestionDismissed { get; set; }

    /// <summary>Von einer Posteingangsregel automatisch zugeordnet (258); null, wenn von Hand.</summary>
    public DateTimeOffset? AutoAssignedAt { get; set; }

    /// <summary>Namen der Regeln, die zugeordnet haben.</summary>
    public string? AutoAssignedRule { get; set; }

    /// <summary>Wessen Posteingang es vor dem automatischen Zuordnen war (null: Haushalt); dorthin geht es zurück.</summary>
    public Guid? AutoAssignedFrom { get; set; }

    /// <summary>Aus der automatischen Zuordnung zurückgeholt (258): erst nach einer erneuten Analyse von Hand wieder automatisch.</summary>
    public bool AutoAssignBlocked { get; set; }

    /// <summary>Erneute Analyse verlangt (258), wartet auf die Texterkennung.</summary>
    public bool AnalysisPending { get; set; }

    /// <summary>Von Hand ins Archiv gelegt (259); unabhängig davon archiviert, wenn alle Einträge nicht mehr laufen.</summary>
    public DateTimeOffset? ArchivedAt { get; set; }

    /// <summary>Wiedervorlage (266): nächster geplanter Termin; bleibt stehen, bis sein Vorgang erledigt oder verworfen ist.</summary>
    public DateOnly? ReminderOn { get; set; }

    /// <summary>Alle so viele Monate wieder (267); null: einmalig.</summary>
    public int? ReminderMonths { get; set; }

    /// <summary>Erster Termin der Reihe; von ihm aus zählt das Intervall, damit der 31. nicht zum 28. wird.</summary>
    public DateOnly? ReminderStart { get; set; }

    /// <summary>Wer den Vorgang bekommt; null: niemand Bestimmtes.</summary>
    public Guid? ReminderPersonId { get; set; }

    /// <summary>Hinweis, zugleich Titel des Vorgangs.</summary>
    public string? ReminderNote { get; set; }
}

/// <summary>Übernommene Mail (148), damit sie nach einem Abbruch nicht zweimal in den Posteingang kommt.</summary>
public sealed class ProcessedMail
{
    /// <summary>SHA-256 der Message-ID (hex), ohne die Kennung selbst.</summary>
    public string Hash { get; set; } = string.Empty;

    public DateTimeOffset At { get; set; }
}

/// <summary>Fassung eines Dokuments. Als Entwurf (310) überschreibt Speichern ihren Inhalt, danach ist sie unveränderlich.</summary>
public sealed class DocumentVersion
{
    public Guid Id { get; set; }

    public Guid DocumentId { get; set; }

    public int Number { get; set; }

    public string BlobHash { get; set; } = string.Empty;

    /// <summary>Interner Name nach dem Format des Administrators (299), samt Endung.</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>Name beim Hochladen; null, wenn die Version in myDocs entstanden ist. Für Suche, Regeln und Duplikate (300).</summary>
    public string? OriginalName { get; set; }

    public string ContentType { get; set; } = "application/octet-stream";

    public long Size { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid CreatedBy { get; set; }

    /// <summary>Änderungsnotiz der Fassung (200), seit 310 beim Freigeben.</summary>
    public string? Note { get; set; }

    /// <summary>
    /// Noch nicht freigegeben (310). Nur bei Dateien, für die <see cref="MyDocs.Shared.Documents.ReleaseRules.Applies"/>
    /// gilt; alles von vor der Freigabe ist freigegeben.
    /// </summary>
    public bool IsDraft { get; set; }

    /// <summary>Zählt jedes Überschreiben des Entwurfs; so fällt auf, wenn inzwischen jemand anderes gespeichert hat.</summary>
    public int Revision { get; set; }

    public DateTimeOffset? ReleasedAt { get; set; }

    public Guid? ReleasedBy { get; set; }
}

/// <summary>Zuordnung Dokument ↔ Objekt (n:m, 21).</summary>
public sealed class DocumentObject
{
    public Guid DocumentId { get; set; }

    public Guid ObjectId { get; set; }
}

/// <summary>
/// Bearbeiten über WebDAV (252): ein zufälliger Schlüssel in der Adresse, nur als SHA-256 gespeichert, für ein Dokument
/// und eine Person. Gilt 24 Stunden ab der letzten Anfrage; Aufheben der Sperre beendet ihn.
/// </summary>
public sealed class WebDavSession
{
    /// <summary>Zugleich das Sperr-Token für WebDAV (<c>opaquelocktoken:…</c>).</summary>
    public Guid Id { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    /// <summary>Das Dokument, oder <see cref="TemplateId"/> bei einer Vorlage (264).</summary>
    public Guid? DocumentId { get; set; }

    public Guid? TemplateId { get; set; }

    public Guid UserId { get; set; }

    /// <summary>Name in der Adresse; bleibt, auch wenn das Dokument inzwischen anders heißt. Null bei Vorlagen.</summary>
    public string? FileName { get; set; }

    /// <summary>Version, auf der die Bearbeitung aufbaut; jede Speicherung hebt sie.</summary>
    public int Version { get; set; }

    /// <summary>Stand des Entwurfs (<see cref="DocumentVersion.Revision"/>), auf dem die Bearbeitung aufbaut.</summary>
    public int Revision { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }
}
