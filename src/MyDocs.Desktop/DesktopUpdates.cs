using MyDocs.Desktop.Core.Updates;
using MyDocs.UI.Services;

namespace MyDocs.Desktop;

/// <summary>Reicht den Updater an die Oberfläche weiter (241).</summary>
internal sealed class DesktopUpdates(DesktopUpdater updater) : IDesktopUpdates
{
    public string? ReadyVersion => updater.ReadyVersion;

    public event Action? Changed
    {
        add => updater.Changed += value;
        remove => updater.Changed -= value;
    }

    public void RestartNow() => updater.RestartNow();
}
