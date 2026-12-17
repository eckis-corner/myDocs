using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Tasks;
using MyDocs.Shared.Dashboard;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;
using MyDocs.Shared.Payments;
using MyDocs.Shared.Tasks;

namespace MyDocs.Tests;

/// <summary>Rechnung der Wiederholung (267).</summary>
public sealed class DocumentReminderRulesTests
{
    [Theory]
    [InlineData("2026-03-01", "2026-03-01", 12, "2026-03-20", "2027-03-01")] // zu spät erledigt: Rhythmus bleibt
    [InlineData("2026-01-31", "2026-02-28", 1, "2026-02-28", "2026-03-31")] // der 31. bleibt der 31.
    [InlineData("2026-01-15", "2026-01-15", 1, "2026-05-15", "2026-06-15")] // verpasste Termine entfallen, heute zählt nicht
    public void TheRhythmCountsFromThePlannedDay(string start, string current, int months, string today, string expected) =>
        Assert.Equal(D(expected), DocumentReminderRules.Next(D(start), D(current), months, D(today)));

    private static DateOnly D(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>Wiedervorlage von Dateien (266–269) auf dem Server.</summary>
public sealed class DocumentReminderTests(ServerFixture server) : IClassFixture<ServerFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private DateOnly Today => DateOnly.FromDateTime(server.Clock.GetUtcNow().UtcDateTime);

    private async Task RunAsync()
    {
        using var scope = server.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ReviewEngine>().RunAsync(Ct);
    }

    private async Task<T> InDbAsync<T>(Func<MyDocsDbContext, Task<T>> query)
    {
        using var scope = server.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<MyDocsDbContext>());
    }

    private Task<List<WorkTask>> TasksAsync(Guid document) => InDbAsync(db => db.Tasks.Where(t => t.DocumentId == document).OrderBy(t => t.CreatedAt).ToListAsync(Ct));

