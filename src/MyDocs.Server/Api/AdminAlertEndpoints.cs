using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Alerts;

namespace MyDocs.Server.Api;

/// <summary>Bestehende Probleme für das Hinweisband der Administratoren (238).</summary>
internal static class AdminAlertEndpoints
{
    public static IEndpointRouteBuilder MapAdminAlertEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/admin/alerts", async (MyDocsDbContext db, CancellationToken ct) => TypedResults.Ok(await AdminAlertService.ActiveAsync(db, ct)))
            .RequireAuthorization(Roles.Admin);
        return app;
    }
}
