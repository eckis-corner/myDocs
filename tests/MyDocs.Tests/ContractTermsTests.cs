using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.Server.Api;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Server.Infrastructure.Tasks;
using MyDocs.Shared.Dashboard;
using MyDocs.Shared.Objects;
using MyDocs.Shared.Payments;
using MyDocs.Shared.Tasks;

namespace MyDocs.Tests;

/// <summary>Termine (261) und Preise (262) von Verträgen, ohne Server.</summary>
public sealed class ContractTermsTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);

    private static DateOnly? D(string? text) => text is null ? null : DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static ObjectData Data(string? start = null, string? frequency = null, string? renewal = null, string? notice = null, string? minimum = null)
    {
        var data = new ObjectData { ExpiresOn = D(minimum) };
        data.Set("startDate", start);
        data.Set("frequency", frequency);
        data.Set("renewal", renewal);
        data.Set("noticePeriod", notice);
        return data;
    }

    [Theory]
    // Monatlich ohne weitere Angaben: zum Ende des laufenden Monatszeitraums, angenommen.
    [InlineData("2025-01-15", "monthly", null, null, null, "2026-12-14", "2026-12-14", true)]
    // Jährlich ohne Frist: 1 Monat angenommen.
    [InlineData("2025-03-01", "yearly", null, null, null, "2027-01-28", "2027-02-28", true)]
    // Alles angegeben: 12 Monate Verlängerung nach der Mindestlaufzeit.
    [InlineData("2024-07-01", "monthly", "months12", "months3", "2026-06-30", "2027-03-30", "2027-06-30", false)]
    // Frist der laufenden Periode verpasst: die nächste zählt.
    [InlineData("2024-12-15", "monthly", "months12", "months1", null, "2027-11-14", "2027-12-14", false)]
    // Unbefristet, Mindestlaufzeit läuft noch.
    [InlineData("2025-01-01", "monthly", "unlimited", "months1", "2027-06-30", "2027-05-30", "2027-06-30", false)]
    // Endet von selbst: nichts zu kündigen.
    [InlineData("2025-01-01", "monthly", "ends", null, "2027-06-30", null, "2027-06-30", false)]
    // Nichts bekannt.
    [InlineData(null, "monthly", null, null, null, null, null, false)]
    public void TheLastDayToCancelIsCalculated(string? start, string frequency, string? renewal, string? notice, string? minimum, string? cancelBy, string? ends, bool assumed)
    {
        var terms = ContractTerms.Of(Data(start, frequency, renewal, notice, minimum), LifecycleStates.Active, null, Today);
        Assert.Equal((D(cancelBy), D(ends), assumed, false), (terms.CancelBy, terms.EndsOn, terms.Assumed, terms.Anytime));
    }

    [Fact]
    public void UnlimitedContractsCanBeCancelledAtAnyTimeAndCancelledOnesNoMore()
    {
        var data = Data("2025-01-31", "monthly", "unlimited", "weeks2");
        Assert.True(ContractTerms.Of(data, LifecycleStates.Active, null, Today) is { Anytime: true, CancelBy: null } terms && terms.EndsOn == Today.AddDays(14));

        var cancelled = ContractTerms.Of(data, LifecycleStates.Cancelled, new DateOnly(2026, 12, 20), Today);
        Assert.Equal(new ContractTerms(null, null, new DateOnly(2026, 12, 20)), cancelled);
        Assert.Equal(new ContractTerms(null, null, null), ContractTerms.Of(data, LifecycleStates.Ended, Today, Today));
    }

    /// <summary>Ruhende Verträge (309) buchen nicht ab und zahlen nichts, lassen sich aber weiter kündigen.</summary>
    [Fact]
    public void PausedContractsDoNotPayButCanBeCancelled()
    {
        Assert.Equal([LifecycleStates.Active, LifecycleStates.Cancelled, LifecycleStates.Ended, LifecycleStates.Paused], Lifecycle.StatesOf("contract").Order(StringComparer.Ordinal));
        var since = Today.AddMonths(-2);
        var data = Data("2025-01-31", "monthly", "unlimited", "weeks2");
        data.Set("cost", "10");
        Assert.NotNull(ContractTerms.Of(data, LifecycleStates.Active, null, Today).NextDebit);
        Assert.True(ContractTerms.Of(data, LifecycleStates.Paused, since, Today) is { NextDebit: null, Anytime: true });
        Assert.Equal(since, ContractTerms.LastDebit(data, LifecycleStates.Paused, since));

        var item = new ObjectSummaryDto(Guid.NewGuid(), "contract", "Verein", null, null, null, default, data.Fields, LifecycleStates.Paused, since);
        Assert.DoesNotContain(MyDocs.Shared.Payments.PaymentCalendar.Events([item], Today), e => e.Kind == MyDocs.Shared.Payments.PaymentEventKind.Debit);
        Assert.Contains(MyDocs.Shared.Payments.PaymentCalendar.Events([item with { LifecycleState = LifecycleStates.Active }], Today), e => e.Kind == MyDocs.Shared.Payments.PaymentEventKind.Debit);
    }

    [Fact]
    public void DebitsCountFromTheFirstOne()
    {
        var data = Data("2025-01-31", "monthly");
        Assert.Equal([new(2026, 12, 31), new(2027, 1, 31), new(2027, 2, 28), new(2027, 3, 31)], ContractTerms.Debits(data, Today, new DateOnly(2027, 3, 31)));
        data.Set("debitFrom", "2025-02-05");
        Assert.Equal(new DateOnly(2026, 12, 5), ContractTerms.Of(data, LifecycleStates.Active, null, Today).NextDebit);
    }

    [Fact]
    public void PricesKeepTheirHistory()
    {
        var created = new DateOnly(2026, 6, 10);
        var data = Data("2026-01-01", "monthly");
        data.Set("cost", "10");

        // Ohne Preisliste gilt der eingetragene Betrag rückwirkend, vor dem Anlegen geschätzt.
        var past = ContractPrices.Past(data, created, null, Today);
        Assert.Equal((12, 120m, 6), (past.Count, past.Sum(p => p.Amount), past.Count(p => p.Estimated)));

        // Neuer Preis ab Oktober: Der alte bleibt für die Monate davor.
        ContractPrices.Change(data, new DateOnly(2026, 10, 1), 12, 10, created, Today);
        Assert.Equal([new(created, 10), new(new DateOnly(2026, 10, 1), 12)], data.Prices);
        Assert.Equal(9 * 10 + 3 * 12, ContractPrices.Past(data, created, null, Today).Sum(p => p.Amount));

        // Ein früherer neuer Preis löst den späteren bis heute ab; ein angekündigter bleibt.
        ContractPrices.Add(data, new DateOnly(2027, 1, 1), 15, created);
        ContractPrices.Change(data, new DateOnly(2026, 9, 1), 13, 12, created, Today);
        Assert.Equal([10m, 13m, 15m], data.Prices.Select(p => p.Amount));
        Assert.Equal((13m, 15m), (ContractPrices.At(data, Today), ContractPrices.At(data, new DateOnly(2027, 1, 1))));

        // Nur der Betrag geändert: Korrektur des heutigen Preises.
        var previous = data.Prices.ToList();
        data.Set("cost", "14");
        ContractPrices.Align(data, "13", previous, Today);
        Assert.Equal([10m, 14m, 15m], data.Prices.Select(p => p.Amount));
        Assert.Equal("14", data.Get("cost"));
    }

    [Fact]
    public void TheMonthOverviewShowsDatedAndUndatedPayments()
    {
        static ObjectSummaryDto Item(string type, Dictionary<string, string> fields) => new(Guid.NewGuid(), type, type, null, null, null, DateTimeOffset.UtcNow, fields, LifecycleStates.Active);
        var monthly = Item("contract", new() { ["cost"] = "10", ["frequency"] = "monthly" });
        var dated = Item("contract", new() { ["cost"] = "60", ["frequency"] = "yearly", ["startDate"] = "2020-12-20" });
        var unknown = Item("contract", new() { ["cost"] = "99", ["frequency"] = "yearly" });
        var insurance = Item("insurance", new() { ["premium"] = "200", ["frequency"] = "yearly", ["mainDueDate"] = "01.03." });

        var events = PaymentCalendar.Events([monthly, dated, unknown, insurance], Today).Where(e => e.Kind == PaymentEventKind.Debit).ToList();

        Assert.Equal(12, events.Count(e => e.Item == monthly));
        Assert.Equal((new DateOnly(2026, 12, 20), true), events.Where(e => e.Item == dated).Select(e => (e.Date!.Value, e.ExactDay)).Single());
        Assert.Null(Assert.Single(events, e => e.Item == unknown).Date);
        Assert.Equal(new DateOnly(2027, 3, 1), Assert.Single(events, e => e.Item == insurance).Date);
        Assert.Equal(70, PaymentCalendar.Next30Days(events, Today));
    }
}

