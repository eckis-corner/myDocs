using System.Reflection;
using Photino.NET;

namespace MyDocs.Desktop;

/// <summary>
/// Unter Windows beantwortet Photino.Blazor alle http-Anfragen der WebView (die Oberfläche liegt auf
/// <c>http://localhost/</c>). Photino hängt weitere Handler für dasselbe Schema als Multicast-Delegate an und nimmt nur
/// das Ergebnis des letzten; ein zweiter Handler für „http“ würde die Oberfläche also überdecken oder überdeckt werden.
/// Darum ersetzt dies den vorhandenen Handler durch einen Verteiler: eigener Host zu uns, alles andere zu Blazor.
/// </summary>
internal static class HttpSchemeSharing
{
    private const string Http = "http";

    public static void Route(PhotinoWindow window, string prefix, PhotinoWindow.NetCustomSchemeDelegate own,
        PhotinoWindow.NetCustomSchemeDelegate blazorFallback)
    {
        // Photino.NET 4.0.x: private Dictionary<string, NetCustomSchemeDelegate> CustomSchemes.
        var field = typeof(PhotinoWindow).GetField("CustomSchemes", BindingFlags.Instance | BindingFlags.NonPublic);
        if (field?.GetValue(window) is Dictionary<string, PhotinoWindow.NetCustomSchemeDelegate> schemes
            && schemes.TryGetValue(Http, out var blazor) && blazor is not null)
        {
            schemes[Http] = Dispatch(prefix, own, blazor);
            return;
        }

        // Ändert Photino das Innenleben: anhängen. Unser Handler läuft dann als letzter und fragt Blazor selbst noch einmal.
        window.RegisterCustomSchemeHandler(Http, Dispatch(prefix, own, blazorFallback));
    }

    private static PhotinoWindow.NetCustomSchemeDelegate Dispatch(string prefix, PhotinoWindow.NetCustomSchemeDelegate own,
        PhotinoWindow.NetCustomSchemeDelegate other) =>
        (object sender, string scheme, string url, out string contentType) =>
            url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? own(sender, scheme, url, out contentType)
                : other(sender, scheme, url, out contentType);
}
