using System.Diagnostics;

namespace MyDocs.Desktop.Core;

/// <summary>Öffnet Dateien und Adressen mit der Standard-App des Systems.</summary>
public static class SystemShell
{
    public static void Open(string pathOrUrl)
    {
        var start = OperatingSystem.IsMacOS() ? new ProcessStartInfo("open") : OperatingSystem.IsLinux() ? new ProcessStartInfo("xdg-open") : new ProcessStartInfo(pathOrUrl) { UseShellExecute = true };
        if (!OperatingSystem.IsWindows())
        {
            start.ArgumentList.Add(pathOrUrl);
            start.UseShellExecute = false;
        }

        using var _ = Process.Start(start);
    }

    /// <summary>Zeigt eine Datei im Finder oder Explorer markiert; unter Linux den Ordner.</summary>
    public static void Reveal(string path)
    {
        if (OperatingSystem.IsMacOS())
        {
            using var finder = Process.Start(new ProcessStartInfo("open") { ArgumentList = { "-R", path } });
        }
        else if (OperatingSystem.IsWindows())
        {
            // Explorer liest „/select,“ und den Pfad in Anführungszeichen nur als eine Zeile.
            using var explorer = Process.Start(new ProcessStartInfo("explorer.exe") { Arguments = $"/select,\"{path}\"" });
        }
        else
        {
            Open(Path.GetDirectoryName(path)!);
        }
    }

    /// <summary>Name des Geräts für die Liste in der Web-App.</summary>
    public static string DeviceName()
    {
        var system = OperatingSystem.IsWindows() ? "Windows" : OperatingSystem.IsMacOS() ? "macOS" : "Linux";
        return $"{Environment.MachineName} ({system})";
    }
}
