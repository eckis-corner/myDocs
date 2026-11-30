using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace MyDocs.UI.Services;

/// <summary>
/// Abmelden, gleich ob über das Konto-Menü oben rechts oder über „Konto → Abmelden“ in der Seitenleiste (225).
/// Die Admin-Einsicht endet dabei immer. Im Desktop-Client heißt Abmelden: Gerät widerrufen, Token löschen,
/// wieder „Verbinden“.
/// </summary>
public static class SignOut
{
    public static async Task RunAsync(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.GetService<AdminViewService>()?.Set(false);

        if (services.GetService<IDesktopPlatform>() is { } desktop)
        {
            await desktop.DisconnectAsync();
            return;
        }

        if (services.GetService<SessionService>() is { } session)
        {
            await session.LogoutAsync();
        }

        services.GetService<NavigationManager>()?.NavigateTo("login");
    }
}
