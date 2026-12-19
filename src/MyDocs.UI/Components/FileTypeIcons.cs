using MudBlazor;

namespace MyDocs.UI.Components;

/// <summary>
/// Art einer Datei für die Dokumentliste: Symbol und Farbe nach Endung, ersatzweise nach dem Inhaltstyp.
/// Die Farben lehnen sich an die gewohnten an (Word blau, Excel grün, PowerPoint orange, PDF rot).
/// </summary>
public static class FileTypeIcons
{
    public const string Pdf = "pdf";
    public const string Word = "word";
    public const string Excel = "excel";
    public const string PowerPoint = "powerpoint";
    public const string Image = "image";
    public const string Text = "text";
    public const string Other = "other";

    private static readonly Dictionary<string, string> ByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = Pdf,
        [".doc"] = Word, [".docx"] = Word, [".docm"] = Word, [".dot"] = Word, [".dotx"] = Word, [".odt"] = Word, [".rtf"] = Word,
        [".xls"] = Excel, [".xlsx"] = Excel, [".xlsm"] = Excel, [".ods"] = Excel, [".csv"] = Excel,
        [".ppt"] = PowerPoint, [".pptx"] = PowerPoint, [".pptm"] = PowerPoint, [".odp"] = PowerPoint,
        [".jpg"] = Image, [".jpeg"] = Image, [".png"] = Image, [".tif"] = Image, [".tiff"] = Image, [".gif"] = Image,
        [".webp"] = Image, [".heic"] = Image,
        [".txt"] = Text, [".md"] = Text, [".yml"] = Text, [".yaml"] = Text, [".json"] = Text, [".conf"] = Text, [".cfg"] = Text,
        [".ini"] = Text, [".toml"] = Text, [".sh"] = Text, [".log"] = Text,
    };

    public static string KindOf(string fileName, string? contentType)
    {
        if (ByExtension.TryGetValue(Path.GetExtension(fileName), out var kind))
        {
            return kind;
        }

        return contentType switch
        {
            "application/pdf" => Pdf,
            { } type when type.StartsWith("image/", StringComparison.OrdinalIgnoreCase) => Image,
            { } type when type.StartsWith("text/", StringComparison.OrdinalIgnoreCase) => Text,
            _ => Other,
        };
    }

    public static string Icon(string kind) => kind switch
    {
        Pdf => Icons.Custom.FileFormats.FilePdf,
        Word => Icons.Custom.FileFormats.FileWord,
        Excel => Icons.Custom.FileFormats.FileExcel,
        PowerPoint => Icons.Material.Outlined.Slideshow,
        Image => Icons.Custom.FileFormats.FileImage,
        Text => Icons.Custom.FileFormats.FileDocument,
        _ => Icons.Material.Outlined.InsertDriveFile,
    };

    /// <summary>Farbe als CSS-Wert; <c>null</c> für die gedämpfte Standardfarbe.</summary>
    public static string? Color(string kind) => kind switch
    {
        Pdf => "#d93025",
        Word => "#2b579a",
        Excel => "#217346",
        PowerPoint => "#d24726",
        _ => null,
    };
}
