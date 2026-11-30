using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.Server.Data;
using MyDocs.Shared.Admin;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Auth;
using MyDocs.Shared.Household;

namespace MyDocs.Tests;

/// <summary>Eigene Details (245): Name und Vorname wie in myLife, selbst änderbar; der Anzeigename ist „Vorname Name“.</summary>
public sealed class ProfileDetailsTests(ServerFixture server) : IClassFixture<ServerFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EveryoneChangesTheirOwnNameAndThePersonFollows()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        using var member = await TestAccounts.CreateAsync(server, admin, $"name-{Guid.NewGuid():N}@example.test", "Bild", HouseholdRoles.Member);
        var me = await TestAccounts.MeAsync(member);
        Assert.Equal(("Bild", null, "Bild"), (me.LastName, me.FirstName, me.DisplayName));

        var saved = await member.PutAsJsonAsync("/api/account/profile", new UpdateProfileRequest("  Bildner ", " Beate "), Ct);
        Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);

        me = await TestAccounts.MeAsync(member);
        Assert.Equal(("Bildner", "Beate", "Beate Bildner"), (me.LastName, me.FirstName, me.DisplayName));
        var persons = await member.GetFromJsonAsync<List<PersonDto>>("/api/persons", Ct);
        Assert.Equal("Beate Bildner", persons!.Single(p => p.Id == me.PersonId).DisplayName);

        using var scope = server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MyDocsDbContext>();
        var entry = await db.AuditLog.Where(a => a.Action == AuditActions.ProfileChanged && a.ActorId == me.Id).SingleAsync(Ct);
        Assert.Equal(("Beate Bildner", "Bild"), (entry.Title, entry.Details));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task WithoutNameTheDetailsAreRejected(string lastName)
    {
        using var admin = await TestAccounts.AdminAsync(server);
        using var member = await TestAccounts.CreateAsync(server, admin, $"leer-{Guid.NewGuid():N}@example.test", "Bleibt", HouseholdRoles.Member);

        var saved = await member.PutAsJsonAsync("/api/account/profile", new UpdateProfileRequest(lastName, "Vorname"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, saved.StatusCode);
        Assert.Equal("Bleibt", (await TestAccounts.MeAsync(member)).DisplayName);
    }

    [Fact]
    public async Task TooLongNamesAreRejected()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        using var member = await TestAccounts.CreateAsync(server, admin, $"lang-{Guid.NewGuid():N}@example.test", "Kurz", HouseholdRoles.Member);

        var saved = await member.PutAsJsonAsync("/api/account/profile", new UpdateProfileRequest("Kurz", new string('x', PersonNames.MaxLength + 1)), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, saved.StatusCode);
    }

    [Fact]
    public async Task TheAdministratorSetsNameAndFirstName()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        var email = $"admin-name-{Guid.NewGuid():N}@example.test";
        var created = await admin.PostAsJsonAsync("/api/admin/users", new CreateUserRequest(email, "Muster", HouseholdRoles.Member, false, "Max"), Ct);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<ActivationLinkDto>(Ct))!.UserId;

        var user = (await admin.GetFromJsonAsync<List<AdminUserDto>>("/api/admin/users", Ct))!.Single(u => u.Id == id);
        Assert.Equal(("Muster", "Max", "Max Muster"), (user.LastName, user.FirstName, user.DisplayName));

        var updated = await admin.PutAsJsonAsync($"/api/admin/users/{id}", new UpdateUserRequest("Muster", HouseholdRoles.Member, false), Ct);
        user = (await updated.Content.ReadFromJsonAsync<AdminUserDto>(Ct))!;
        Assert.Equal(("Muster", null, "Muster"), (user.LastName, user.FirstName, user.DisplayName));
    }

    [Theory]
    [InlineData("Daniel Eck", "Daniel", "Eck")]
    [InlineData("Anna Maria von Berg", "Anna Maria von", "Berg")]
    [InlineData("Oma", null, "Oma")]
    [InlineData("  ", null, "")]
    public void OldNamesAreSplitAtTheLastWord(string displayName, string? firstName, string lastName) =>
        Assert.Equal((firstName, lastName), PersonNames.Split(displayName));
}
