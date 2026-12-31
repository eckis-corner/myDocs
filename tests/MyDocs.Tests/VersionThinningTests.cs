using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Documents;
using MyDocs.Shared.Admin;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Objects;

namespace MyDocs.Tests;

/// <summary>Ausdünnen alter Versionen (27, 250).</summary>
public sealed class VersionThinningTests(ServerFixture server) : IClassFixture<ServerFixture>
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly VersionThinningDto Rule = new() { Enabled = true, KeepAllDays = 30, DailyUntilDays = 365 };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DocumentVersion V(int number, TimeSpan age, string? note = null) =>
        new() { Number = number, CreatedAt = Now - age, Note = note, BlobHash = $"h{number}", FileName = "a.docx" };

    [Fact]
    public void RecentVersionsStayThenOnePerDayThenOnePerMonth()
    {
        var versions = new[]
        {
            V(1, TimeSpan.FromDays(400)),
            V(2, TimeSpan.FromDays(400) - TimeSpan.FromMinutes(2)),
            V(3, TimeSpan.FromDays(400) - TimeSpan.FromMinutes(4)),
            V(4, TimeSpan.FromDays(100)),
            V(5, TimeSpan.FromDays(100) - TimeSpan.FromMinutes(2)),
            V(6, TimeSpan.FromDays(99)),
            V(7, TimeSpan.FromDays(10)),
            V(8, TimeSpan.FromDays(10) - TimeSpan.FromMinutes(2)),
            V(9, TimeSpan.Zero),
        };

        // 1 ist die erste, 3 die letzte des Monats, 5 die letzte des Tages, 6 allein an ihrem Tag, 7 und 8 jünger als 30 Tage.
        Assert.Equal([2, 4], VersionThinning.Plan(versions, Now, Rule));
    }

    [Fact]
    public void FirstLatestAndNotedVersionsAlwaysStay()
    {
        var versions = new[]
        {
            V(1, TimeSpan.FromDays(50)),
            V(2, TimeSpan.FromDays(50) - TimeSpan.FromMinutes(1), "Freigegeben"),
            V(3, TimeSpan.FromDays(50) - TimeSpan.FromMinutes(2)),
            V(4, TimeSpan.FromDays(50) - TimeSpan.FromMinutes(3)),
        };

        Assert.Equal([3], VersionThinning.Plan(versions, Now, Rule));
        Assert.Empty(VersionThinning.Plan(versions.Take(2).ToList(), Now, Rule));
    }

    /// <summary>Freigegebene Fassungen bleiben alle (310).</summary>
    [Fact]
    public void ReleasedVersionsAlwaysStay()
    {
        var versions = Enumerable.Range(1, 4).Select(n => V(n, TimeSpan.FromDays(50) - TimeSpan.FromMinutes(n))).Append(V(5, TimeSpan.Zero)).ToList();
        Assert.Equal([2, 3], VersionThinning.Plan(versions, Now, Rule));

        versions[2].ReleasedAt = Now;
        Assert.Equal([2], VersionThinning.Plan(versions, Now, Rule));
    }

    [Theory]
    [InlineData(30, 365, true)]
    [InlineData(30, 30, true)]
    [InlineData(0, 365, false)]
    [InlineData(400, 500, false)]
    [InlineData(60, 30, false)]
    [InlineData(30, 4000, false)]
    public void PeriodsAreChecked(int keepAll, int daily, bool valid) =>
        Assert.Equal(valid, AdminSettingsValidation.IsValid(new VersionThinningDto { KeepAllDays = keepAll, DailyUntilDays = daily }));

    [Fact]
    public async Task OnlyWhenSwitchedOnOldVersionsAndTheirFilesGo()
    {
        var admin = await TestAccounts.AdminAsync(server);
        var settings = (await admin.GetFromJsonAsync<AdminSettingsDto>("/api/admin/settings", Ct))!;
        Assert.False(settings.Thinning.Enabled);

        var objectId = await ObjectAsync(admin, (await TestAccounts.MeAsync(admin)).PersonId!.Value);
        var thinned = await DocumentAsync(admin, objectId, "Liste", 5);
        var locked = await DocumentAsync(admin, objectId, "Ausgecheckt", 3);
        var forever = await DocumentAsync(admin, objectId, "Urkunde", 3);
        var now = server.Clock.GetUtcNow();
        Dictionary<int, string> hashes = [];
        await InDbAsync(async db =>
        {
            // Liste: 1–3 vor 400 Tagen (ein Monat), 4 vor 100 Tagen, 5 heute.
            var ages = new Dictionary<int, TimeSpan>
            {
                [1] = TimeSpan.FromDays(400), [2] = TimeSpan.FromDays(400) - TimeSpan.FromMinutes(2), [3] = TimeSpan.FromDays(400) - TimeSpan.FromMinutes(4),
                [4] = TimeSpan.FromDays(100),
            };
            foreach (var version in await db.DocumentVersions.Where(v => v.DocumentId == thinned).ToListAsync(Ct))
            {
                version.CreatedAt = now - ages.GetValueOrDefault(version.Number);
                hashes[version.Number] = version.BlobHash;
            }

            foreach (var version in await db.DocumentVersions.Where(v => v.DocumentId == locked || v.DocumentId == forever).ToListAsync(Ct))
            {
                version.CreatedAt = now - TimeSpan.FromDays(200) + TimeSpan.FromMinutes(version.Number);
            }

            var document = await db.Documents.SingleAsync(d => d.Id == locked, Ct);
            (document.LockedBy, document.LockedAt, document.LockExpiresAt, document.LockKind) = (document.CreatedBy, now, now.AddHours(24), LockKinds.Checkout);
            (await db.Documents.SingleAsync(d => d.Id == forever, Ct)).RetainUntil = DateOnly.MaxValue;
            await db.SaveChangesAsync(Ct);
        });

        // Vorschau mit den Fristen aus dem Formular, ohne etwas zu entfernen.
        var response = await admin.PostAsJsonAsync("/api/admin/settings/thinning-preview", Rule, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var preview = (await response.Content.ReadFromJsonAsync<VersionThinningPreviewDto>(Ct))!;
        Assert.True(preview is { Versions: >= 1, Documents: >= 1, Bytes: > 0 });
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/admin/settings/thinning-preview", Rule with { KeepAllDays = 0 }, Ct)).StatusCode);

        // Ausgeschaltet geschieht nichts.
        var thinning = server.Services.GetRequiredService<VersionThinning>();
        Assert.Equal(0, (await thinning.RunAsync(Ct)).Versions);
        Assert.Equal(5, await CountAsync(thinned));

        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync("/api/admin/settings", settings with { Thinning = Rule }, Ct)).StatusCode);
        var result = await thinning.RunAsync(Ct);
        Assert.True(result.Versions >= 1);

        await InDbAsync(async db =>
        {
            Assert.Equal([1, 3, 4, 5], await db.DocumentVersions.Where(v => v.DocumentId == thinned).OrderBy(v => v.Number).Select(v => v.Number).ToListAsync(Ct));
            Assert.Equal(3, await db.DocumentVersions.CountAsync(v => v.DocumentId == locked, Ct));
            Assert.Equal(3, await db.DocumentVersions.CountAsync(v => v.DocumentId == forever, Ct));
            Assert.False(await db.Blobs.AnyAsync(b => b.Hash == hashes[2], Ct));
            Assert.True(await db.Blobs.AnyAsync(b => b.Hash == hashes[3], Ct));
            var entry = await db.AuditLog.SingleAsync(a => a.Action == AuditActions.DocumentVersionsThinned && a.DocumentId == thinned, Ct);
            Assert.Equal("2", entry.Details);
        });
        Assert.False(File.Exists(Path.Combine(server.DataDirectory, "files", hashes[2][..2], hashes[2])));
        Assert.True(File.Exists(Path.Combine(server.DataDirectory, "files", hashes[3][..2], hashes[3])));

        // Ein zweiter Lauf findet nichts mehr.
        Assert.Equal(0, (await thinning.ThinAsync(Rule, apply: false, Ct)).Versions);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync("/api/admin/settings", settings, Ct)).StatusCode);
    }

    private async Task<int> CountAsync(Guid document)
    {
        var count = 0;
        await InDbAsync(async db => count = await db.DocumentVersions.CountAsync(v => v.DocumentId == document, Ct));
        return count;
    }

    private async Task InDbAsync(Func<MyDocsDbContext, Task> action)
    {
        using var scope = server.Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<MyDocsDbContext>());
    }

    private static async Task<Guid> ObjectAsync(HttpClient client, Guid person)
    {
        var data = new ObjectData { Title = "Ausdünnen " + Guid.NewGuid(), Fields = new() { ["insuranceKind"] = "liability", ["insurer"] = "HUK" } };
        var response = await client.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("insurance", data, null, person), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ObjectDto>(Ct))!.Id;
    }

    /// <summary>Ein Dokument mit so vielen Versionen, jede mit eigenem Inhalt.</summary>
    private static async Task<Guid> DocumentAsync(HttpClient client, Guid objectId, string name, int versions)
    {
        var id = Guid.Empty;
        for (var number = 1; number <= versions; number++)
        {
            using var form = new MultipartFormDataContent();
            var file = new ByteArrayContent(Encoding.UTF8.GetBytes($"%PDF {name} Fassung {number} {Guid.NewGuid()}"));
            file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form.Add(file, "file", $"{name}.pdf");
            var path = number == 1 ? $"/api/objects/{objectId}/documents" : $"/api/documents/{id}/versions";
            var response = await client.PostAsync(new Uri(path, UriKind.Relative), form, Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            id = (await response.Content.ReadFromJsonAsync<DocumentDto>(Ct))!.Id;
        }

        return id;
    }
}
