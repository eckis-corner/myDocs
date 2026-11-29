namespace MyDocs.Server.Infrastructure;

/// <summary>
/// Setzt strikte Sicherheits-Header. Skripte nur vom eigenen Server, kein Inline-JavaScript;
/// 'wasm-unsafe-eval' ist für Blazor WebAssembly nötig. Inline-Styles erlaubt MudBlazor (nur CSS).
/// <c>blob:</c> bei Bildern und Frames dient der Vorschau von Dokumenten im Browser.
/// API-Antworten landen in keinem Cache. Dateien, die der Browser direkt zeigt (<see cref="AllowSameOriginFraming"/>),
/// darf nur die eigene Seite einbetten, etwa das PDF im Vorschaudialog; sonst blockiert der Browser den Rahmen.
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    internal const string ContentSecurityPolicy =
        "default-src 'self'; " +
        "script-src 'self' 'wasm-unsafe-eval'; " +
        "style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data: blob:; " +
        "font-src 'self'; " +
        "connect-src 'self'; " +
        "worker-src 'self' blob:; " +
        "frame-src 'self' blob:; " +
        "object-src 'none'; " +
        "base-uri 'self'; " +
        "form-action 'self'; " +
        "frame-ancestors 'none'";

    /// <summary>Für Dateien im Rahmen der eigenen Seite: keine Skripte, nur Darstellung (PDF-Betrachter, Bilder).</summary>
    internal const string EmbeddedFilePolicy =
        "default-src 'none'; " +
        "img-src 'self' data: blob:; " +
        "style-src 'unsafe-inline'; " +
        "object-src 'self'; " +
        "base-uri 'none'; " +
        "form-action 'none'; " +
        "frame-ancestors 'self'";

    private static readonly object EmbeddableKey = new();

    /// <summary>Erlaubt, die Antwort im Rahmen der eigenen Seite zu zeigen (Vorschau von PDF und Bildern).</summary>
    public static void AllowSameOriginFraming(HttpContext context) => context.Items[EmbeddableKey] = true;

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            var embeddable = context.Items.ContainsKey(EmbeddableKey);
            headers.ContentSecurityPolicy = embeddable ? EmbeddedFilePolicy : ContentSecurityPolicy;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = embeddable ? "SAMEORIGIN" : "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Permissions-Policy"] = "camera=(self), microphone=(), geolocation=(), payment=(), usb=()";
            headers["Cross-Origin-Opener-Policy"] = "same-origin";
            headers["Cross-Origin-Resource-Policy"] = "same-origin";
            if (context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
            {
                headers.CacheControl = "no-store";
            }

            return Task.CompletedTask;
        });

        return next(context);
    }
}
