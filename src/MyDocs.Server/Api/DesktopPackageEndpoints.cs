using Microsoft.Extensions.Options;
using MyDocs.Server.Infrastructure;
using MyDocs.Shared.Devices;

namespace MyDocs.Server.Api;

/// <summary>
/// Installationspakete des Desktop-Clients zum Herunterladen unter Konto → Geräte, wie in cleverProducts. tools/update.sh
/// holt sie aus dem GitHub-Release der Server-Version in den Ordner <see cref="MyDocsOptions.DesktopPackagesDirectory"/>.
/// </summary>
internal static class DesktopPackageEndpoints
{
    public const string DownloadPath = "/desktop/packages";

    public static IEndpointRouteBuilder MapDesktopPackageEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/desktop/packages", (IOptions<MyDocsOptions> options) =>
                TypedResults.Ok(List(options.Value).Select(f => new DesktopPackageDto(f.Name, f.Length)).ToList()))
            .RequireAuthorization();

        // Ohne Anmeldung wie die Pakete im öffentlichen Release; nur die bekannten Namen, nie ein zusammengesetzter Pfad.
        app.MapGet($"{DownloadPath}/{{file}}", (string file, IOptions<MyDocsOptions> options) =>
                List(options.Value).FirstOrDefault(f => f.Name == file) is { } package
                    ? Results.File(package.FullName, "application/octet-stream", package.Name, enableRangeProcessing: true)
                    : Results.NotFound())
            .AllowAnonymous();

        return app;
    }

    /// <summary>Die vorhandenen Pakete in fester Reihenfolge; leer ohne Ordner.</summary>
    internal static IEnumerable<FileInfo> List(MyDocsOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.DesktopPackagesDirectory) || !Directory.Exists(options.DesktopPackagesDirectory))
        {
            return [];
        }

        var directory = new DirectoryInfo(options.DesktopPackagesDirectory);
        return DesktopPackages.Files.Select(name => new FileInfo(Path.Combine(directory.FullName, name))).Where(f => f.Exists);
    }
}
