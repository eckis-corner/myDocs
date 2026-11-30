using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Backup;
using MyDocs.Server.Infrastructure.Inbox;
using MyDocs.Server.Infrastructure.Mail;
using MyDocs.Server.Infrastructure.Notifications;
using MyDocs.Server.Infrastructure.Settings;
using MyDocs.Shared.Admin;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;

namespace MyDocs.Server.Infrastructure.Alerts;

/// <summary>
/// Meldungen an Administratoren (238): prüft alle 5 Minuten Sicherung, Mailversand, Mail-Eingang und Verarbeitung.
/// Ein neues Problem geht sofort per Mail und Push an alle Administratoren; dieselbe Art meldet sich erst wieder, wenn
/// sie behoben war, oder frühestens nach 24 Stunden, wenn Neues dazukam. Solange es besteht, zeigt die App ein
/// Hinweisband. Mails und Push nennen keine Inhalte, Dateinamen oder Empfänger.
/// </summary>
public sealed partial class AdminAlertService(
    IServiceScopeFactory scopes, BackupService backup, MailIntakeService intake, TimeProvider time, ILogger<AdminAlertService> logger) : BackgroundService
{
    /// <summary>So lange darf das Postfach gestört sein, bevor es eine Meldung gibt.</summary>
    public static readonly TimeSpan IntakeGrace = TimeSpan.FromMinutes(30);

    /// <summary>Ohne neue Sicherung so lange gilt die Sicherung als ausgefallen.</summary>
    public static readonly TimeSpan BackupOverdue = TimeSpan.FromDays(2);

    /// <summary>Frühestens nach dieser Zeit meldet sich dieselbe Art wieder, und nur mit Neuem.</summary>
    public static readonly TimeSpan Repeat = TimeSpan.FromHours(24);

    /// <summary>So viele Fehlversuche, bis eine Mail als hängend gilt (gut 20 Minuten).</summary>
    public const int StuckAttempts = 3;

    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);
    private readonly SemaphoreSlim _gate = new(1, 1);

    private sealed record Observation(bool Active, int Count, string? Detail);

    public override void Dispose()
    {
        _gate.Dispose();
        base.Dispose();
    }

    /// <summary>Bestehende Probleme für das Hinweisband.</summary>
    public static async Task<List<AdminAlertDto>> ActiveAsync(MyDocsDbContext db, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        var alerts = await db.AdminAlerts.ToListAsync(ct);
        return [.. alerts.OrderBy(a => a.Since).Select(a => new AdminAlertDto(a.Kind, a.Since, a.Count, a.Detail))];
    }

    /// <summary>Ein Durchlauf; liefert die Zahl der Arten, die jetzt gemeldet wurden.</summary>
    public async Task<int> CheckAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var services = scope.ServiceProvider;
            var db = services.GetRequiredService<MyDocsDbContext>();
            var audit = services.GetRequiredService<AuditLog>();
            var now = time.GetUtcNow();
            var stored = await db.AdminAlerts.ToDictionaryAsync(a => a.Kind, StringComparer.Ordinal, ct);
            var due = new List<AdminAlert>();
            foreach (var kind in AdminAlertKinds.All)
            {
                var observed = await ObserveAsync(db, kind, now, ct);
                stored.TryGetValue(kind, out var alert);
                if (!observed.Active)
                {
                    if (alert is not null)
                    {
                        db.AdminAlerts.Remove(alert);
                        audit.Add(AuditActions.AdminAlertResolved, Guid.Empty, details: kind);
                    }

                    continue;
                }

                if (alert is null)
                {
                    alert = new AdminAlert { Kind = kind, Since = now, Count = observed.Count, Detail = Shorten(observed.Detail) };
                    db.AdminAlerts.Add(alert);
                    due.Add(alert);
                    continue;
                }

                alert.Count = observed.Count;
                alert.Detail = Shorten(observed.Detail) ?? alert.Detail;
                if (now - alert.NotifiedAt >= Repeat && alert.Count > alert.NotifiedCount)
                {
                    due.Add(alert);
                }
            }

            if (due.Count > 0)
            {
                await NotifyAsync(services, db, audit, due, now, ct);
            }

            await db.SaveChangesAsync(ct);
            return due.Count;
        }
        finally
        {
            _gate.Release();
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Erst nach dem Start der übrigen Dienste prüfen, dann alle 5 Minuten.
        while (await WaitAsync(stoppingToken))
        {
            try
            {
                await CheckAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is DbUpdateException or InvalidOperationException or Npgsql.NpgsqlException)
            {
                LogFailed(logger, exception);
            }
        }
    }

    private async Task<bool> WaitAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(Interval, time, ct);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private async Task<Observation> ObserveAsync(MyDocsDbContext db, string kind, DateTimeOffset now, CancellationToken ct)
    {
        switch (kind)
        {
            case AdminAlertKinds.Backup:
            {
                // Fehlgeschlagener Lauf, oder schon länger keine Sicherung mehr (etwa weil der Ordner voll ist).
                var items = backup.Configured ? backup.List() : [];
                var newest = items.Count > 0 ? items[0] : null;
                var overdue = newest is not null && now - newest.CreatedAt > BackupOverdue;
                return new Observation(backup.LastErrorAt is not null || overdue, backup.Failures, backup.LastError);
            }

            case AdminAlertKinds.Mail:
            {
                // Aufgegebene Mails der letzten 24 Stunden und Mails, die gerade nicht durchgehen. Meldungen an
                // Administratoren zählen nicht mit, sonst meldete sich ein kaputter Versand über sich selbst.
                var since = now - Repeat;
                var mails = db.MailOutbox.Where(m => m.Template != MailTemplate.AdminAlert);
                var recent = await mails.CountAsync(m => m.FailedAt != null && m.FailedAt > since, ct);
                var stuck = await mails.CountAsync(m => m.SentAt == null && m.FailedAt == null && m.Attempts >= StuckAttempts, ct);
                if (recent + stuck == 0)
                {
                    return new Observation(false, 0, null);
                }

                var failed = await mails.CountAsync(m => m.FailedAt != null, ct);
                var error = await mails.Where(m => m.SentAt == null && m.LastError != null && m.LastError != MailOutboxService.NotConfigured)
                    .OrderByDescending(m => m.FailedAt ?? m.NextAttemptAt).Select(m => m.LastError).FirstOrDefaultAsync(ct);
                return new Observation(true, failed + stuck, error);
            }

            case AdminAlertKinds.MailIntake:
                return new Observation(intake.FailingSince is { } failingSince && now - failingSince >= IntakeGrace, intake.Failures, intake.LastError);

            case AdminAlertKinds.Processing:
            {
                var failed = await db.ProcessingJobs.CountAsync(j => j.State == ProcessingStates.Failed, ct);
                return new Observation(failed > 0, failed, null);
            }

            default:
                return new Observation(false, 0, null);
        }
    }

    private async Task NotifyAsync(IServiceProvider services, MyDocsDbContext db, AuditLog audit, List<AdminAlert> due, DateTimeOffset now, CancellationToken ct)
    {
        var settings = services.GetRequiredService<SettingsStore>();
        var stored = await settings.GetAsync(ct);
        var mail = SettingsStore.IsMailConfigured(stored);
        var ntfy = SettingsStore.IsNtfyConfigured(stored);
        var outbox = services.GetRequiredService<MailOutbox>();
        var push = services.GetRequiredService<IPushSender>();
        var admins = await AdminsAsync(db, now, ct);
        foreach (var alert in due)
        {
            alert.NotifiedAt = now;
            alert.NotifiedCount = alert.Count;
            audit.Add(AuditActions.AdminAlert, Guid.Empty, details: alert.Kind);
            var link = Notifier.Link(stored.PublicUrl, AdminAlertKinds.Page(alert.Kind));
            foreach (var admin in admins)
            {
                var language = admin.Language;
                var problem = MailTexts.Phrase($"AdminAlert_{alert.Kind}", language) ?? alert.Kind;
                if (mail)
                {
                    outbox.Enqueue(admin, MailTemplate.AdminAlert, new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["problem"] = problem,
                        ["detail"] = Describe(alert, language),
                        ["since"] = TimeZoneInfo.ConvertTime(alert.Since, time.LocalTimeZone).ToString("g", MailTexts.Culture(language)),
                        ["link"] = link,
                    });
                }

                if (ntfy && admin.NtfyTopic is { } topic)
                {
                    // Push nur mit der Art des Problems: ntfy-Themen liest jeder, der ihren Namen kennt.
                    var title = MailTexts.Phrase("Push_adminAlert_title", language) ?? "myDocs";
                    try
                    {
                        await push.SendAsync(topic, title, problem, link.Length == 0 ? null : link, ct);
                    }
                    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException)
                    {
                        LogPushFailed(logger, admin.Id, exception.Message);
                    }
                }
            }

            LogAlert(logger, alert.Kind, alert.Count);
        }
    }

    /// <summary>Aktive Administratoren mit bestätigtem zweitem Faktor und Mailadresse.</summary>
    private static async Task<List<AppUser>> AdminsAsync(MyDocsDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var role = await db.Roles.Where(r => r.Name == Roles.Admin).Select(r => r.Id).FirstOrDefaultAsync(ct);
        var ids = await db.UserRoles.Where(r => r.RoleId == role).Select(r => r.UserId).ToListAsync(ct);
        return await db.Users.Where(u => ids.Contains(u.Id) && u.TwoFactorEnabled && u.Email != null && (u.LockoutEnd == null || u.LockoutEnd < now))
            .ToListAsync(ct);
    }

    private static string Describe(AdminAlert alert, string language)
    {
        var culture = MailTexts.Culture(language);
        var count = alert.Count.ToString(CultureInfo.InvariantCulture);
        var text = alert.Kind == AdminAlertKinds.Processing
            ? string.Format(culture, MailTexts.Phrase("AdminAlert_processing_count", language) ?? "{0}", count)
            : string.Empty;
        if (alert.Detail is { Length: > 0 } detail)
        {
            text = string.Format(culture, MailTexts.Phrase("AdminAlert_error", language) ?? "{0}", detail);
        }

        return text;
    }

    /// <summary>Gekürzt und ohne Mailadressen (Fehler des Mailservers nennen oft den Empfänger).</summary>
    private static string? Shorten(string? text)
    {
        if (text is null)
        {
            return null;
        }

        text = MailAddress().Replace(text, "…");
        return text.Length > 300 ? text[..300] : text;
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"[^\s<>""'(),;:]+@[^\s<>""'(),;:]+")]
    private static partial System.Text.RegularExpressions.Regex MailAddress();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Meldung an Administratoren: {Kind} ({Count}).")]
    private static partial void LogAlert(ILogger logger, string kind, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Push an Administrator {UserId} nicht verschickt: {Error}")]
    private static partial void LogPushFailed(ILogger logger, Guid userId, string error);

    [LoggerMessage(Level = LogLevel.Error, Message = "Prüfung für Meldungen an Administratoren fehlgeschlagen.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
