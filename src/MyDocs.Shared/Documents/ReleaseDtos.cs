namespace MyDocs.Shared.Documents;

/// <summary>Status einer Fassung (310); Texte unter <c>ReleaseState_{Schlüssel}</c>. Scans, PDFs und Bilder haben keinen.</summary>
public static class ReleaseStates
{
    public const string Draft = "draft";
    public const string Released = "released";
}

/// <summary>
/// Freigabe (310): Markdown-, Text- und Office-Dokumente sind Entwurf oder freigegeben. Im Entwurf überschreibt Speichern
/// den Stand; aus einem freigegebenen Dokument entsteht eine neue Fassung.
/// </summary>
public static class ReleaseRules
{
    public const int MaxNoteLength = 500;

    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        // Markdown und Text, auch Konfigurationen (305)
        ".md", ".txt", ".csv", ".yml", ".yaml", ".json", ".conf", ".cfg", ".ini", ".toml", ".sh", ".log",
        // Word, Excel, PowerPoint
        ".doc", ".docx", ".docm", ".dot", ".dotx", ".rtf", ".xls", ".xlsx", ".xlsm", ".xltx", ".ppt", ".pptx", ".pptm",
        // LibreOffice und Apple
        ".odt", ".ods", ".odp", ".pages", ".numbers", ".key",
    };

    /// <summary>Hat eine Datei mit diesem Namen einen Status?</summary>
    public static bool Applies(string? fileName) => Extensions.Contains(Path.GetExtension(fileName ?? string.Empty));

    public static string? StateOf(string? fileName, bool isDraft) => !Applies(fileName) ? null : isDraft ? ReleaseStates.Draft : ReleaseStates.Released;
}

/// <summary>Freigeben mit freiwilliger Änderungsnotiz für Historie und Änderungsverzeichnis (200, 310).</summary>
public sealed record ReleaseRequest(string? Note);
