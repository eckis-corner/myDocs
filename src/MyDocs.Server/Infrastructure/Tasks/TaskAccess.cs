using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Inbox;
using MyDocs.Server.Infrastructure.Objects;

namespace MyDocs.Server.Infrastructure.Tasks;

/// <summary>
/// Rechte an Vorgängen: Ein Vorgang ohne Objekt gehört dem Haushalt (alle sehen ihn, Mitglieder ändern ihn). Ein
/// Vorgang mit Objekten ist nur sichtbar, wenn alle seine Objekte sichtbar sind, damit er nichts über fremde private
/// Einträge verrät; ändern darf, wer eines davon bearbeiten darf. Die Wiedervorlage einer Datei (268) folgt den Rechten
/// des Dokuments; erledigen darf sie auch die zuständige Person.
/// </summary>
public sealed class TaskAccess(MyDocsDbContext db, ObjectAccess objects)
{
    public IQueryable<WorkTask> Visible(Caller caller)
    {
        var visible = objects.Visible(caller).Select(o => o.Id);
        var person = caller.PersonId;
        // „Posteingang abarbeiten“ für einen privaten Posteingang sieht nur seine Person (142).
        var inbox = db.Documents.Where(InboxAccess.VisibleTo(caller)).Select(d => d.Id);
        return db.Tasks.Where(t => db.TaskObjects.Where(l => l.TaskId == t.Id).All(l => visible.Contains(l.ObjectId))
            && (t.Kind != MyDocs.Shared.Tasks.TaskKinds.Inbox || t.ResponsiblePersonId == null || t.ResponsiblePersonId == person)
            && (t.DocumentId == null || inbox.Contains(t.DocumentId.Value) || db.DocumentObjects.Any(l => l.DocumentId == t.DocumentId && visible.Contains(l.ObjectId))));
    }

    /// <summary>Status, Zurückstellen und Kommentare: wer ändern darf, bei einer Wiedervorlage auch die zuständige Person (268). Sichtbar muss der Vorgang schon sein.</summary>
    public async Task<bool> CanCloseAsync(Caller caller, WorkTask task, CancellationToken ct) =>
        IsResponsibleForDocument(caller, task) || await CanEditAsync(caller, task, ct);

    public static bool IsResponsibleForDocument(Caller caller, WorkTask task) =>
        task.DocumentId is not null && task.ResponsiblePersonId is not null && task.ResponsiblePersonId == caller.PersonId;

    public async Task<bool> CanEditAsync(Caller caller, WorkTask task, CancellationToken ct)
    {
        if (task.DocumentId is { } document)
        {
            return await Api.DocumentEndpoints.CanEditAsync(document, caller, objects, db, ct);
        }

        var linked = await db.TaskObjects.Where(l => l.TaskId == task.Id).Select(l => l.ObjectId).ToListAsync(ct);
        if (linked.Count == 0)
        {
            return caller.IsMember && (task.Kind != MyDocs.Shared.Tasks.TaskKinds.Inbox || task.ResponsiblePersonId == null || task.ResponsiblePersonId == caller.PersonId);
        }

        foreach (var item in await objects.Visible(caller).Where(o => linked.Contains(o.Id)).ToListAsync(ct))
        {
            if (await objects.CanEditAsync(caller, item, ct))
            {
                return true;
            }
        }

        return false;
    }
}
