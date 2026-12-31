namespace MyDocs.Shared.Audit;

/// <summary>Aktionen im Audit-Log (35); Texte unter <c>Audit_{Aktion}</c>.</summary>
public static class AuditActions
{
    public const string Login = "login";
    public const string LoginFailed = "login-failed";
    public const string Logout = "logout";
    public const string SetupCompleted = "setup-completed";
    public const string Activated = "activated";
    public const string UserCreated = "user-created";
    public const string UserChanged = "user-changed";
    public const string UserLocked = "user-locked";
    public const string UserUnlocked = "user-unlocked";
    public const string UserReset = "user-reset";
    public const string ObjectCreated = "object-created";
    public const string ObjectChanged = "object-changed";
    public const string ObjectDeleted = "object-deleted";
    public const string ObjectRestored = "object-restored";
    public const string ObjectShared = "object-shared";
    public const string ObjectViewed = "object-viewed";
    public const string DocumentUploaded = "document-uploaded";
    public const string DocumentVersionAdded = "document-version-added";

    /// <summary>Entwurf gespeichert, also überschrieben (310); Details: Nummer und Datei.</summary>
    public const string DocumentSaved = "document-saved";
    public const string DocumentReleased = "document-released";
    public const string DocumentReleaseWithdrawn = "document-release-withdrawn";

    /// <summary>Neue Fassung aus einem freigegebenen Dokument (310) bzw. diese wieder verworfen.</summary>
    public const string DocumentDraftCreated = "document-draft-created";
    public const string DocumentDraftDiscarded = "document-draft-discarded";
    public const string DocumentDownloaded = "document-downloaded";
    public const string DocumentDeleted = "document-deleted";
    public const string DocumentRestored = "document-restored";
    public const string DocumentArchived = "document-archived";
    public const string DocumentUnarchived = "document-unarchived";
    public const string DocumentAssigned = "document-assigned";

    /// <summary>Dokument von einem Eintrag gelöst (229); beim Verschieben zusammen mit „zugeordnet“ am Ziel.</summary>
    public const string DocumentUnassigned = "document-unassigned";
    public const string MailRejected = "mail-rejected";
    public const string DeviceAdded = "device-added";
    public const string DocumentCheckedOut = "document-checked-out";
    public const string DocumentCheckedIn = "document-checked-in";
    public const string DeviceRevoked = "device-revoked";
    public const string AdminView = "admin-view";
    public const string TrashPurged = "trash-purged";

    /// <summary>Alte Versionen ausgedünnt (250); Details: die entfernten Versionsnummern.</summary>
    public const string DocumentVersionsThinned = "document-versions-thinned";
    public const string BackupCreated = "backup-created";
    public const string BackupFailed = "backup-failed";
    public const string MasterKeyShown = "master-key-shown";
    public const string PasskeyAdded = "passkey-added";
    public const string PasskeyRemoved = "passkey-removed";
    public const string ProfilePictureChanged = "profile-picture-changed";
    public const string ProfilePictureRemoved = "profile-picture-removed";

    /// <summary>Eigene Details geändert (245); Titel: neuer Name.</summary>
    public const string ProfileChanged = "profile-changed";

    /// <summary>Eigenes Passwort geändert (246); andere Sitzungen und Geräte sind damit abgemeldet.</summary>
    public const string PasswordChanged = "password-changed";
    public const string TaskCreated = "task-created";
    public const string TaskClosed = "task-closed";
    public const string SettingsChanged = "settings-changed";

    /// <summary>Dokumentart angelegt, geändert, zurückgesetzt oder gelöscht (253); Titel ist ihr Name, Details die Änderung.</summary>
    public const string DocumentKindChanged = "document-kind-changed";

    /// <summary>Regeln für den Posteingang (254) haben ein Dokument geändert; Details: Namen der Regeln.</summary>
    public const string InboxRuleApplied = "inbox-rule-applied";
    public const string MailFailed = "mail-failed";

    /// <summary>Problem an die Administratoren gemeldet bzw. behoben (238); Details: Art.</summary>
    public const string AdminAlert = "admin-alert";
    public const string AdminAlertResolved = "admin-alert-resolved";
    public const string MyLifeConnected = "mylife-connected";
    public const string MyLifeRevoked = "mylife-revoked";
    public const string CalendarCreated = "calendar-created";
    public const string CalendarRevoked = "calendar-revoked";
    public const string MyLifeSynced = "mylife-synced";
    public const string DocumentCreated = "document-created";
    public const string TemplateCreated = "template-created";
    public const string TemplateChanged = "template-changed";
    public const string TemplateDeleted = "template-deleted";
    public const string TemplateRestored = "template-restored";

    /// <summary>Wiedervorlage an einer Datei gesetzt oder geändert (266); Details: Datum. Das Tutorial erkennt daran den Schritt (276).</summary>
    public const string DocumentReminderSet = "document-reminder-set";
}

/// <summary>Ein Eintrag im Audit-Log. Details ohne Inhalte, höchstens Titel.</summary>
public sealed record AuditEntryDto(long Id, DateTimeOffset At, string? ActorName, string Action, Guid? ObjectId, Guid? DocumentId, string? Title, string? Ip, string? Details);

/// <summary>Header, mit dem der Client die Admin-Einsicht einschaltet (31). Ohne die Rolle Administrator wirkungslos.</summary>
public static class AdminViewHeader
{
    public const string Name = "X-MyDocs-Admin-View";
    public const string Value = "1";
}
