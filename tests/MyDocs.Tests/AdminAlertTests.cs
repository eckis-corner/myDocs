using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Alerts;
using MyDocs.Server.Infrastructure.Backup;
using MyDocs.Server.Infrastructure.Inbox;
using MyDocs.Server.Infrastructure.Mail;
using MyDocs.Shared.Admin;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Notifications;

namespace MyDocs.Tests;

/// <summary>Meldungen an Administratoren (238): Verarbeitung, Mail-Eingang, Mailversand, Sicherung.</summary>
public sealed class AdminAlertTests(ServerFixture server) : IClassFixture<ServerFixture>
{
    private const string Topic = "mydocs-admin-alerts-test";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<int> CheckAsync() => server.Services.GetRequiredService<AdminAlertService>().CheckAsync(Ct);

    private async Task<HttpClient> AdminAsync()
    {
        var admin = await TestAccounts.AdminAsync(server);
        var settings = new AdminSettingsDto
        {
            PublicUrl = "https://mydocs.example.test",
            Smtp = new SmtpSettingsDto { Host = "smtp.example.test", Port = 587, FromAddress = "mydocs@example.test" },
            Ntfy = new NtfySettingsDto { ServerUrl = "https://ntfy.example.test" },
            Imap = new ImapSettingsDto { Host = "imap.example.test", Username = "dokumente@example.test", Password = "geheim" },
        };
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync("/api/admin/settings", settings, Ct)).StatusCode);
        var own = new NotificationSettingsRequest(MailLanguages.German, null, Topic);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync("/api/account/notifications", own, Ct)).StatusCode);
        // Jeder Test für sich: keine alten Meldungen, keine Sicherungen, die durch vorgestellte Uhren veralten.
        await InDbAsync(db => db.AdminAlerts.ExecuteDeleteAsync(Ct));
        var backup = server.Services.GetRequiredService<BackupService>();
        if (Directory.Exists(backup.Directory))
        {
            foreach (var file in Directory.GetFiles(backup.Directory))
            {
                File.Delete(file);
            }
        }

        server.Mail.Sent.Clear();
        server.Push.Sent.Clear();
        return admin;
    }

    private async Task InDbAsync(Func<MyDocsDbContext, Task> action)
    {
        using var scope = server.Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<MyDocsDbContext>());
    }

    /// <summary>Bestehende Meldungen direkt aus der Datenbank: Wer die Uhr vorstellt, verliert die Sitzung.</summary>
    private async Task<List<AdminAlertDto>> AlertsAsync()
    {
        using var scope = server.Services.CreateScope();
        return await AdminAlertService.ActiveAsync(scope.ServiceProvider.GetRequiredService<MyDocsDbContext>(), Ct);
    }

    private async Task<List<SentMail>> MailsAsync(string subject)
    {
        await server.Services.GetRequiredService<MailOutboxService>().ProcessOnceAsync(Ct);
        return [.. server.Mail.Sent.Where(m => m.Subject == subject)];
    }

    private Task AddFailedJobAsync() => InDbAsync(async db =>
    {
        var now = server.Clock.GetUtcNow();
        var hash = Convert.ToHexStringLower(Guid.NewGuid().ToByteArray()) + Convert.ToHexStringLower(Guid.NewGuid().ToByteArray());
        db.Blobs.Add(new Blob { Hash = hash, WrappedKey = [1], Size = 1, RefCount = 1, CreatedAt = now });
        db.ProcessingJobs.Add(new ProcessingJob
        {
            SourceHash = hash,
            FileName = "Kontoauszug-geheim.pdf", State = ProcessingStates.Failed, Attempts = 6, Error = "kaputt", CreatedAt = now, NextAttemptAt = now,
        });
        await db.SaveChangesAsync(Ct);
    });

    [Fact]
    public async Task FailedProcessingReachesAdminsOnceAndClearsWhenSolved()
    {
        using var admin = await AdminAsync();
        using var member = await TestAccounts.CreateAsync(server, admin, "mitglied-alerts@example.test", "Mitglied", HouseholdRoles.Member);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/admin/alerts", Ct)).StatusCode);

        await AddFailedJobAsync();
        Assert.Equal(1, await CheckAsync());
        var mail = Assert.Single(await MailsAsync("myDocs: Verarbeitung fehlgeschlagen"));
        Assert.Equal(ServerFixture.AdminEmail, mail.To);
        Assert.Contains("1 Dateien konnten nicht verarbeitet werden.", mail.Text, StringComparison.Ordinal);
        Assert.Contains("https://mydocs.example.test/admin?tab=processing", mail.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Kontoauszug", mail.Text, StringComparison.Ordinal);
        var push = Assert.Single(server.Push.Sent);
        Assert.Equal((Topic, "Verarbeitung fehlgeschlagen"), (push.Topic, push.Message));

        var alert = Assert.Single((await admin.GetFromJsonAsync<List<AdminAlertDto>>("/api/admin/alerts", Ct))!);
        Assert.Equal((AdminAlertKinds.Processing, 1), (alert.Kind, alert.Count));

        // Dieselbe Art meldet sich nicht gleich wieder, auch nicht mit Neuem; nach 24 Stunden nur mit Neuem.
        Assert.Equal(0, await CheckAsync());
        await AddFailedJobAsync();
        Assert.Equal(0, await CheckAsync());
        server.Clock.Advance(TimeSpan.FromHours(25));
        Assert.Equal(1, await CheckAsync());
        server.Clock.Advance(TimeSpan.FromHours(25));
        Assert.Equal(0, await CheckAsync());
        Assert.Equal(2, (await MailsAsync("myDocs: Verarbeitung fehlgeschlagen")).Count);

        await InDbAsync(db => db.ProcessingJobs.Where(j => j.State == ProcessingStates.Failed)
            .ExecuteUpdateAsync(s => s.SetProperty(j => j.State, ProcessingStates.Done), Ct));
        Assert.Equal(0, await CheckAsync());
        Assert.Empty(await AlertsAsync());
        await InDbAsync(async db =>
        {
            Assert.Equal(2, await db.AuditLog.CountAsync(a => a.Action == AuditActions.AdminAlert && a.Details == AdminAlertKinds.Processing, Ct));
            Assert.True(await db.AuditLog.AnyAsync(a => a.Action == AuditActions.AdminAlertResolved && a.Details == AdminAlertKinds.Processing, Ct));
        });
    }

    [Fact]
    public async Task AMailboxThatStaysUnreachableIsReportedAfterThirtyMinutes()
    {
        using var admin = await AdminAsync();
        var intake = server.Services.GetRequiredService<MailIntakeService>();
        server.Mailbox.Failure = new IOException("Anmeldung bei imap.example.test abgelehnt");
        try
        {
            await Assert.ThrowsAsync<IOException>(() => intake.ProcessOnceAsync(Ct));
            Assert.Equal(0, await CheckAsync());

            server.Clock.Advance(TimeSpan.FromMinutes(31));
            await Assert.ThrowsAsync<IOException>(() => intake.ProcessOnceAsync(Ct));
            Assert.Equal(1, await CheckAsync());
            var mail = Assert.Single(await MailsAsync("myDocs: Mail-Eingang gestört"));
            Assert.Contains("Fehler: Anmeldung bei imap.example.test abgelehnt", mail.Text, StringComparison.Ordinal);
        }
        finally
        {
            server.Mailbox.Failure = null;
        }

        await intake.ProcessOnceAsync(Ct);
        Assert.Equal(0, await CheckAsync());
        Assert.DoesNotContain(await AlertsAsync(), a => a.Kind == AdminAlertKinds.MailIntake);
    }

    [Fact]
    public async Task UndeliverableMailsAreReportedWithoutRecipientAndNotAboutThemselves()
    {
        using var admin = await AdminAsync();
        await InDbAsync(async db =>
        {
            var now = server.Clock.GetUtcNow();
            db.MailOutbox.Add(new MailOutboxEntry
            {
                Id = Guid.CreateVersion7(), Recipient = "bea@example.test", Template = MailTemplate.Digest, CreatedAt = now, NextAttemptAt = now,
                Attempts = MailOutboxService.MaxAttempts, FailedAt = now, LastError = "5.1.1 <bea@example.test>: Recipient address rejected",
            });
            // Eine gescheiterte Meldung zählt nicht, sonst meldete sich ein kaputter Versand immer wieder über sich selbst.
            db.MailOutbox.Add(new MailOutboxEntry
            {
                Id = Guid.CreateVersion7(), Recipient = ServerFixture.AdminEmail, Template = MailTemplate.AdminAlert, CreatedAt = now, NextAttemptAt = now,
                Attempts = MailOutboxService.MaxAttempts, FailedAt = now, LastError = "kaputt",
            });
            await db.SaveChangesAsync(Ct);
        });

        Assert.Equal(1, await CheckAsync());
        var alert = Assert.Single((await admin.GetFromJsonAsync<List<AdminAlertDto>>("/api/admin/alerts", Ct))!, a => a.Kind == AdminAlertKinds.Mail);
        Assert.Equal(1, alert.Count);
        Assert.Equal("5.1.1 <…>: Recipient address rejected", alert.Detail);
        var mail = Assert.Single(await MailsAsync("myDocs: Mails nicht zustellbar"));
        Assert.DoesNotContain("bea@", mail.Text, StringComparison.Ordinal);

        // Nach 24 Stunden ohne neue Fehler ist das Problem erledigt.
        server.Clock.Advance(TimeSpan.FromHours(25));
        await CheckAsync();
        Assert.DoesNotContain(await AlertsAsync(), a => a.Kind == AdminAlertKinds.Mail);
    }

    [Fact]
    public async Task ABackupOlderThanTwoDaysIsReportedWithALinkToTheBackupPage()
    {
        using var admin = await AdminAsync();
        var backup = server.Services.GetRequiredService<BackupService>();
        Directory.CreateDirectory(backup.Directory);
        var old = server.Clock.GetUtcNow().AddDays(-3).UtcDateTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var path = Path.Combine(backup.Directory, $"mydocs-{old}{BackupFormat.FileExtension}");
        await File.WriteAllBytesAsync(path, [1, 2, 3], Ct);
        try
        {
            Assert.Equal(1, await CheckAsync());
            var mail = Assert.Single(await MailsAsync("myDocs: Sicherung fehlgeschlagen"));
            Assert.Contains("https://mydocs.example.test/admin?tab=backup", mail.Text, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
