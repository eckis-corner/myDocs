using System.Text.RegularExpressions;

namespace MyDocs.Shared.Templates;

/// <summary>Gruppen im Formatkatalog (186); Texte unter <c>FormatGroup_{Schlüssel}</c>.</summary>
public static class FormatGroups
{
    public const string Microsoft = "microsoft";
    public const string LibreOffice = "libreoffice";
    public const string Apple = "apple";
    public const string Text = "text";
    public const string Custom = "custom";
}

/// <summary>Wie ein Format bearbeitet wird (185): Kapitel-Editor, Texteditor oder Check-out im Desktop-Client.</summary>
public static class EditModes
{
    public const string Chapters = "chapters";
    public const string Text = "text";
    public const string Checkout = "checkout";
}

/// <summary>Ein Format, in dem man Dokumente neu anlegen kann. <see cref="TemplateExtensions"/> sind die Endungen passender Vorlagen.</summary>
public sealed record FileFormat(string Extension, string Group, string EditMode, string ContentType, bool DefaultVisible, IReadOnlyList<string> TemplateExtensions)
{
    /// <summary>Name eigener Formate; eingebaute haben Texte unter <c>Format_{Endung}</c>.</summary>
    public string? Name { get; init; }

    public bool IsCustom { get; init; }
}

/// <summary>
/// Formatkatalog (186): Grundbestand im Code, Sichtbarkeit und eigene Formate unter Verwaltung → Einstellungen →
/// Formate. LibreOffice- und Apple-Formate sind anfangs ausgeblendet.
/// </summary>
public static partial class FileFormats
{
    /// <summary>Dateiname aus dem Titel: ohne Zeichen, die Windows, macOS oder Linux nicht mögen.</summary>
    public static string SafeFileName(string title)
    {
        var clean = new string([.. title.Where(c => !char.IsControl(c) && c is not ('\\' or '/' or ':' or '*' or '?' or '"' or '<' or '>' or '|'))]).Trim().TrimEnd('.');
        return string.IsNullOrWhiteSpace(clean) ? "Dokument" : clean[..Math.Min(clean.Length, 120)];
    }

    public static IReadOnlyList<FileFormat> BuiltIn { get; } =
    [
        new("docx", FormatGroups.Microsoft, EditModes.Checkout, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", true, ["docx", "dotx"]),
        new("xlsx", FormatGroups.Microsoft, EditModes.Checkout, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", true, ["xlsx", "xltx"]),
        new("pptx", FormatGroups.Microsoft, EditModes.Checkout, "application/vnd.openxmlformats-officedocument.presentationml.presentation", true, ["pptx", "potx"]),
        new("odt", FormatGroups.LibreOffice, EditModes.Checkout, "application/vnd.oasis.opendocument.text", false, ["odt", "ott"]),
        new("ods", FormatGroups.LibreOffice, EditModes.Checkout, "application/vnd.oasis.opendocument.spreadsheet", false, ["ods", "ots"]),
        new("odp", FormatGroups.LibreOffice, EditModes.Checkout, "application/vnd.oasis.opendocument.presentation", false, ["odp", "otp"]),
        new("pages", FormatGroups.Apple, EditModes.Checkout, "application/vnd.apple.pages", false, ["pages"]),
        new("numbers", FormatGroups.Apple, EditModes.Checkout, "application/vnd.apple.numbers", false, ["numbers"]),
        new("key", FormatGroups.Apple, EditModes.Checkout, "application/vnd.apple.keynote", false, ["key"]),
        new("md", FormatGroups.Text, EditModes.Chapters, "text/markdown", true, ["md"]),
        new("txt", FormatGroups.Text, EditModes.Text, "text/plain", true, ["txt"]),
    ];

    /// <summary>Vorlagen mit Makros sind nicht erlaubt (189).</summary>
    public static IReadOnlySet<string> MacroExtensions { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "docm", "dotm", "xlsm", "xltm", "pptm", "potm",
    };

    [GeneratedRegex("^[a-z0-9]{1,10}$")]
    private static partial Regex ExtensionPattern();

    public static bool IsValidExtension(string? extension) => extension is not null && ExtensionPattern().IsMatch(extension);

    /// <summary>Endung ohne Punkt, klein.</summary>
    public static string ExtensionOf(string fileName) => Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();

    /// <summary>Alle Formate: Grundbestand und eigene, mit der Sichtbarkeit aus den Einstellungen.</summary>
    public static IReadOnlyList<FileFormat> All(FormatSettingsDto? settings) =>
        [.. BuiltIn, .. (settings?.Custom ?? []).Where(c => BuiltIn.All(b => b.Extension != c.Extension)).Select(c =>
            new FileFormat(c.Extension, FormatGroups.Custom, EditModes.Checkout, string.IsNullOrWhiteSpace(c.ContentType) ? "application/octet-stream" : c.ContentType, true, [c.Extension])
            { Name = c.Name, IsCustom = true })];

    public static FileFormat? Find(string? extension, FormatSettingsDto? settings = null) =>
        All(settings).FirstOrDefault(f => string.Equals(f.Extension, extension, StringComparison.OrdinalIgnoreCase));

    /// <summary>Format, zu dem eine Vorlagendatei passt (<c>.dotx</c> → docx), oder null.</summary>
    public static FileFormat? ForTemplate(string fileName, FormatSettingsDto? settings = null)
    {
        var extension = ExtensionOf(fileName);
        return All(settings).FirstOrDefault(f => f.TemplateExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase));
    }

    public static bool IsVisible(FileFormat format, FormatSettingsDto? settings) =>
        settings?.Visible.TryGetValue(format.Extension, out var visible) == true ? visible : format.DefaultVisible;
}

/// <summary>Einstellungen zum Formatkatalog: Sichtbarkeit je Endung (fehlt sie, gilt der Grundwert) und eigene Formate.</summary>
public sealed record FormatSettingsDto
{
    public Dictionary<string, bool> Visible { get; init; } = [];

    public List<CustomFormatDto> Custom { get; init; } = [];
}

public sealed record CustomFormatDto(string Extension, string Name, string? ContentType);

/// <summary>Ein Format für die Auswahl „Neues Dokument“ und die Verwaltung.</summary>
public sealed record FormatDto(string Extension, string? Name, string Group, string EditMode, bool Visible, bool Custom, int Templates);
