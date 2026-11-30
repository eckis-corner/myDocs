namespace MyDocs.Shared.Admin;

/// <summary>Arten von Problemen, die Administratoren gemeldet werden (238).</summary>
public static class AdminAlertKinds
{
    public const string Backup = "backup";
    public const string Mail = "mail";
    public const string MailIntake = "mail-intake";
    public const string Processing = "processing";

    public static IReadOnlyList<string> All { get; } = [Backup, Mail, MailIntake, Processing];

    /// <summary>Seite, auf der der Administrator nachsieht.</summary>
    public static string Page(string kind) => kind == Backup ? "admin/backup" : "admin/settings";
}

/// <summary>Ein bestehendes Problem für das Hinweisband der Administratoren.</summary>
public sealed record AdminAlertDto(string Kind, DateTimeOffset Since, int Count, string? Detail);
