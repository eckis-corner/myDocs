using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Documents;
using MyDocs.Server.Infrastructure.Inbox;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Tasks;

namespace MyDocs.Server.Api;

/// <summary>Wiedervorlage von Dateien (266–269): setzen, entfernen, geplante auflisten.</summary>
internal static class ReminderEndpoints
{
    public static IEndpointRouteBuilder MapReminderEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/documents").RequireAuthorization();
        group.MapGet("/reminders", async (string? scope, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct) =>
            TypedResults.Ok(await PlannedAsync(scope == "mine", null, await access.CallerAsync(principal, ct), access, db, ct)));
        group.MapPost("/reminder-options", OptionsAsync);
        group.MapPut("/{id:guid}/reminder", SetAsync);
        return app;
    }

    private static async Task<IResult> SetAsync(Guid id, DocumentReminderRequest request, ClaimsPrincipal principal, ObjectAccess access, DocumentReminders reminders,
        MyDocsDbContext db, AuditLog audit, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await DocumentEndpoints.FindVisibleAsync(id, caller, access, db, ct) is not { IsDeleted: false } document)
        {
            return ApiProblems.Of(DocumentErrors.NotFound, StatusCodes.Status404NotFound);
        }

        if (!await DocumentEndpoints.CanEditAsync(id, caller, access, db, ct))
        {
            return ApiProblems.Of(DocumentErrors.Forbidden, StatusCodes.Status403Forbidden);
        }

        var objects = (await CleanupEndpoints.LinkedAsync(db, [id], ct)).GetValueOrDefault(id) ?? [];
        if (await reminders.SetAsync(document, request, (await reminders.AudienceAsync(ct)).Of(document, objects), caller.UserId, ct) is { } error)
        {
            return ApiProblems.Of(error);
        }

        if (request.On is { } on)
        {
            audit.Add(AuditActions.DocumentReminderSet, caller.UserId, null, documentId: document.Id, title: document.Title,
                details: on.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await DocumentEndpoints.ToDtoAsync(document, caller, access, db, ct));
    }

    /// <summary>Für den Dialog: wer zuständig sein kann und wie viele Wiedervorlagen ersetzt würden. Unsichtbare Dokumente zählen nicht mit.</summary>
    private static async Task<IResult> OptionsAsync(ReminderOptionsRequest request, ClaimsPrincipal principal, ObjectAccess access, DocumentReminders reminders,
        MyDocsDbContext db, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var ids = request.DocumentIds.Distinct().ToList();
        var documents = await Visible(caller, access, db).Where(d => ids.Contains(d.Id)).ToListAsync(ct);
        var links = await CleanupEndpoints.LinkedAsync(db, [.. documents.Select(d => d.Id)], ct);
        var audience = await reminders.AudienceAsync(ct);
        HashSet<Guid>? persons = null;
        foreach (var document in documents)
        {
            var viewers = audience.Of(document, links.GetValueOrDefault(document.Id) ?? []);
            if (persons is null)
            {
                persons = viewers;
            }
            else
            {
                persons.IntersectWith(viewers);
            }
        }

        return TypedResults.Ok(new ReminderOptionsDto([.. persons ?? []], documents.Count(d => d.ReminderOn is not null)));
    }

    /// <summary>Wiedervorlagen, deren Termin noch keinen offenen Vorgang hat, nach Datum.</summary>
    internal static async Task<List<PlannedReminderDto>> PlannedAsync(bool mine, DateOnly? until, Caller caller, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var query = Visible(caller, access, db).Where(d => d.ReminderOn != null);
        if (mine)
        {
            query = query.Where(d => d.ReminderPersonId == caller.PersonId);
        }

        if (until is { } last)
        {
            query = query.Where(d => d.ReminderOn <= last);
        }

        var documents = await query.OrderBy(d => d.ReminderOn).ThenBy(d => d.Title).ToListAsync(ct);
        var ids = documents.Select(d => d.Id).ToList();
        var open = (await db.Tasks.Where(t => t.DocumentId != null && ids.Contains(t.DocumentId.Value) && t.State != TaskStates.Done && t.State != TaskStates.Discarded)
            .Select(t => t.RuleKey).ToListAsync(ct)).ToHashSet();
        var objects = await FirstObjectsAsync(ids, caller, access, db, ct);
        var result = new List<PlannedReminderDto>();
        foreach (var document in documents.Where(d => !open.Contains(DocumentReminders.RuleOf(d.Id, d.ReminderOn!.Value))))
        {
            var item = objects.GetValueOrDefault(document.Id);
            result.Add(new PlannedReminderDto(document.Id, document.Title, DocumentNumbers.Format(document.Number),
                new DocumentReminderDto(document.ReminderOn!.Value, document.ReminderMonths, document.ReminderPersonId, document.ReminderNote),
                await DocumentEndpoints.CanEditAsync(document.Id, caller, access, db, ct), item?.Id, item?.Title, item?.TypeKey));
        }

        return result;
    }

    /// <summary>Je Dokument der erste Eintrag nach Titel, den der Aufrufer sieht.</summary>
    internal static async Task<Dictionary<Guid, DocObject>> FirstObjectsAsync(IReadOnlyCollection<Guid> documentIds, Caller caller, ObjectAccess access, MyDocsDbContext db, CancellationToken ct) =>
        documentIds.Count == 0 ? [] : (await (from l in db.DocumentObjects
                join o in access.Visible(caller) on l.ObjectId equals o.Id
                where documentIds.Contains(l.DocumentId)
                select new { l.DocumentId, Object = o }).ToListAsync(ct))
        .GroupBy(x => x.DocumentId).ToDictionary(g => g.Key, g => g.Select(x => x.Object).OrderBy(o => o.Title, StringComparer.CurrentCultureIgnoreCase).First());

    /// <summary>Offener Termin eines Dokuments für die Anzeige.</summary>
    internal static async Task<DocumentReminderDto?> ToDtoAsync(Document document, MyDocsDbContext db, CancellationToken ct)
    {
        if (document.ReminderOn is not { } on)
        {
            return null;
        }

        var rule = DocumentReminders.RuleOf(document.Id, on);
        return new DocumentReminderDto(on, document.ReminderMonths, document.ReminderPersonId, document.ReminderNote)
        {
            TaskOpen = await db.Tasks.AnyAsync(t => t.DocumentId == document.Id && t.RuleKey == rule && t.State != TaskStates.Done && t.State != TaskStates.Discarded, ct),
        };
    }

    private static IQueryable<Document> Visible(Caller caller, ObjectAccess access, MyDocsDbContext db)
    {
        var objects = access.Visible(caller).Select(o => o.Id);
        var inbox = db.Documents.Where(InboxAccess.VisibleTo(caller)).Select(d => d.Id);
        return db.Documents.Where(d => !d.IsDeleted && (inbox.Contains(d.Id) || db.DocumentObjects.Any(l => l.DocumentId == d.Id && objects.Contains(l.ObjectId))));
    }
}
