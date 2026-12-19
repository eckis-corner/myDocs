using System.Runtime.InteropServices;

namespace MyDocs.Desktop.Core;

/// <summary>
/// Ablage heruntergeladener Dateien wie im Browser (298): der Downloads-Ordner des Systems. Vorhandene Dateien werden
/// nie überschrieben; die neue heißt dann „Name (2).pdf“.
/// </summary>
public static class DownloadFolder
{
    private static readonly Guid WindowsDownloads = new("374DE290-123F-4565-9164-39C4925E467B");

    /// <summary>Downloads-Ordner des Systems; er kann verschoben sein (Windows) oder anders heißen (Linux).</summary>
    public static string Locate()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsWindows() && SHGetKnownFolderPath(WindowsDownloads, 0, IntPtr.Zero, out var known) == 0 && known is { Length: > 0 })
        {
            return known;
        }

        if (OperatingSystem.IsLinux())
        {
            var config = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } set ? set : Path.Combine(home, ".config");
            var file = Path.Combine(config, "user-dirs.dirs");
            if (File.Exists(file) && FromUserDirs(File.ReadLines(file), home) is { } folder)
            {
                return folder;
            }
        }

        return Path.Combine(home, "Downloads");
    }

    /// <summary>Liest <c>XDG_DOWNLOAD_DIR="$HOME/…"</c>; null, wenn der Eintrag fehlt oder nicht brauchbar ist.</summary>
    public static string? FromUserDirs(IEnumerable<string> lines, string home)
    {
        ArgumentNullException.ThrowIfNull(lines);
        const string key = "XDG_DOWNLOAD_DIR=";
        var value = lines.Select(l => l.Trim()).LastOrDefault(l => l.StartsWith(key, StringComparison.Ordinal))?[key.Length..].Trim('"');
        if (value is null)
        {
            return null;
        }

        var path = value.StartsWith("$HOME/", StringComparison.Ordinal) ? Path.Combine(home, value["$HOME/".Length..]) : value;
        return Path.IsPathRooted(path) ? path : null;
    }

    /// <summary>Schreibt in eine neue Datei im Ordner und gibt ihren Pfad zurück; bricht das Schreiben ab, bleibt nichts liegen.</summary>
    public static async Task<string> SaveAsync(string folder, string fileName, Func<Stream, Task> write)
    {
        ArgumentNullException.ThrowIfNull(write);
        Directory.CreateDirectory(folder);
        var (path, file) = Create(folder, SafeName(fileName));
        try
        {
            await using (file)
            {
                await write(file);
            }
        }
        catch
        {
            File.Delete(path);
            throw;
        }

        return path;
    }

    /// <summary>Nur der Dateiname, ohne Zeichen, die ein System nicht erlaubt, und nie leer.</summary>
    private static string SafeName(string fileName)
    {
        var name = new string([.. fileName.Split('/', '\\')[^1].Where(c => !char.IsControl(c) && c is not (':' or '*' or '?' or '"' or '<' or '>' or '|'))]).Trim().TrimEnd('.');
        return name.Length == 0 ? "Dokument" : name;
    }

    private static (string Path, FileStream File) Create(string folder, string name)
    {
        for (var number = 1; ; number++)
        {
            var path = Path.Combine(folder, number == 1 ? name : $"{Path.GetFileNameWithoutExtension(name)} ({number}){Path.GetExtension(name)}");
            if (File.Exists(path) || Directory.Exists(path))
            {
                continue;
            }

            try
            {
                return (path, new FileStream(path, FileMode.CreateNew, FileAccess.Write));
            }
            catch (IOException) when (File.Exists(path))
            {
                // Zwischen Prüfen und Anlegen entstanden: nächste Nummer.
            }
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, [MarshalAs(UnmanagedType.LPWStr)] out string? path);
}
