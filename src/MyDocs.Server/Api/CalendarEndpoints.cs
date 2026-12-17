using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Documents;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Objects;
using MyDocs.Shared.Payments;
using MyDocs.Shared.Tasks;

namespace MyDocs.Server.Api;

/// <summary>
/// Kalender-Abo (263): Termine der eigenen Verträge als iCalendar unter einer geheimen Adresse, die Kalender-Apps ohne
/// Anmeldung abrufen. Im eigenen Konto: anlegen, erneuern, einstellen und abschalten.
/// </summary>
internal static class CalendarEndpoints
{
    private const string Prefix = "/calendar";

    public static IEndpointRouteBuilder MapCalendarEndpoints(this IEndpointRouteBuilder app)
    {
        var account = app.MapGroup("/api/account/calendar").RequireAuthorization();
        account.MapGet("", async (ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct) =>
            TypedResults.Ok(ToDto(await FindAsync(db, (await access.CallerAsync(principal, ct)).UserId, ct))));
        account.MapPost("", RenewAsync);
        account.MapPut("", OptionsAsync);
        account.MapDelete("", DeleteAsync);
        app.MapGet(Prefix + "/{token}.ics", FeedAsync).AllowAnonymous();
        return app;
    }

    /// <summary>Für das Protokoll der Anfragen: Die geheime Adresse erscheint nie im Log.</summary>
    public static string MaskPath(string path) => path.StartsWith(Prefix + "/", StringComparison.OrdinalIgnoreCase) ? Prefix + "/…" : path;

    private static Task<CalendarFeed?> FindAsync(MyDocsDbContext db, Guid userId, CancellationToken ct) => db.CalendarFeeds.FirstOrDefaultAsync(f => f.UserId == userId, ct);

    private static CalendarFeedDto ToDto(CalendarFeed? feed, string? url = null) => feed is null
        ? new CalendarFeedDto(false, null, new CalendarFeedOptions())
        : new CalendarFeedDto(true, feed.CreatedAt, new CalendarFeedOptions(feed.Cancellations, feed.Ends, feed.Debits, feed.Reminders), url);

    /// <summary>Neue Adresse; eine bestehende gilt danach nicht mehr. Die Einstellungen bleiben.</summary>
    private static async Task<IResult> RenewAsync(ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, AuditLog audit, HttpRequest request, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await FindAsync(db, caller.UserId, ct) is not { } feed)
        {
            feed = new CalendarFeed { UserId = caller.UserId };
            db.CalendarFeeds.Add(feed);
        }

