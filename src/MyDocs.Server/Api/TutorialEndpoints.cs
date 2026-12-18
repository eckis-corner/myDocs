using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Tutorial;

namespace MyDocs.Server.Api;

/// <summary>
/// Fortschritt im Tutorial (275, 276) am Konto: Marken setzen, von vorn beginnen und die Handlungen aus dem Protokoll,
/// an denen die Oberfläche Schritte von selbst abhakt. Welche Handlung zu welchem Schritt gehört, weiß nur die Oberfläche.
/// </summary>
internal static class TutorialEndpoints
{
    public static IEndpointRouteBuilder MapTutorialEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/account/tutorial").RequireAuthorization();
        group.MapGet("", GetAsync);
        group.MapPut("/{key}", MarkAsync);
        group.MapPost("/reset", ResetAsync);
        return app;
    }

    private static async Task<IResult> GetAsync(ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct) =>
        TypedResults.Ok(await ProgressAsync((await access.CallerAsync(principal, ct)).UserId, db, ct));

    private static async Task<IResult> MarkAsync(string key, TutorialMarkRequest request, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        if (!TutorialMarks.IsKey(key) || !TutorialMarks.IsState(request.State))
        {
            return ApiProblems.Of("tutorial-invalid");
        }

        var userId = (await access.CallerAsync(principal, ct)).UserId;
        var mark = await db.TutorialMarks.FirstOrDefaultAsync(m => m.UserId == userId && m.Key == key, ct);
        if (mark is null)
        {
            mark = new TutorialMark { UserId = userId, Key = key };
            db.TutorialMarks.Add(mark);
        }

        (mark.State, mark.At) = (request.State, access.Now);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await ProgressAsync(userId, db, ct));
    }

    /// <summary>„Von vorn beginnen“: alle Marken weg; was vorher im Protokoll steht, zählt nicht mehr.</summary>
    private static async Task<IResult> ResetAsync(ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var userId = (await access.CallerAsync(principal, ct)).UserId;
        await db.TutorialMarks.Where(m => m.UserId == userId).ExecuteDeleteAsync(ct);
        db.TutorialMarks.Add(new TutorialMark { UserId = userId, Key = TutorialMarks.ResetKey, State = TutorialMarks.Done, At = access.Now });
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await ProgressAsync(userId, db, ct));
    }

    internal static async Task<TutorialProgressDto> ProgressAsync(Guid userId, MyDocsDbContext db, CancellationToken ct)
    {
        var marks = await db.TutorialMarks.AsNoTracking().Where(m => m.UserId == userId).OrderBy(m => m.Key)
            .Select(m => new TutorialMarkDto(m.Key, m.State, m.At)).ToListAsync(ct);
        var own = db.AuditLog.AsNoTracking().Where(a => a.ActorId == userId);
        var facts = await own.GroupBy(a => a.Action).Select(g => new { g.Key, At = g.Max(a => a.At) }).ToDictionaryAsync(f => f.Key, f => f.At, ct);
        var created = await own.Where(a => a.Action == AuditActions.ObjectCreated)
            .Join(db.Objects.IgnoreQueryFilters(), a => a.ObjectId, o => (Guid?)o.Id, (a, o) => new { o.TypeKey, a.At })
            .GroupBy(x => x.TypeKey).Select(g => new { g.Key, At = g.Max(x => x.At) }).ToListAsync(ct);
        foreach (var type in created)
        {
            facts[$"{AuditActions.ObjectCreated}:{type.Key}"] = type.At;
        }

        return new TutorialProgressDto(marks, facts);
    }
}
