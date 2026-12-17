using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Tasks;

namespace MyDocs.Server.Infrastructure.Documents;

/// <summary>
/// Wiedervorlage von Dateien (266–269): Termin am Dokument setzen, am Stichtag einen Vorgang anlegen, nach dem Abschluss
/// den nächsten Termin ausrechnen. Wer zuständig sein kann, folgt den Rechten am Dokument.
/// </summary>
public sealed class DocumentReminders(MyDocsDbContext db, TimeProvider time)
{
    private sealed record Account(Guid PersonId, Guid UserId, bool IsMember);

    /// <summary>Konten und Freigaben, einmal geladen für beliebig viele Dokumente.</summary>
    public sealed class Audience
    {
        private readonly List<Account> _accounts;
        private readonly HashSet<(Guid ObjectId, Guid UserId)> _shares;

        internal Audience(IEnumerable<(Guid PersonId, Guid UserId, bool IsMember)> accounts, IEnumerable<(Guid ObjectId, Guid UserId)> shares)
        {
            _accounts = [.. accounts.Select(a => new Account(a.PersonId, a.UserId, a.IsMember))];
            _shares = [.. shares];
        }

        /// <summary>Personen mit Konto, die das Dokument sehen: im Posteingang nach dessen Regeln (142), sonst über einen seiner Einträge (100).</summary>
        public HashSet<Guid> Of(Document document, IEnumerable<DocObject> objects) =>
            document.InInbox
                ? [.. _accounts.Where(a => a.IsMember && (document.InboxPersonId is null || document.InboxPersonId == a.PersonId)).Select(a => a.PersonId)]
                : Of(objects);

        public HashSet<Guid> Of(IEnumerable<DocObject> objects)
        {
            var active = objects.Where(o => !o.IsDeleted).ToList();
            return [.. _accounts.Where(a => active.Any(o => Sees(a, o))).Select(a => a.PersonId)];
        }

        /// <summary>Erster Eintrag nach Titel, den die Person sieht.</summary>
        public DocObject? FirstFor(Guid personId, IEnumerable<DocObject> objects) =>
            _accounts.FirstOrDefault(a => a.PersonId == personId) is { } account
                ? objects.Where(o => !o.IsDeleted && Sees(account, o)).OrderBy(o => o.Title, StringComparer.CurrentCultureIgnoreCase).FirstOrDefault()
                : null;

        private bool Sees(Account account, DocObject item) =>
            item.OwnerPersonId is null || item.OwnerPersonId == account.PersonId || _shares.Contains((item.Id, account.UserId));
    }

    private DateOnly Today => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    public async Task<Audience> AudienceAsync(CancellationToken ct)
    {
        var members = await (from r in db.UserRoles join role in db.Roles on r.RoleId equals role.Id where role.Name == HouseholdRoles.Member select r.UserId).ToListAsync(ct);
        var persons = await db.Persons.Where(p => p.UserId != null && !p.IsDeleted).Select(p => new { p.Id, UserId = p.UserId!.Value }).ToListAsync(ct);
        var shares = await db.ObjectShares.Select(s => new { s.ObjectId, s.UserId }).ToListAsync(ct);
        return new Audience(persons.Select(p => (p.Id, p.UserId, members.Contains(p.UserId))), shares.Select(s => (s.ObjectId, s.UserId)));
    }

    /// <summary>Ein Termin, ein Vorgang: Der Schlüssel enthält das geplante Datum, auch wenn der Vorgang zurückgestellt ist.</summary>
    public static string RuleOf(Guid documentId, DateOnly on) => $"document:{documentId}:{on:yyyy-MM-dd}";

    /// <summary>Liegt nicht im Papierkorb, auch nicht über seine Einträge. Das Archiv zählt nicht als Papierkorb (268).</summary>
    public static bool IsActive(Document document, IEnumerable<DocObject> objects) => !document.IsDeleted && (document.InInbox || objects.Any(o => !o.IsDeleted));

    /// <summary>Setzt, ändert oder entfernt die Wiedervorlage, ohne zu speichern; liefert einen Fehlercode aus <see cref="DocumentErrors"/> oder null.</summary>
    /// <param name="viewers">Wer das Dokument sehen darf (<see cref="Audience"/>).</param>
    public async Task<string?> SetAsync(Document document, DocumentReminderRequest request, IReadOnlySet<Guid> viewers, Guid userId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(viewers);
        if (request.On is not { } on)
        {
            Clear(document);
            await DiscardAsync(document.Id, userId, ct);
            return null;
        }

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        var moved = document.ReminderOn != on;
        if (moved && on < Today)
        {
            return DocumentErrors.ReminderDate;
        }

        if (request.Months is < 1 or > DocumentReminderRules.MaxMonths || note?.Length > DocumentReminderRules.MaxNoteLength)
        {
            return DocumentErrors.ReminderInvalid;
        }

        if (request.PersonId is { } person && !viewers.Contains(person))
        {
            return DocumentErrors.ReminderPerson;
        }

        if (moved || document.ReminderMonths != request.Months)
        {
            document.ReminderStart = on;
        }

        (document.ReminderOn, document.ReminderMonths, document.ReminderPersonId, document.ReminderNote) = (on, request.Months, request.PersonId, note);
        if (moved)
        {
            await DiscardAsync(document.Id, userId, ct);
            return null;
        }

        // Gleicher Termin: Hinweis und Zuständigkeit gelten auch für den schon offenen Vorgang.
        var rule = RuleOf(document.Id, on);
        foreach (var task in await Open(document.Id).Where(t => t.RuleKey == rule).ToListAsync(ct))
        {
            task.ResponsiblePersonId = request.PersonId;
            (task.Title, task.TitleKey) = TitleOf(note);
        }

        return null;
    }