        var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        feed.TokenHash = Hash(token);
        feed.CreatedAt = access.Now;
        audit.Add(AuditActions.CalendarCreated, caller.UserId, caller.PersonId);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(ToDto(feed, $"{MyLifeEndpoints.InstanceUrl(request)}{Prefix[1..]}/{token}.ics"));
    }

    private static async Task<IResult> OptionsAsync(CalendarFeedOptions options, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var feed = await FindAsync(db, (await access.CallerAsync(principal, ct)).UserId, ct);
        if (feed is not null)
        {
            (feed.Cancellations, feed.Ends, feed.Debits, feed.Reminders) = (options.Cancellations, options.Ends, options.Debits, options.Reminders);
            await db.SaveChangesAsync(ct);
        }

        return TypedResults.Ok(ToDto(feed));
    }

    private static async Task<IResult> DeleteAsync(ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, AuditLog audit, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await FindAsync(db, caller.UserId, ct) is { } feed)
        {
            db.CalendarFeeds.Remove(feed);
            audit.Add(AuditActions.CalendarRevoked, caller.UserId, caller.PersonId);
            await db.SaveChangesAsync(ct);
        }

        return TypedResults.NoContent();
    }

    private static async Task<IResult> FeedAsync(string token, ObjectAccess access, DocumentReminders reminders, MyDocsDbContext db, HttpRequest request, HttpResponse response, CancellationToken ct)
    {
        // Die Rechte gelten bei jedem Abruf neu; gesperrte und gelöschte Konten bekommen nichts.
        var hash = Hash(token);
        if (await db.CalendarFeeds.AsNoTracking().FirstOrDefaultAsync(f => f.TokenHash == hash, ct) is not { } feed
            || await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == feed.UserId, ct) is not { } user || user.LockoutEnd > access.Now
            || await db.Persons.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == feed.UserId && !p.IsDeleted, ct) is not { } person)
        {
            return TypedResults.NotFound();
        }

        var contracts = await access.Visible(new Caller(user.Id, person.Id, false)).AsNoTracking()
            .Where(o => o.TypeKey == ContractTerms.TypeKey && (o.ResponsiblePersonId == person.Id || o.OwnerPersonId == person.Id)).ToListAsync(ct);
        var reminded = contracts.Where(o => o.ReminderWeeks is not null).Select(o => o.Id).ToHashSet();
        var events = PaymentCalendar.Events(contracts.Select(ObjectEndpoints.Summary), access.Today).Where(e => e.ExactDay && e.Kind switch
        {
            PaymentEventKind.CancelBy => feed.Cancellations && reminded.Contains(e.Item.Id),
            PaymentEventKind.End => feed.Ends,
            _ => feed.Debits,
        });
        response.Headers.CacheControl = "private, no-store";
        var english = user.Language == "en";
        var entries = events.Select(e => Entry(e, english)).ToList();
        if (feed.Reminders)
        {
            entries.AddRange(await RemindersAsync(person.Id, english, reminders, db, ct));
        }

        return TypedResults.Text(Write(entries, feed.Reminders, english, MyLifeEndpoints.InstanceUrl(request), access.Now), "text/calendar", Encoding.UTF8);
    }

    /// <summary>Ein Termin im Kalender; <paramref name="Path"/> ist die Seite in myDocs.</summary>
    private sealed record CalendarEntry(string Uid, DateOnly Date, string Summary, string Path);

    private static CalendarEntry Entry(PaymentEvent item, bool english)
    {
        var date = item.Date!.Value;
        var title = item.Item.Title;
        var summary = item.Kind switch
        {
            PaymentEventKind.CancelBy => english ? $"Last day to cancel: {title}" : $"Letzter Kündigungstag: {title}",
            PaymentEventKind.End => english ? $"Contract ends: {title}" : $"Vertrag endet: {title}",
            _ => $"{title}: {item.Amount.ToString("N2", CultureInfo.GetCultureInfo(english ? "en-GB" : "de-DE"))} €",
        };
        return new CalendarEntry(string.Create(CultureInfo.InvariantCulture, $"{item.Item.Id}-{item.Kind}-{date:yyyyMMdd}"), date, summary, $"object/{item.Item.Id}");
    }

    /// <summary>
    /// Wiedervorlagen von Dateien (269), für die die Person zuständig ist und die sie noch sehen darf. Ein zurückgestellter
    /// Vorgang steht an seinem neuen Tag; die Kennung bleibt, damit der Termin im Kalender wandert.
    /// </summary>
    private static async Task<List<CalendarEntry>> RemindersAsync(Guid person, bool english, DocumentReminders reminders, MyDocsDbContext db, CancellationToken ct)
    {
        var documents = await db.Documents.AsNoTracking().Where(d => d.ReminderOn != null && d.ReminderPersonId == person && !d.IsDeleted).ToListAsync(ct);
        var ids = documents.Select(d => d.Id).ToList();
        var links = await CleanupEndpoints.LinkedAsync(db, ids, ct);
        var tasks = await db.Tasks.AsNoTracking().Where(t => t.DocumentId != null && ids.Contains(t.DocumentId.Value) && t.State != TaskStates.Done && t.State != TaskStates.Discarded).ToListAsync(ct);
        var audience = await reminders.AudienceAsync(ct);
        var result = new List<CalendarEntry>();
        foreach (var document in documents)
        {
            var objects = links.GetValueOrDefault(document.Id) ?? [];
            if (!DocumentReminders.IsActive(document, objects) || !audience.Of(document, objects).Contains(person))
            {
                continue;
            }

            var on = document.ReminderOn!.Value;
            var task = tasks.FirstOrDefault(t => t.RuleKey == DocumentReminders.RuleOf(document.Id, on));
            var title = document.ReminderNote is { } note ? $"{document.Title} – {note}" : document.Title;
            result.Add(new CalendarEntry(string.Create(CultureInfo.InvariantCulture, $"{document.Id}-Reminder-{on:yyyyMMdd}"), task is null ? on : task.WaitUntil ?? task.DueOn ?? on,
                english ? $"Follow-up: {title}" : $"Wiedervorlage: {title}",
                audience.FirstFor(person, objects) is { } item ? $"object/{item.Id}" : $"inbox?document={document.Id}"));
        }

        return result;
    }

    /// <summary>Ganztägige Termine ohne Alarm nach RFC 5545.</summary>
    private static string Write(IEnumerable<CalendarEntry> events, bool withReminders, bool english, string instance, DateTimeOffset now)
    {
        var text = new StringBuilder();
        void Line(string line)
        {
            // Höchstens 75 Byte je Zeile; die Fortsetzung beginnt mit einem Leerzeichen.
            var bytes = 0;
            foreach (var rune in line.EnumerateRunes())
            {
                if (bytes + rune.Utf8SequenceLength > 74)
                {
                    text.Append("\r\n ");
                    bytes = 1;
                }

                text.Append(rune.ToString());
                bytes += rune.Utf8SequenceLength;
            }

            text.Append("\r\n");
        }

        Line("BEGIN:VCALENDAR");
        Line("VERSION:2.0");
        Line("PRODID:-//myDocs//DE");
        Line($"X-WR-CALNAME:{(withReminders ? "myDocs" : english ? "myDocs contracts" : "myDocs Verträge")}");
        Line("REFRESH-INTERVAL;VALUE=DURATION:PT12H");
        foreach (var item in events.OrderBy(e => e.Date))
        {
            Line("BEGIN:VEVENT");
            Line(string.Create(CultureInfo.InvariantCulture, $"UID:{item.Uid}@mydocs"));
            Line(string.Create(CultureInfo.InvariantCulture, $"DTSTAMP:{now.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}"));
            Line(string.Create(CultureInfo.InvariantCulture, $"DTSTART;VALUE=DATE:{item.Date:yyyyMMdd}"));
            Line(string.Create(CultureInfo.InvariantCulture, $"DTEND;VALUE=DATE:{item.Date.AddDays(1):yyyyMMdd}"));
            Line($"SUMMARY:{Escape(item.Summary)}");
            Line($"URL:{instance}{item.Path}");
            Line("TRANSP:TRANSPARENT");
            Line("END:VEVENT");
        }

        Line("END:VCALENDAR");
        return text.ToString();
    }

    private static string Escape(string text) => text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace(";", @"\;", StringComparison.Ordinal)
        .Replace(",", "\\,", StringComparison.Ordinal).ReplaceLineEndings(" ");

    private static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));
}
