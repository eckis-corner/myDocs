namespace MyDocs.Shared.Admin;

/// <summary>Arten von Problemen, die Administratoren gemeldet werden (238).</summary>
public static class AdminAlertKinds
{
    public const string Backup = "backup";
    public const string Mail = "mail";
    public const string MailIntake = "mail-intake";
    public const string Processing = "processing";

    public static IReadOnlyList<string> All { get; } = [Backup, Mail, MailIntake, Processing];

    /// <summary>Reiter der Verwaltung, in dem der Administrator nachsieht.</summary>
    public static string Page(string kind) => kind switch
    {
        Backup => "admin?tab=backup",
        Mail => "admin?tab=mail",
        MailIntake => "admin?tab=inbox",
        _ => "admin?tab=processing",
    };
}

/// <summary>Ein bestehendes Problem für das Hinweisband der Administratoren.</summary>
public sealed record AdminAlertDto(string Kind, DateTimeOffset Since, int Count, string? Detail);