/// <summary>Verträge auf dem Server: Erinnerung, Ende, Preisstichtag, alte Kündigungsfristen, Vorjahresvergleich und Kalender-Abo (261–263).</summary>
public sealed class ContractServerTests(ServerFixture server) : IClassFixture<ServerFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private DateOnly Today => DateOnly.FromDateTime(server.Clock.GetUtcNow().UtcDateTime);

    private static string Text(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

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

    private static async Task<ObjectDto> CreateAsync(HttpClient client, Guid person, ObjectData data)
    {
        data.Set("contractKind", "streaming");
        data.Set("provider", "Anbieter");
        var response = await client.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("contract", data, null, person), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ObjectDto>(Ct))!;
    }

    [Fact]
    public async Task RemindersAreOptionalAndContractsEndByThemselves()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        var person = (await TestAccounts.MeAsync(admin)).PersonId!.Value;
        ObjectData Data(string title, int? reminder) => new()
        {
            Title = title, ExpiresOn = Today.AddDays(40), ReminderWeeks = reminder,
            Fields = new() { ["renewal"] = "months12", ["noticePeriod"] = "weeks4" },
        };
        var silent = await CreateAsync(admin, person, Data("Ohne Erinnerung", null));
        var reminded = await CreateAsync(admin, person, Data("Mit Erinnerung", 2));
        var ending = await CreateAsync(admin, person, new() { Title = "Endet", ExpiresOn = Today.AddDays(3), Fields = new() { ["renewal"] = "ends" } });

        await RunAsync();
        Task<List<string?>> Tasks(Guid id) => InDbAsync(db => db.Tasks.Where(t => db.TaskObjects.Any(l => l.TaskId == t.Id && l.ObjectId == id)).Select(t => (string?)t.TitleKey).ToListAsync(Ct));
        Assert.Contains("cancellation-deadline", await Tasks(reminded.Id));
        Assert.DoesNotContain("cancellation-deadline", await Tasks(silent.Id));
        Assert.Equal(LifecycleStates.Active, (await InDbAsync(db => db.Objects.SingleAsync(o => o.Id == ending.Id, Ct))).LifecycleState);

        server.Clock.Advance(TimeSpan.FromDays(4));
        await RunAsync();
        await RunAsync();
        var ended = await InDbAsync(db => db.Objects.SingleAsync(o => o.Id == ending.Id, Ct));
        Assert.Equal((LifecycleStates.Ended, ending.Data.ExpiresOn), (ended.LifecycleState, ended.LifecycleDate));
        Assert.Equal(2, (await Tasks(ending.Id)).Count);
    }

    [Fact]
    public async Task AnAnnouncedPriceAppliesFromItsDay()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        var person = (await TestAccounts.MeAsync(admin)).PersonId!.Value;
        var data = new ObjectData { Title = "Preis", Fields = new() { ["cost"] = "10", ["frequency"] = "monthly", ["startDate"] = Text(Today.AddYears(-2)) } };
        data.Prices = [new(Today.AddYears(-2), 8), new(Today.AddMonths(-3), 10), new(Today.AddDays(2), 12)];
        var contract = await CreateAsync(admin, person, data);
        Assert.Equal("10", contract.Data.Get("cost"));

        Assert.Null((await admin.GetFromJsonAsync<DashboardDto>("/api/dashboard", Ct))!.PriceTrend);
        await admin.PutAsync(new Uri("/api/dashboard/price-trend/true", UriKind.Relative), null, Ct);
        var dashboard = (await admin.GetFromJsonAsync<DashboardDto>("/api/dashboard", Ct))!;
        Assert.Equal((true, 25m), (dashboard.ShowPriceTrend, dashboard.PriceTrend));

        server.Clock.Advance(TimeSpan.FromDays(2));
        await RunAsync();
        Assert.Equal("12", (await InDbAsync(db => db.Objects.SingleAsync(o => o.Id == contract.Id, Ct))).Fields["cost"]);
    }

    [Fact]
    public async Task OldNoticePeriodsBecomeOptionsAndNothingIsLost()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        var person = (await TestAccounts.MeAsync(admin)).PersonId!.Value;
        var clear = await CreateAsync(admin, person, new() { Title = "Klar" });
        var unclear = await CreateAsync(admin, person, new() { Title = "Unklar", Notes = "Notiz" });
        await InDbAsync(async db =>
        {
            foreach (var (id, text) in new[] { (clear.Id, "3 Monate"), (unclear.Id, "siehe AGB") })
            {
                var item = await db.Objects.SingleAsync(o => o.Id == id, Ct);
                item.Fields = new(item.Fields) { ["noticePeriod"] = text };
            }

            return await db.SaveChangesAsync(Ct);
        });

        await NoticeUpgrade.RunAsync(server.Services, Ct);
        await NoticeUpgrade.RunAsync(server.Services, Ct);

        Assert.Equal("months3", (await InDbAsync(db => db.Objects.SingleAsync(o => o.Id == clear.Id, Ct))).Fields["noticePeriod"]);
        var kept = await InDbAsync(db => db.Objects.SingleAsync(o => o.Id == unclear.Id, Ct));
        Assert.Equal((string.Empty, "Notiz\nKündigungsfrist: siehe AGB"), (kept.Fields.GetValueOrDefault("noticePeriod", string.Empty), kept.Notes));
    }

    [Fact]
    public async Task TheCalendarNeedsItsSecretAddressAndFollowsTheSwitches()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        var person = (await TestAccounts.MeAsync(admin)).PersonId!.Value;
        var fields = new Dictionary<string, string> { ["cost"] = "9.99", ["frequency"] = "monthly", ["startDate"] = Text(Today.AddDays(-5)), ["renewal"] = "months12", ["noticePeriod"] = "months1" };
        await CreateAsync(admin, person, new() { Title = "Musik, Familie", ReminderWeeks = 4, Fields = new(fields) });
        await CreateAsync(admin, person, new() { Title = "Stiller Vertrag", Fields = new(fields) });

        var feed = (await (await admin.PostAsync(new Uri("/api/account/calendar", UriKind.Relative), null, Ct)).Content.ReadFromJsonAsync<CalendarFeedDto>(Ct))!;
        var path = new Uri(feed.Url!).PathAndQuery;
        Assert.Null((await admin.GetFromJsonAsync<CalendarFeedDto>("/api/account/calendar", Ct))!.Url);
        Assert.Equal("/calendar/…", CalendarEndpoints.MaskPath(path));

        using var app = server.CreateClient();
        var response = await app.GetAsync(new Uri(path, UriKind.Relative), Ct);
        Assert.Equal("text/calendar", response.Content.Headers.ContentType!.MediaType);
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.Contains("SUMMARY:Letzter Kündigungstag: Musik\\, Familie", text, StringComparison.Ordinal);
        Assert.DoesNotContain("9,99", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Stiller Vertrag", text, StringComparison.Ordinal);

        await admin.PutAsJsonAsync("/api/account/calendar", new CalendarFeedOptions(false, false, true), Ct);
        text = await app.GetStringAsync(new Uri(path, UriKind.Relative), Ct);
        Assert.Contains("Stiller Vertrag: 9\\,99 €", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Kündigungstag", text, StringComparison.Ordinal);

        await admin.PostAsync(new Uri("/api/account/calendar", UriKind.Relative), null, Ct);
        Assert.Equal(HttpStatusCode.NotFound, (await app.GetAsync(new Uri(path, UriKind.Relative), Ct)).StatusCode);
    }
}