    /// <summary>Verwirft offene Vorgänge des Dokuments: neuer Termin, Wiedervorlage entfernt oder Papierkorb.</summary>
    public async Task DiscardAsync(Guid documentId, Guid userId, CancellationToken ct)
    {
        foreach (var task in await Open(documentId).ToListAsync(ct))
        {
            Discard(task, userId);
        }
    }

    /// <summary>
    /// Nach dem Erledigen oder Verwerfen: einmalig entfällt das Datum, mit Intervall kommt der nächste Termin. Gehört der
    /// Vorgang zu einem früheren Termin (wieder geöffnet), bleibt die Wiedervorlage, wie sie ist.
    /// </summary>
    public async Task ClosedAsync(WorkTask task, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(task);
        if (task.DocumentId is not { } id || await db.Documents.FirstOrDefaultAsync(d => d.Id == id, ct) is not { ReminderOn: { } on } document || task.RuleKey != RuleOf(id, on))
        {
            return;
        }

        if (document.ReminderMonths is { } months)
        {
            document.ReminderOn = DocumentReminderRules.Next(document.ReminderStart ?? on, on, months, Today);
        }
        else
        {
            Clear(document);
        }
    }

    /// <summary>
    /// Durchlauf des Wiedervorlage-Dienstes, ohne zu speichern: legt fällige Vorgänge an, verwirft die von Dokumenten im
    /// Papierkorb und gibt die Zuständigkeit weiter, wenn die Person das Dokument nicht mehr sieht.
    /// </summary>
    public async Task<int> RunAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var today = Today;
        var open = await db.Tasks.Where(t => t.DocumentId != null && t.State != TaskStates.Done && t.State != TaskStates.Discarded).ToListAsync(ct);
        var withTask = open.Select(t => t.DocumentId!.Value).Distinct().ToList();
        var documents = await db.Documents.Where(d => d.ReminderOn != null || withTask.Contains(d.Id)).ToListAsync(ct);
        if (documents.Count == 0)
        {
            return 0;
        }

        var links = await Api.CleanupEndpoints.LinkedAsync(db, [.. documents.Select(d => d.Id)], ct);
        var audience = await AudienceAsync(ct);
        var tasksOf = open.ToLookup(t => t.DocumentId!.Value);
        var changed = 0;
        foreach (var document in documents)
        {
            var objects = links.GetValueOrDefault(document.Id) ?? [];
            if (!IsActive(document, objects))
            {
                foreach (var task in tasksOf[document.Id])
                {
                    Discard(task, Guid.Empty);
                    changed++;
                }

                continue;
            }

            var viewers = audience.Of(document, objects);
            document.ReminderPersonId = Responsible(document.ReminderPersonId, document, objects, viewers);
            foreach (var task in tasksOf[document.Id])
            {
                task.ResponsiblePersonId = Responsible(task.ResponsiblePersonId, document, objects, viewers);
            }

            if (document.ReminderOn is { } on && on <= today && RuleOf(document.Id, on) is var rule && tasksOf[document.Id].All(t => t.RuleKey != rule))
            {
                var (title, key) = TitleOf(document.ReminderNote);
                db.Tasks.Add(new WorkTask
                {
                    Id = Guid.CreateVersion7(),
                    Kind = TaskKinds.Document,
                    Title = title,
                    TitleKey = key,
                    RuleKey = rule,
                    DocumentId = document.Id,
                    ResponsiblePersonId = document.ReminderPersonId,
                    // Aus dem Papierkorb zurück oder Server lange aus: Die Eskalation beginnt erst jetzt.
                    DueOn = today,
                    CreatedAt = now,
                    CreatedBy = Guid.Empty,
                });
                changed++;
            }
        }

        return changed;
    }

    private static Guid? Responsible(Guid? current, Document document, List<DocObject> objects, HashSet<Guid> viewers)
    {
        if (current is not { } person || viewers.Contains(person))
        {
            return current;
        }

        IEnumerable<Guid?> candidates = document.InInbox
            ? [document.InboxPersonId]
            : objects.Where(o => !o.IsDeleted).OrderBy(o => o.Title, StringComparer.CurrentCultureIgnoreCase).SelectMany(o => new[] { o.ResponsiblePersonId, o.OwnerPersonId });
        return candidates.FirstOrDefault(c => c is { } candidate && viewers.Contains(candidate));
    }

    private IQueryable<WorkTask> Open(Guid documentId) =>
        db.Tasks.Where(t => t.DocumentId == documentId && t.State != TaskStates.Done && t.State != TaskStates.Discarded);

    private void Discard(WorkTask task, Guid userId)
    {
        task.State = TaskStates.Discarded;
        task.WaitUntil = null;
        task.ClosedAt = time.GetUtcNow();
        task.ClosedBy = userId;
    }

    private static void Clear(Document document) =>
        (document.ReminderOn, document.ReminderMonths, document.ReminderStart, document.ReminderPersonId, document.ReminderNote) = (null, null, null, null, null);

    private static (string Title, string? Key) TitleOf(string? note) => note is null ? ("Datei wieder ansehen", "document") : (note, null);
}
