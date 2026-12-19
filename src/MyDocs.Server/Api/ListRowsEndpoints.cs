using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Shared.Auth;

namespace MyDocs.Server.Api;

/// <summary>Zeilen je Seite am Konto (296). Gelesen werden sie mit <c>/api/auth/me</c>.</summary>
internal static class ListRowsEndpoints
{
    public static IEndpointRouteBuilder MapListRowsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/account/list-rows").RequireAuthorization();
        group.MapPut("", SetDefaultAsync);
        group.MapPut("/{key}", SetAsync);
        return app;
    }

    internal static Dictionary<string, int> Parse(string? json) =>
        string.IsNullOrEmpty(json) ? [] : JsonSerializer.Deserialize<Dictionary<string, int>>(json) ?? [];

    /// <summary>Die Vorgabe gilt ab sofort für alle Listen: Einzeln gewählte Werte entfallen.</summary>
    private static async Task<IResult> SetDefaultAsync(ListRowsRequest request, ClaimsPrincipal principal, UserManager<AppUser> users, MyDocsDbContext db, CancellationToken ct)
    {
        if (!ListRows.Choices.Contains(request.Rows))
        {
            return ApiProblems.Of("list-rows-invalid");
        }

        var userId = Guid.Parse(users.GetUserId(principal)!);
        await db.Users.Where(u => u.Id == userId)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.RowsPerPage, request.Rows).SetProperty(x => x.ListRows, (string?)null), ct);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> SetAsync(string key, ListRowsRequest request, ClaimsPrincipal principal, UserManager<AppUser> users, MyDocsDbContext db, CancellationToken ct)
    {
        if (!ListRows.IsKey(key) || !ListRows.Choices.Contains(request.Rows))
        {
            return ApiProblems.Of("list-rows-invalid");
        }

        var userId = Guid.Parse(users.GetUserId(principal)!);
        var lists = Parse(await db.Users.Where(u => u.Id == userId).Select(u => u.ListRows).FirstOrDefaultAsync(ct));
        if (lists.Count >= ListRows.MaxLists && !lists.ContainsKey(key))
        {
            return ApiProblems.Of("list-rows-invalid");
        }

        lists[key] = request.Rows;
        var json = JsonSerializer.Serialize(lists);
        await db.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(u => u.SetProperty(x => x.ListRows, json), ct);
        return TypedResults.NoContent();
    }
}
