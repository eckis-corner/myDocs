using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Settings;
using MyDocs.Shared.Audit;

namespace MyDocs.Server.Infrastructure.Auth;

/// <summary>
/// Kommandozeile für ausgesperrte Konten (227), im laufenden Container:
/// <c>user reset &lt;E-Mail&gt; --confirm</c>. Löscht Passwort, Authenticator-App, Wiederherstellungscodes und alle
/// Passkeys, meldet alle Sitzungen und Geräte ab, hebt eine Sperre nach Fehlversuchen auf und gibt einen
/// Aktivierungslink aus (7 Tage), mit dem die Person ein neues Passwort und einen neuen zweiten Faktor einrichtet.
/// Geht auch für den letzten Administrator; eine Sperre durch den Administrator bleibt bestehen.
/// </summary>
internal static class UserCli
{
    public static bool Handles(string[] args) => args is ["user", ..];

    public static async Task<int> RunAsync(IServiceProvider services, string[] args)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(args);
        if (args is not ["user", "reset", var email, ..] || email.StartsWith("--", StringComparison.Ordinal))
        {
            await Console.Error.WriteLineAsync("Aufruf: user reset <E-Mail-Adresse> --confirm");
            return 2;
        }

        if (!args.Contains("--confirm", StringComparer.Ordinal))
        {
            await Console.Error.WriteLineAsync($"Setzt Passwort, zweiten Faktor und Passkeys von {email} zurück. Zum Ausführen --confirm anhängen.");
            return 2;
        }

        await using var scope = services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        if (await users.FindByEmailAsync(email.Trim()) is not { } user)
        {
            await Console.Error.WriteLineAsync($"Kein Konto mit der Adresse {email}.");
            return 1;
        }

        var link = await ResetAsync(scope.ServiceProvider, user);
        await Console.Out.WriteLineAsync($"Zurückgesetzt: {user.DisplayName} <{user.Email}>.");
        await Console.Out.WriteLineAsync("Passwort, Authenticator-App, Wiederherstellungscodes und Passkeys sind gelöscht, alle Sitzungen und Geräte abgemeldet.");
        if (HouseholdAccounts.IsLocked(user))
        {
            await Console.Out.WriteLineAsync("Achtung: Das Konto ist vom Administrator gesperrt und bleibt es, bis es in den Einstellungen entsperrt wird.");
        }

        await Console.Out.WriteLineAsync("Aktivierungslink (7 Tage gültig, nur einmal verwendbar, nicht weitergeben):");
        await Console.Out.WriteLineAsync(link);
        return 0;
    }

    /// <summary>Setzt das Konto zurück und liefert den Aktivierungslink (ohne Adresse in den Einstellungen nur den Pfad).</summary>
    internal static async Task<string> ResetAsync(IServiceProvider services, AppUser user)
    {
        var users = services.GetRequiredService<UserManager<AppUser>>();
        var db = services.GetRequiredService<MyDocsDbContext>();
        var tokens = services.GetRequiredService<OneTimeTokens>();
        var audit = services.GetRequiredService<AuditLog>();
        var settings = services.GetRequiredService<SettingsStore>();
        var time = services.GetRequiredService<TimeProvider>();

        if (await users.HasPasswordAsync(user))
        {
            await users.RemovePasswordAsync(user);
        }

        await users.SetTwoFactorEnabledAsync(user, false);
        await users.ResetAuthenticatorKeyAsync(user);
        await users.RemoveAuthenticationTokenAsync(user, "[AspNetUserStore]", "RecoveryCodes");
        foreach (var passkey in await users.GetPasskeysAsync(user))
        {
            await users.RemovePasskeyAsync(user, passkey.CredentialId);
        }

        // Sperre nach Fehlversuchen aufheben; eine Sperre durch den Administrator bleibt.
        if (!HouseholdAccounts.IsLocked(user))
        {
            await users.SetLockoutEndDateAsync(user, null);
        }

        await users.ResetAccessFailedCountAsync(user);
        // Neuer Security Stamp: Sitzungen enden spätestens nach einer Minute, Gerätetokens sofort.
        await users.UpdateSecurityStampAsync(user);
        var now = time.GetUtcNow();
        await db.Devices.Where(d => d.UserId == user.Id && d.RevokedAt == null).ExecuteUpdateAsync(d => d.SetProperty(x => x.RevokedAt, now));

        audit.Add(AuditActions.UserReset, title: user.DisplayName, details: "Kommandozeile");
        var (token, _) = await tokens.IssueAsync(user.Id, TokenPurposes.Activation, OneTimeTokens.ActivationLifetime, CancellationToken.None);
        await db.SaveChangesAsync();
        var origin = (await settings.GetAsync()).PublicUrl?.TrimEnd('/') ?? "<Adresse von myDocs>";
        return $"{origin}/activate#{token}";
    }
}
