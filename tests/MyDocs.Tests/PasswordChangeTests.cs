using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.Server.Api;
using MyDocs.Server.Data;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Auth;
using MyDocs.Shared.Household;

namespace MyDocs.Tests;

/// <summary>Sicherheit wie in myLife (246): eigenes Passwort ändern, „Zuletzt verwendet“ der Passkeys.</summary>
public sealed class PasswordChangeTests(ServerFixture server) : IClassFixture<ServerFixture>
{
    private const string NewPassword = "ein ganz neues langes Passwort";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(HttpClient Client, string Email)> MemberAsync()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        var email = $"passwort-{Guid.NewGuid():N}@example.test";
        return (await TestAccounts.CreateAsync(server, admin, email, "Paul", HouseholdRoles.Member), email);
    }

    private async Task<HttpStatusCode> PasswordStepAsync(string email, string password)
    {
        using var client = server.CreateApiClient();
        return (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password), Ct)).StatusCode;
    }

    private async Task<T> InDbAsync<T>(Func<MyDocsDbContext, Task<T>> query)
    {
        using var scope = server.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<MyDocsDbContext>());
    }

    [Fact]
    public async Task ThePasswordIsChangedAndOtherSessionsEnd()
    {
        var (member, email) = await MemberAsync();
        using var _ = member;
        var me = await TestAccounts.MeAsync(member);
        var stamp = await InDbAsync(db => db.Users.Where(u => u.Id == me.Id).Select(u => u.SecurityStamp).SingleAsync(Ct));

        var changed = await member.PostAsJsonAsync("/api/account/password", new ChangePasswordRequest(TestAccounts.Password, NewPassword), Ct);

        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await PasswordStepAsync(email, NewPassword));
        Assert.Equal(HttpStatusCode.Unauthorized, await PasswordStepAsync(email, TestAccounts.Password));
        // Neuer Security Stamp: andere Browser und Geräte gelten nicht mehr; dieser Browser bleibt angemeldet.
        Assert.NotEqual(stamp, await InDbAsync(db => db.Users.Where(u => u.Id == me.Id).Select(u => u.SecurityStamp).SingleAsync(Ct)));
        Assert.Equal(me.Id, (await TestAccounts.MeAsync(member)).Id);
        Assert.True(await InDbAsync(db => db.AuditLog.AnyAsync(a => a.Action == AuditActions.PasswordChanged && a.ActorId == me.Id, Ct)));
    }

    [Fact]
    public async Task AWrongCurrentPasswordIsRejectedAndCounted()
    {
        var (member, email) = await MemberAsync();
        using var _ = member;

        var changed = await member.PostAsJsonAsync("/api/account/password", new ChangePasswordRequest("falsch falsch falsch", NewPassword), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, changed.StatusCode);
        Assert.Contains(AuthErrors.PasswordWrong, await changed.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(1, await InDbAsync(db => db.Users.Where(u => u.Email == email).Select(u => u.AccessFailedCount).SingleAsync(Ct)));
        Assert.Equal(HttpStatusCode.OK, await PasswordStepAsync(email, TestAccounts.Password));
    }

    [Fact]
    public async Task AShortNewPasswordIsRejected()
    {
        var (member, email) = await MemberAsync();
        using var _ = member;

        var changed = await member.PostAsJsonAsync("/api/account/password", new ChangePasswordRequest(TestAccounts.Password, "zu kurz"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, changed.StatusCode);
        Assert.Contains(AuthErrors.PasswordWeak, await changed.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, await PasswordStepAsync(email, TestAccounts.Password));
    }

    [Fact]
    public async Task ThePasskeyUseIsRememberedPerPasskey()
    {
        var (member, _) = await MemberAsync();
        using var client = member;
        var me = await TestAccounts.MeAsync(member);
        var first = new DateTimeOffset(2026, 11, 1, 8, 0, 0, TimeSpan.Zero);

        await InDbAsync(async db => { await AccountEndpoints.MarkPasskeyUsedAsync(db, me.Id, [1, 2, 3], first, Ct); return 0; });
        await InDbAsync(async db => { await AccountEndpoints.MarkPasskeyUsedAsync(db, me.Id, [1, 2, 3], first.AddDays(1), Ct); return 0; });
        await InDbAsync(async db => { await AccountEndpoints.MarkPasskeyUsedAsync(db, me.Id, [9], first, Ct); return 0; });

        var uses = await InDbAsync(db => db.PasskeyUses.Where(u => u.UserId == me.Id).ToListAsync(Ct));
        Assert.Equal(2, uses.Count);
        Assert.Equal(first.AddDays(1), uses.Single(u => u.CredentialId.Length == 3).LastUsedAt);
    }
}