    private static MultipartFormDataContent File(string name) => new() { { new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(name + Guid.NewGuid())), "file", name } };

    private static async Task<Guid> PersonAsync(HttpClient client) => (await TestAccounts.MeAsync(client)).PersonId!.Value;

    private static async Task<ObjectDto> EntryAsync(HttpClient client, string title, Guid? owner, Guid responsible)
    {
        var response = await client.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("contact", new ObjectData { Title = title, Fields = new() { ["name"] = title } }, owner, responsible), Ct);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<ObjectDto>(Ct))!;
    }

    private static async Task<DocumentDto> UploadAsync(HttpClient client, Guid entry, string name = "Befund.txt") =>
        (await (await client.PostAsync(new Uri($"/api/objects/{entry}/documents", UriKind.Relative), File(name), Ct)).Content.ReadFromJsonAsync<DocumentDto>(Ct))!;

    private static Task<HttpResponseMessage> PutAsync(HttpClient client, Guid document, DocumentReminderRequest request) =>
        client.PutAsJsonAsync($"/api/documents/{document}/reminder", request, Ct);

    private static async Task<DocumentDto> SetAsync(HttpClient client, Guid document, DocumentReminderRequest request)
    {
        var response = await PutAsync(client, document, request);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
    }

    private static async Task<DocumentDto> GetAsync(HttpClient client, Guid document) => (await client.GetFromJsonAsync<DocumentDto>($"/api/documents/{document}", Ct))!;

    private static async Task<HttpResponseMessage> CloseAsync(HttpClient client, Guid task, string state)
    {
        var dto = (await client.GetFromJsonAsync<TaskDto>($"/api/tasks/{task}", Ct))!;
        return await client.PostAsJsonAsync($"/api/tasks/{task}/state", new TaskStateRequest(state, null, null, null, dto.Version), Ct);
    }

    [Fact]
    public async Task AOneTimeReminderBecomesATaskAndEndsWithoutAnOutcome()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        var me = await PersonAsync(admin);
        var entry = await EntryAsync(admin, "Einmalig", null, me);
        var document = await UploadAsync(admin, entry.Id);
        var on = Today.AddDays(5);
        var set = await SetAsync(admin, document.Id, new(on, null, me, " Antwort da? "));
        Assert.Equal(new DocumentReminderDto(on, null, me, "Antwort da?"), set.Reminder);

        await RunAsync();
        Assert.Empty(await TasksAsync(document.Id));
        Assert.Contains((await admin.GetFromJsonAsync<List<PlannedReminderDto>>("/api/documents/reminders?scope=mine", Ct))!, r => r.DocumentId == document.Id && r.ObjectId == entry.Id);
        Assert.Contains((await admin.GetFromJsonAsync<DashboardDto>("/api/dashboard?scope=mine", Ct))!.Deadlines, d => d.DocumentId == document.Id && d.Date == on && d.Kind == DeadlineKinds.Document);

        server.Clock.Advance(TimeSpan.FromDays(5));
        await RunAsync();
        await RunAsync();
        var task = Assert.Single(await TasksAsync(document.Id));
        Assert.Equal((TaskKinds.Document, "Antwort da?", me, on, 1), (task.Kind, task.Title, task.ResponsiblePersonId!.Value, task.DueOn!.Value, task.EscalationLevel));

        using var again = await TestAccounts.AdminAsync(server);
        Assert.True((await GetAsync(again, document.Id)).Reminder!.TaskOpen);
        Assert.DoesNotContain((await again.GetFromJsonAsync<List<PlannedReminderDto>>("/api/documents/reminders", Ct))!, r => r.DocumentId == document.Id);
        var dto = Assert.Single((await again.GetFromJsonAsync<List<TaskDto>>($"/api/objects/{entry.Id}/tasks", Ct))!, t => t.Kind == TaskKinds.Document);
        Assert.Equal(new TaskDocumentDto(document.Id, "Befund", entry.Id), dto.Document);

        Assert.Equal(HttpStatusCode.OK, (await CloseAsync(again, task.Id, TaskStates.Done)).StatusCode);
        Assert.Null((await GetAsync(again, document.Id)).Reminder);
        Assert.Null((await again.GetFromJsonAsync<ObjectDto>($"/api/objects/{entry.Id}", Ct))!.Review?.LastReviewedOn);
        await RunAsync();
        Assert.Single(await TasksAsync(document.Id));
    }

    [Fact]
    public async Task ARepeatedReminderKeepsItsRhythmWhenDoneLatePostponedOrDiscarded()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        var me = await PersonAsync(admin);
        var document = await UploadAsync(admin, (await EntryAsync(admin, "Reihe", null, me)).Id);
        var start = Today;
        await SetAsync(admin, document.Id, new(start, 12, me));
        await RunAsync();
        var first = Assert.Single(await TasksAsync(document.Id));
        Assert.Equal("document", first.TitleKey);

        var postponed = await admin.PostAsJsonAsync($"/api/tasks/{first.Id}/postpone", new TaskPostponeRequest(start.AddDays(20), "Urlaub", first.Version), Ct);
        Assert.Equal(HttpStatusCode.OK, postponed.StatusCode);
        await RunAsync();
        Assert.Single(await TasksAsync(document.Id));
        Assert.Equal(start, (await GetAsync(admin, document.Id)).Reminder!.On);
        Assert.Equal(HttpStatusCode.OK, (await CloseAsync(admin, first.Id, TaskStates.Done)).StatusCode);
        Assert.Equal(start.AddMonths(12), (await GetAsync(admin, document.Id)).Reminder!.On);

        // Wieder geöffnet und noch einmal erledigt: Der nächste Termin springt nicht weiter.
        await CloseAsync(admin, first.Id, TaskStates.Open);
        await CloseAsync(admin, first.Id, TaskStates.Done);
        Assert.Equal(start.AddMonths(12), (await GetAsync(admin, document.Id)).Reminder!.On);

        server.Clock.Advance(TimeSpan.FromDays(start.AddMonths(12).DayNumber - start.DayNumber));
        await RunAsync();
        using var again = await TestAccounts.AdminAsync(server);
        var second = (await TasksAsync(document.Id)).Single(t => t.Id != first.Id);
        await CloseAsync(again, second.Id, TaskStates.Discarded);
        Assert.Equal((start.AddMonths(24), 12), ((await GetAsync(again, document.Id)).Reminder!.On, (await GetAsync(again, document.Id)).Reminder!.Months!.Value));
    }

    [Fact]
    public async Task ANewDateOrTheTrashDiscardsTheOpenTask()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        var me = await PersonAsync(admin);
        var document = await UploadAsync(admin, (await EntryAsync(admin, "Verschieben", null, me)).Id);
        await SetAsync(admin, document.Id, new(Today, null, me));
        await RunAsync();

        // Gleicher Termin: Der offene Vorgang bleibt und übernimmt den Hinweis.
        await SetAsync(admin, document.Id, new(Today, null, me, "Neuer Hinweis"));
        Assert.Equal(("Neuer Hinweis", TaskStates.Open), Assert.Single((await TasksAsync(document.Id)).Select(t => (t.Title, t.State))));

        await SetAsync(admin, document.Id, new(Today.AddDays(90), null, me));
        Assert.Equal(TaskStates.Discarded, Assert.Single(await TasksAsync(document.Id)).State);
        Assert.Equal(Today.AddDays(90), (await GetAsync(admin, document.Id)).Reminder!.On);

        await SetAsync(admin, document.Id, new(Today, null, me));
        await RunAsync();
        await admin.DeleteAsync(new Uri($"/api/documents/{document.Id}", UriKind.Relative), Ct);
        await RunAsync();
        Assert.All(await TasksAsync(document.Id), t => Assert.Equal(TaskStates.Discarded, t.State));
        await admin.PostAsync(new Uri($"/api/documents/{document.Id}/restore", UriKind.Relative), null, Ct);
        await RunAsync();
        Assert.Single(await TasksAsync(document.Id), t => t.State == TaskStates.Open);

        await SetAsync(admin, document.Id, new(null));
        Assert.DoesNotContain(await TasksAsync(document.Id), t => t.State == TaskStates.Open);
        Assert.Null((await GetAsync(admin, document.Id)).Reminder);
    }

    [Fact]
    public async Task TheTrashOfTheEntryPausesButTheArchiveDoesNot()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        var me = await PersonAsync(admin);
        var entry = await EntryAsync(admin, "Papierkorb", null, me);
        var document = await UploadAsync(admin, entry.Id);
        await SetAsync(admin, document.Id, new(Today, null, me));
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/documents/{document.Id}/archive", new DocumentArchiveRequest(true), Ct)).StatusCode);
        await RunAsync();
        Assert.Equal(TaskStates.Open, Assert.Single(await TasksAsync(document.Id)).State);

        await admin.DeleteAsync(new Uri($"/api/objects/{entry.Id}", UriKind.Relative), Ct);
        await RunAsync();
        Assert.Equal(TaskStates.Discarded, Assert.Single(await TasksAsync(document.Id)).State);
    }

    [Fact]
    public async Task InvalidRequestsAreRejected()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        var me = await PersonAsync(admin);
        var document = await UploadAsync(admin, (await EntryAsync(admin, "Prüfung", null, me)).Id);

        Assert.Equal(DocumentErrors.ReminderDate, await SetupTests.TitleAsync(await PutAsync(admin, document.Id, new(Today.AddDays(-1)))));
        Assert.Equal(DocumentErrors.ReminderInvalid, await SetupTests.TitleAsync(await PutAsync(admin, document.Id, new(Today, 0))));
        Assert.Equal(DocumentErrors.ReminderInvalid, await SetupTests.TitleAsync(await PutAsync(admin, document.Id, new(Today, 121))));
        Assert.Equal(DocumentErrors.ReminderInvalid, await SetupTests.TitleAsync(await PutAsync(admin, document.Id, new(Today, null, null, new string('x', 201)))));
        Assert.Equal(DocumentErrors.ReminderPerson, await SetupTests.TitleAsync(await PutAsync(admin, document.Id, new(Today, null, Guid.NewGuid()))));
    }

    [Fact]
    public async Task PrivateFilesStayPrivateAndReadersMayOnlyClose()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        using var bea = await TestAccounts.CreateAsync(server, admin, "bea.reminder@example.test", "Bea", HouseholdRoles.Member);
        var (me, other) = (await PersonAsync(admin), await PersonAsync(bea));
        var entry = await EntryAsync(admin, "Geheim", me, me);
        var document = await UploadAsync(admin, entry.Id);

        // Ohne Freigabe ist Bea nicht wählbar und sieht nichts.
        var options = (await (await admin.PostAsJsonAsync("/api/documents/reminder-options", new ReminderOptionsRequest([document.Id]), Ct)).Content.ReadFromJsonAsync<ReminderOptionsDto>(Ct))!;
        Assert.Equal((me, 0), (Assert.Single(options.PersonIds), options.Existing));
        Assert.Equal(DocumentErrors.ReminderPerson, await SetupTests.TitleAsync(await PutAsync(admin, document.Id, new(Today, null, other))));
        await SetAsync(admin, document.Id, new(Today, null, null));
        await RunAsync();
        var task = Assert.Single(await TasksAsync(document.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await bea.GetAsync(new Uri($"/api/tasks/{task.Id}", UriKind.Relative), Ct)).StatusCode);
        Assert.DoesNotContain((await bea.GetFromJsonAsync<List<TaskDto>>("/api/tasks", Ct))!, t => t.Id == task.Id);

        // Mit Lesefreigabe darf sie zuständig sein und erledigen, aber nichts ändern.
        var beaUser = (await TestAccounts.MeAsync(bea)).Id;
        await InDbAsync(async db =>
        {
            db.ObjectShares.Add(new ObjectShare { ObjectId = entry.Id, UserId = beaUser });
            return await db.SaveChangesAsync(Ct);
        });
        await SetAsync(admin, document.Id, new(Today, null, other));
        var dto = (await bea.GetFromJsonAsync<TaskDto>($"/api/tasks/{task.Id}", Ct))!;
        Assert.Equal((other, false, true), (dto.ResponsiblePersonId!.Value, dto.CanEdit, dto.CanClose));
        Assert.Equal(HttpStatusCode.Forbidden, (await PutAsync(bea, document.Id, new(Today.AddDays(3)))).StatusCode);
        var change = await bea.PutAsJsonAsync($"/api/tasks/{task.Id}", new TaskSaveRequest("Anders", null, other, Today, TaskPriorities.Normal, [], dto.Version), Ct);
        Assert.Equal(HttpStatusCode.Forbidden, change.StatusCode);

        // Freigabe entzogen: Die Zuständigkeit geht an die Person des Eintrags.
        await InDbAsync(db => db.ObjectShares.Where(s => s.ObjectId == entry.Id).ExecuteDeleteAsync(Ct));
        await RunAsync();
        Assert.Equal(me, Assert.Single(await TasksAsync(document.Id)).ResponsiblePersonId);
        Assert.Equal(me, (await GetAsync(admin, document.Id)).Reminder!.PersonId);

        await InDbAsync(async db =>
        {
            db.ObjectShares.Add(new ObjectShare { ObjectId = entry.Id, UserId = beaUser });
            return await db.SaveChangesAsync(Ct);
        });
        await SetAsync(admin, document.Id, new(Today, null, other));
        Assert.Equal(HttpStatusCode.OK, (await CloseAsync(bea, task.Id, TaskStates.Done)).StatusCode);
        Assert.Null((await GetAsync(admin, document.Id)).Reminder);
    }

    [Fact]
    public async Task ThePrivateInboxKeepsItsReminderWhenAssigned()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        using var carla = await TestAccounts.CreateAsync(server, admin, "carla.reminder@example.test", "Carla", HouseholdRoles.Member);
        var (me, other) = (await PersonAsync(admin), await PersonAsync(carla));
        var item = (await (await admin.PostAsync(new Uri("/api/inbox", UriKind.Relative), File("Scan.txt"), Ct)).Content.ReadFromJsonAsync<InboxItemDto>(Ct))!;
        Assert.Equal(DocumentErrors.ReminderPerson, await SetupTests.TitleAsync(await PutAsync(admin, item.Id, new(Today, null, other))));
        await SetAsync(admin, item.Id, new(Today, 1, me, "Nachfassen"));
        await RunAsync();
        var task = Assert.Single(await TasksAsync(item.Id));
        Assert.Null((await admin.GetFromJsonAsync<TaskDto>($"/api/tasks/{task.Id}", Ct))!.Document!.ObjectId);
        Assert.Equal(HttpStatusCode.NotFound, (await carla.GetAsync(new Uri($"/api/tasks/{task.Id}", UriKind.Relative), Ct)).StatusCode);

        var entry = await EntryAsync(admin, "Ziel", null, me);
        var kept = await admin.PostAsJsonAsync($"/api/inbox/{item.Id}/assign", new InboxAssignRequest("Scan", null, null, [entry.Id], null, null), Ct);
        Assert.Equal("Nachfassen", (await kept.Content.ReadFromJsonAsync<DocumentDto>(Ct))!.Reminder!.Note);
        Assert.Equal(HttpStatusCode.OK, (await carla.GetAsync(new Uri($"/api/tasks/{task.Id}", UriKind.Relative), Ct)).StatusCode);

        // Beim Zuordnen gesetzt: Es gelten schon die Rechte des Eintrags.
        var second = (await (await admin.PostAsync(new Uri("/api/inbox", UriKind.Relative), File("Scan2.txt"), Ct)).Content.ReadFromJsonAsync<InboxItemDto>(Ct))!;
        var assigned = await admin.PostAsJsonAsync($"/api/inbox/{second.Id}/assign",
            new InboxAssignRequest("Scan 2", null, null, [entry.Id], null, null) { Reminder = new(Today.AddDays(9), null, other) }, Ct);
        Assert.Equal((Today.AddDays(9), other), ((await GetAsync(admin, second.Id)).Reminder!.On, (await assigned.Content.ReadFromJsonAsync<DocumentDto>(Ct))!.Reminder!.PersonId!.Value));
    }

    [Fact]
    public async Task TheCalendarShowsOwnRemindersOnlyWhenSwitchedOn()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        using var dora = await TestAccounts.CreateAsync(server, admin, "dora.reminder@example.test", "Dora", HouseholdRoles.Member);
        var (me, other) = (await PersonAsync(admin), await PersonAsync(dora));
        var entry = await EntryAsync(admin, "Kalender", null, me);
        var mine = await UploadAsync(admin, entry.Id, "Meine Datei.txt");
        var hers = await UploadAsync(admin, entry.Id, "Ihre Datei.txt");
        await SetAsync(admin, mine.Id, new(Today.AddDays(40), null, me, "Anrufen"));
        await SetAsync(admin, hers.Id, new(Today.AddDays(40), null, other));
        var feed = (await (await admin.PostAsync(new Uri("/api/account/calendar", UriKind.Relative), null, Ct)).Content.ReadFromJsonAsync<CalendarFeedDto>(Ct))!;
        Assert.False(feed.Options.Reminders);
        var path = new Uri(new Uri(feed.Url!).PathAndQuery, UriKind.Relative);
        using var app = server.CreateClient();
        Assert.DoesNotContain("Meine Datei", await app.GetStringAsync(path, Ct), StringComparison.Ordinal);

        await admin.PutAsJsonAsync("/api/account/calendar", feed.Options with { Reminders = true }, Ct);
        var text = await app.GetStringAsync(path, Ct);
        Assert.Contains("SUMMARY:Wiedervorlage: Meine Datei – Anrufen", text, StringComparison.Ordinal);
        Assert.Contains($"DTSTART;VALUE=DATE:{Today.AddDays(40):yyyyMMdd}", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Ihre Datei", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PurgingTheFileRemovesItsTasks()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        var me = await PersonAsync(admin);
        var document = await UploadAsync(admin, (await EntryAsync(admin, "Endgültig", null, me)).Id);
        await SetAsync(admin, document.Id, new(Today, null, me));
        await RunAsync();
        await InDbAsync(async db =>
        {
            db.Documents.Remove(await db.Documents.SingleAsync(d => d.Id == document.Id, Ct));
            return await db.SaveChangesAsync(Ct);
        });
        Assert.Empty(await TasksAsync(document.Id));
    }
}
