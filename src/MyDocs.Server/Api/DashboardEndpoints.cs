using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MyCommon.Catalog;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Server.Infrastructure.Tasks;
using MyDocs.Shared.Dashboard;
using MyDocs.Shared.Objects;
using MyDocs.Shared.Tasks;

namespace MyDocs.Server.Api;

/// <summary>
/// Startseite (65): überfällig und diese Woche fällig, Posteingang (Dokumente, M3.3), Fristen der nächsten 90 Tage, Zahlungen je Monat
/// und Zustand des Bestands. „Meins“ heißt: ich bin zuständig oder Eigentümer. Die Rechte gelten wie überall.
/// </summary>
internal static class DashboardEndpoints
{
    private const int ListLimit = 20;

    public static IEndpointRouteBuilder MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/dashboard", GetAsync).RequireAuthorization();
        app.MapPut("/api/dashboard/price-trend/{show:bool}", async (bool show, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct) =>
        {
            var userId = (await access.CallerAsync(principal, ct)).UserId;
            await db.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(u => u.SetProperty(x => x.ShowPriceTrend, show), ct);
            return TypedResults.NoContent();
        }).RequireAuthorization();
        return app;
    }

    private static async Task<IResult> GetAsync(string? scope, ClaimsPrincipal principal, ObjectAccess access, TaskAccess tasks, MyDocsDbContext db, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var mine = scope != "household";
        var today = access.Today;
        var weekEnd = today.AddDays(7 - (((int)today.DayOfWeek + 6) % 7) - 1);

        // Vorgänge
        var taskQuery = tasks.Visible(caller).Where(t => t.State != TaskStates.Done && t.State != TaskStates.Discarded && t.State != TaskStates.Waiting);
        if (mine)
        {
            taskQuery = taskQuery.Where(t => t.ResponsiblePersonId == caller.PersonId);
        }

        var open = await taskQuery.ToListAsync(ct);
        var overdue = open.Where(t => t.DueOn < today).OrderBy(t => t.DueOn).Take(ListLimit).ToList();
        var thisWeek = open.Where(t => t.DueOn >= today && t.DueOn <= weekEnd).OrderBy(t => t.DueOn).Take(ListLimit).ToList();
        // Posteingang (20): „Meins“ ist der eigene, „Haushalt“ dazu der gemeinsame.
        var inboxQuery = db.Documents.Where(MyDocs.Server.Infrastructure.Inbox.InboxAccess.VisibleTo(caller)).Where(d => !d.IsDeleted);
        if (mine)
        {
            inboxQuery = inboxQuery.Where(d => d.InboxPersonId != null);
        }

        var inboxCount = await inboxQuery.CountAsync(ct);
        var inboxOldest = new List<MyDocs.Shared.Documents.InboxItemDto>();
        foreach (var document in await inboxQuery.OrderBy(d => d.CreatedAt).Take(5).ToListAsync(ct))
        {
            inboxOldest.Add(await InboxEndpoints.ToItemAsync(document, caller, access, db, ct));
        }

        // Einträge
        var objects = (await access.Visible(caller).ToListAsync(ct)).Where(ReviewPlan.IsActive).ToList();
        if (mine)
        {
            objects = [.. objects.Where(o => o.ResponsiblePersonId == caller.PersonId || o.OwnerPersonId == caller.PersonId)];
        }

        var titles = objects.ToDictionary(o => o.Id);
        var deadlines = new List<DeadlineItemDto>();
        var horizon = today.AddDays(90);
        foreach (var task in open.Where(t => t.Kind == TaskKinds.Deadline && t.DueOn >= today && t.DueOn <= horizon))
        {
            var objectId = await db.TaskObjects.Where(l => l.TaskId == task.Id).Select(l => l.ObjectId).FirstOrDefaultAsync(ct);
            if (titles.TryGetValue(objectId, out var item))
            {
                deadlines.Add(new DeadlineItemDto(task.DueOn!.Value, DeadlineKinds.Task, item.Id, item.Title, item.TypeKey, task.Id));
            }
        }

        foreach (var item in objects)
        {
            if (item.ExpiresOn is { } expires && expires >= today && expires <= horizon)
            {
                deadlines.Add(new DeadlineItemDto(expires, DeadlineKinds.Expiry, item.Id, item.Title, item.TypeKey, null));
            }

            if (item.LifecycleState == LifecycleStates.Cancelled && item.LifecycleDate is { } end && end >= today && end <= horizon)
            {
                deadlines.Add(new DeadlineItemDto(end, DeadlineKinds.ContractEnd, item.Id, item.Title, item.TypeKey, null));
            }
        }

        // Geplante Wiedervorlagen von Dateien (269); fällige stehen schon oben bei den Vorgängen.
        foreach (var reminder in await ReminderEndpoints.PlannedAsync(mine, horizon, caller, access, db, ct))
        {
            deadlines.Add(new DeadlineItemDto(reminder.Reminder.On, DeadlineKinds.Document, reminder.ObjectId ?? Guid.Empty, reminder.Title, reminder.ObjectTypeKey ?? string.Empty, null)
            {
                DocumentId = reminder.DocumentId,
            });
        }

        // Zahlungen je Monat aus den regelmäßigen Zahlungen des Katalogs (wie die Übersicht in myLife, 62).
        var payments = new Dictionary<int, (decimal Monthly, int Count)>();
        foreach (var item in objects.Where(o => o.LifecycleState != LifecycleStates.Draft))
        {
            if (Payments.Monthly(item) is not { } monthly || MyDocsCatalog.Lookup(item.TypeKey) is not { } type)
            {
                continue;
            }

            var current = payments.GetValueOrDefault(type.Area);
            payments[type.Area] = (current.Monthly + monthly, current.Count + 1);
        }

        var showTrend = await db.Users.Where(u => u.Id == caller.UserId).Select(u => u.ShowPriceTrend).FirstOrDefaultAsync(ct);

        // Zustand des Bestands
        var incomplete = new List<AttentionItemDto>();
        var unreviewed = new List<AttentionItemDto>();
        var yearAgo = today.AddMonths(-12);
        foreach (var item in objects.OrderBy(o => o.Title, StringComparer.CurrentCultureIgnoreCase))
        {
            if (MyDocsCatalog.Lookup(item.TypeKey) is not { } type)
            {
                continue;
            }

            var values = new ObjectData { Fields = item.Fields };
            var missing = type.Fields.Where(f => (f.Required || f.Recommended) && FieldValues.IsVisible(f, values) && values.Get(f.Key).Length == 0).Select(f => f.Key).ToList();
            if (missing.Count > 0)
            {
                incomplete.Add(new AttentionItemDto(item.Id, item.Title, item.TypeKey, missing, item.LastReviewedOn));
            }

            if (ReviewPlan.IntervalMonths(item) is > 0 && (item.LastReviewedOn ?? DateOnly.FromDateTime(item.CreatedAt.UtcDateTime)) < yearAgo)
            {
                unreviewed.Add(new AttentionItemDto(item.Id, item.Title, item.TypeKey, [], item.LastReviewedOn));
            }
        }

        var myLifeSync = open.Count(t => t.Kind == TaskKinds.MyLifeSync);
        var dtos = await TaskEndpoints.ToDtosAsync([.. overdue.Concat(thisWeek).DistinctBy(t => t.Id)], caller, access, tasks, db, ct);
        var byId = dtos.ToDictionary(d => d.Id);
        return TypedResults.Ok(new DashboardDto(
            [.. overdue.Select(t => byId[t.Id])],
            [.. thisWeek.Select(t => byId[t.Id])],
            inboxCount,
            inboxOldest,
            [.. deadlines.OrderBy(d => d.Date).Take(ListLimit)],
            payments.Values.Sum(p => p.Monthly),
            [.. payments.OrderBy(p => p.Key).Select(p => new PaymentAreaDto(p.Key, Math.Round(p.Value.Monthly, 2), p.Value.Count))],
            [.. incomplete.Take(ListLimit)],
            [.. unreviewed.Take(ListLimit)],
            myLifeSync)
        {
            IncompleteCount = incomplete.Count,
            UnreviewedCount = unreviewed.Count,
            ShowPriceTrend = showTrend,
            PriceTrend = showTrend ? PriceTrend(objects, today) : null,
        });
    }

    /// <summary>Preise laufender Verträge heute gegen vor einem Jahr; was damals noch nicht lief, zählt nicht mit.</summary>
    private static decimal? PriceTrend(IEnumerable<DocObject> objects, DateOnly today)
    {
        var (now, before) = (0m, 0m);
        foreach (var item in objects.Where(o => o.TypeKey == ContractTerms.TypeKey))
        {
            var data = new ObjectData { Fields = item.Fields, Prices = item.Prices };
            if (Payments.Of(item) is not { } payment || Periods.TimesPerYear(payment.Frequency) is not { } times
                || (FieldValues.TryDate(data.Get("startDate"), out var start) && start > today.AddYears(-1)))
            {
                continue;
            }

            now += payment.Amount * times;
            before += (ContractPrices.At(data, today.AddYears(-1)) ?? payment.Amount) * times;
        }

        return before > 0 ? Math.Round((now / before - 1) * 100, 1) : null;
    }
}
