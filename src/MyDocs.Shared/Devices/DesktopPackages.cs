namespace MyDocs.Shared.Devices;

/// <summary>Ein Installationspaket des Desktop-Clients, das der Server zum Herunterladen anbietet.</summary>
/// <param name="File">Dateiname wie im GitHub-Release, etwa <c>myDocs-win-x64-Setup.exe</c>.</param>
/// <param name="Bytes">Größe der Datei.</param>
public sealed record DesktopPackageDto(string File, long Bytes);

/// <summary>Die Installer je System, wie tools/package-desktop.sh sie ins Release legt und tools/update.sh sie holt.</summary>
public static class DesktopPackages
{
    public static readonly IReadOnlyList<string> Files =
    [
        "myDocs-win-x64-Setup.exe",
        "myDocs-osx-arm64-Setup.pkg",
        "myDocs-osx-x64-Setup.pkg",
        "myDocs-linux-x64.AppImage",
    ];
}
