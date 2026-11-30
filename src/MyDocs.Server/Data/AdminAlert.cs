namespace MyDocs.Server.Data;

/// <summary>
/// Ein bestehendes Problem, das Administratoren gemeldet wurde (238): je Art höchstens eine Zeile. Sie verschwindet,
/// sobald das Problem behoben ist; so meldet sich dieselbe Art nicht mehrfach.
/// </summary>
public sealed class AdminAlert
{
    /// <summary><see cref="MyDocs.Shared.Admin.AdminAlertKinds"/>.</summary>
    public string Kind { get; set; } = string.Empty;

    public DateTimeOffset Since { get; set; }

    /// <summary>Zahl der Fehler bzw. betroffenen Dateien und Mails; wächst sie, gibt es Neues.</summary>
    public int Count { get; set; }

    /// <summary>Letzte Fehlermeldung, ohne Inhalte, Dateinamen oder Empfänger.</summary>
    public string? Detail { get; set; }

    public DateTimeOffset NotifiedAt { get; set; }

    public int NotifiedCount { get; set; }
}
