using MyDocs.Server.Api;
using MyDocs.Server.Infrastructure;

namespace MyDocs.Tests;

/// <summary>Installationspakete des Desktop-Clients zum Herunterladen unter Konto → Geräte.</summary>
public sealed class DesktopPackageTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("mydocs-desktop-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void OnlyKnownInstallersAreOfferedInFixedOrder()
    {
        File.WriteAllText(Path.Combine(_directory, "myDocs-linux-x64.AppImage"), "linux");
        File.WriteAllText(Path.Combine(_directory, "myDocs-win-x64-Setup.exe"), "win");
        File.WriteAllText(Path.Combine(_directory, "myDocs-win-x64-Setup.exe.part"), "halb");
        File.WriteAllText(Path.Combine(_directory, ".version"), "1.7.0");

        var files = DesktopPackageEndpoints.List(new MyDocsOptions { DesktopPackagesDirectory = _directory }).Select(f => f.Name).ToList();

        Assert.Equal(["myDocs-win-x64-Setup.exe", "myDocs-linux-x64.AppImage"], files);
    }

    [Fact]
    public void WithoutDirectoryThereAreNoPackages()
    {
        Assert.Empty(DesktopPackageEndpoints.List(new MyDocsOptions()));
        Assert.Empty(DesktopPackageEndpoints.List(new MyDocsOptions { DesktopPackagesDirectory = Path.Combine(_directory, "fehlt") }));
    }
}
