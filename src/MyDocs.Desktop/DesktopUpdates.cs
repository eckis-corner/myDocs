using System.Reflection;
using MyDocs.Desktop.Core.Updates;
using MyDocs.UI.Services;

namespace MyDocs.Desktop;

/// <summary>Reicht den Updater an die Oberfläche weiter (241).</summary>
internal sealed class DesktopUpdates(DesktopUpdater updater) : IDesktopUpdates
{
    /// <summary>Ohne Installation (portable Fassung, Entwicklung) die Version aus dem Build.</summary>
    public string? CurrentVersion { get; } = updater.CurrentVersion
        ?? typeof(DesktopUpdates).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0];

    public string? ReadyVersion => updater.ReadyVersion;

    public event Action? Changed
    {
        add => updater.Changed += value;
        remove => updater.Changed -= value;
    }

    public void RestartNow() => updater.RestartNow();
}
