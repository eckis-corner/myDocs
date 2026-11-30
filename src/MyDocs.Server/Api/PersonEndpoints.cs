using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Auth;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Auth;
using MyDocs.Shared.Household;

namespace MyDocs.Server.Api;

/// <summary>
/// Personen des Haushalts (77). Alle Angemeldeten lesen, Mitglieder legen an und ändern, auch den Namen von Personen mit Konto
/// (das Konto wird mit umbenannt). Personen mit Konto entfernt nur der Administrator: das Konto wird dabei gesperrt, die Daten bleiben.
/// </summary>
internal static class PersonEndpoints
{
    public const string MemberPolicy = HouseholdRoles.Member;

    public static IEndpointRouteBuilder MapPersonEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/persons").RequireAuthorization();
        group.MapGet("/", ListAsync);
        group.MapPost("/", CreateAsync).RequireAuthorization(MemberPolicy);
        group.MapPut("/{id:guid}", UpdateAsync).RequireAuthorization(MemberPolicy);
        group.MapDelete("/{id:guid}", DeleteAsync).RequireAuthorization(MemberPolicy);
        return app;
    }

    private static async Task<IResult> ListAsync(MyDocsDbContext db, CancellationToken ct)
    {
        var persons = await db.Persons.OrderBy(p => p.DisplayName).ToListAsync(ct);
        var userIds = persons.Where(p => p.UserId is not null).Select(p => p.UserId!.Value).ToList();
        var names = await db.Users.Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => (u.LastName, u.FirstName), ct);
        return TypedResults.Ok(persons.Select(p => ToDto(p, p.UserId is { } user && names.TryGetValue(user, out var name) ? name : null)).ToList());
    }

    private static async Task<IResult> CreateAsync(PersonRequest request, MyDocsDbContext db, TimeProvider time, CancellationToken ct)
    {
        if (Validate(request) is { } problem)
        {
            return problem;
        }

        var person = new Person
        {
            Id = Guid.CreateVersion7(),
            DisplayName = request.DisplayName.Trim(),
            BirthDate = request.BirthDate,
            Note = Clean(request.Note),
            Address = Clean(request.Address, 500),
            CreatedAt = time.GetUtcNow(),
        };
        db.Persons.Add(person);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(ToDto(person, null));
    }

    private static async Task<IResult> UpdateAsync(Guid id, PersonRequest request, MyDocsDbContext db, UserManager<AppUser> users, AuditLog audit,
        CancellationToken ct)
    {
        if (await db.Persons.FirstOrDefaultAsync(p => p.Id == id, ct) is not { } person)
        {
            return ApiProblems.Of(HouseholdErrors.NotFound, StatusCodes.Status404NotFound);
        }

        AppUser? user = null;
        if (person.UserId is { } userId)
        {
            // Der Name einer Person mit Konto ist der Name des Kontos: beide ändern sich zusammen (245).
            // Ohne Nachname im Request bleibt der Name, wie er ist (etwa wenn nur die Anschrift geändert wird).
            if (request.LastName is not null && PersonNames.IsInvalid(request.LastName, request.FirstName))
            {
                return ApiProblems.Of(HouseholdErrors.NameRequired);
            }

            if (await users.FindByIdAsync(userId.ToString()) is not { } account)
            {
                return ApiProblems.Of(HouseholdErrors.NotFound, StatusCodes.Status404NotFound);
            }

            var before = account.DisplayName;
            if (request.LastName is not null)
            {
                account.SetName(request.LastName, request.FirstName);
            }

            if (account.DisplayName != before)
            {
                await users.UpdateAsync(account);
                audit.Add(AuditActions.UserChanged, title: account.DisplayName, details: before);
            }

            person.DisplayName = account.DisplayName;
            user = account;
        }
        else
        {
            if (Validate(request) is { } problem)
            {
                return problem;
            }

            person.DisplayName = request.DisplayName.Trim();
        }

        person.BirthDate = request.BirthDate;
        person.Note = Clean(request.Note);
        person.Address = Clean(request.Address, 500);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(ToDto(person, user is null ? null : (user.LastName, user.FirstName)));
    }

    private static async Task<IResult> DeleteAsync(Guid id, ClaimsPrincipal principal, MyDocsDbContext db, UserManager<AppUser> users, AuditLog audit,
        CancellationToken ct)
    {
        if (await db.Persons.FirstOrDefaultAsync(p => p.Id == id, ct) is not { } person)
        {
            return ApiProblems.Of(HouseholdErrors.NotFound, StatusCodes.Status404NotFound);
        }

        if (person.UserId is { } userId)
        {
            // Mit Konto: nur der Administrator, nie das eigene Konto oder der letzte Administrator. Das Konto wird gesperrt,
            // private Einträge, Vorlagen und Dokumente der Person bleiben erhalten.
            if (!principal.IsInRole(Roles.Admin))
            {
                return ApiProblems.Of("auth-forbidden", StatusCodes.Status403Forbidden);
            }

            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) == userId.ToString())
            {
                return ApiProblems.Of(HouseholdErrors.NotSelf);
            }

            if (await users.FindByIdAsync(userId.ToString()) is { } user)
            {
                if (await users.IsInRoleAsync(user, Roles.Admin) && await HouseholdAccounts.OtherActiveAdminsAsync(users, user.Id) == 0)
                {
                    return ApiProblems.Of(HouseholdErrors.LastAdmin);
                }

                await users.SetLockoutEnabledAsync(user, true);
                await users.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
                await users.UpdateSecurityStampAsync(user);
                audit.Add(AuditActions.UserLocked, title: user.DisplayName, details: "person-removed");
            }
        }

        person.IsDeleted = true;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static IResult? Validate(PersonRequest request) =>
        string.IsNullOrWhiteSpace(request.DisplayName) || request.DisplayName.Length > 200 ? ApiProblems.Of(HouseholdErrors.NameRequired) : null;

    private static string? Clean(string? note, int max = 2000) => string.IsNullOrWhiteSpace(note) ? null : note.Trim()[..Math.Min(note.Trim().Length, max)];

    private static PersonDto ToDto(Person p, (string LastName, string? FirstName)? account) =>
        new(p.Id, p.DisplayName, p.BirthDate, p.UserId, p.Note) { Address = p.Address, LastName = account?.LastName, FirstName = account?.FirstName };
}
