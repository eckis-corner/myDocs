using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MyCommon.Catalog;
using MyDocs.ApiClient;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Auth;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;
using MyDocs.Shared.Tutorial;
using MyDocs.UI;
using MyDocs.UI.Help;
using MyDocs.UI.Layout;

namespace MyDocs.Tests;

/// <summary>Inhalt der Ersten Schritte (276, 293): Schlüssel, Automatik und Seiten passen zu dem, was myDocs kennt.</summary>
public sealed partial class FirstStepsContentTests
{
    [Fact]
    public void BothLanguagesHaveTheSameSteps()
    {
        static IEnumerable<string> Shape(HelpTexts texts) =>
            texts.FirstSteps.Select(s => $"{s.Id} {s.Role} {s.Page} {s.Check} {s.Icon} {string.Join(',', s.Topics)}");

        Assert.Equal(10, HelpContent.All["de"].FirstSteps.Length);

        Assert.Equal(Shape(HelpContent.All["de"]), Shape(HelpContent.All["en"]));
    }

    [Fact]
    public void KeysAreValidAndUnique()
    {
        var keys = HelpContent.All["de"].FirstSteps.Select(s => s.Id).ToList();

        Assert.All(keys, key => Assert.True(TutorialMarks.IsKey(key), key));
        Assert.Empty(keys.GroupBy(k => k).Where(g => g.Count() > 1).Select(g => g.Key));
    }

    /// <summary>Jede Automatik nennt eine Aktion, die das Protokoll wirklich schreibt, und Arten aus dem Katalog.</summary>
    [Fact]
    public void ChecksNameKnownActionsAndTypes()
    {
        var actions = typeof(AuditActions).GetFields().Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()!).ToHashSet(StringComparer.Ordinal);
        var types = ObjectCatalog.Types.Select(t => t.Key).ToHashSet(StringComparer.Ordinal);
        var checks = HelpContent.All["de"].FirstSteps.Where(s => s.Check is not null).SelectMany(s => s.Check!.Split('|')).ToList();

        Assert.NotEmpty(checks);
        Assert.All(checks, check => Assert.True(actions.Contains(check)
            || (check.Split(':') is [AuditActions.ObjectCreated, var type] && types.Contains(type)), check));
    }

    /// <summary>„Hier hin“ führt auf eine Seite, die es gibt.</summary>
    [Fact]
    public void StepPagesExist()
    {
        var routes = Directory.GetFiles(Path.Combine(ResourceParityTests.FindRepositoryRoot(), "src", "MyDocs.UI", "Pages"), "*.razor", SearchOption.AllDirectories)
            .SelectMany(f => Route().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value.TrimStart('/').Split('/')))
            .ToList();
        var pages = HelpContent.All["de"].FirstSteps.Select(s => s.Page).Distinct().ToList();

        Assert.All(pages, page => Assert.Contains(routes, route => Matches(route, page == "./" ? [string.Empty] : page.Split('?')[0].Split('/'))));
    }

    private static bool Matches(string[] route, string[] path) =>
        route.Length == path.Length && route.Zip(path).All(x => x.First == x.Second || (x.First.StartsWith('{') && x.Second.Length > 0));

    [GeneratedRegex("""@page "([^"]*)"(?=\s)""")]
    private static partial Regex Route();
}

/// <summary>Fortschritt am Konto (275, 276): Marken, Automatik aus dem Protokoll und „Von vorn beginnen“.</summary>
public sealed class FirstStepsServerTests(ServerFixture server) : IClassFixture<ServerFixture>
{
    private static CancellationToken Ct => Xunit.TestContext.Current.CancellationToken;

    [Fact]
    public async Task MarksAndRecognisedActionsBelongToTheAccount()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        using var member = await TestAccounts.CreateAsync(server, admin, $"tutorial-{Guid.NewGuid():N}@example.test", "Tina", HouseholdRoles.Member);
        var person = (await TestAccounts.MeAsync(member)).PersonId;

        var created = await member.PostAsJsonAsync("/api/objects",
            new ObjectSaveRequest("insurance", new ObjectData { Title = "Haftpflicht", Fields = new() { ["insuranceKind"] = "liability", ["insurer"] = "Alte Leipziger" } }, person, person), Ct);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);

        var progress = await GetAsync(member);
        Assert.Empty(progress.Marks);
        Assert.True(progress.Facts.ContainsKey($"{AuditActions.ObjectCreated}:insurance"));
        Assert.True(progress.Facts.ContainsKey(AuditActions.ObjectCreated));
        Assert.False(progress.Facts.ContainsKey(AuditActions.UserCreated));

        progress = await MarkAsync(member, "willkommen:suche", TutorialMarks.Done);
        progress = await MarkAsync(member, "desktop", TutorialMarks.Skipped);
        progress = await MarkAsync(member, "willkommen:suche", TutorialMarks.Open);
        Assert.Equal([("desktop", TutorialMarks.Skipped), ("willkommen:suche", TutorialMarks.Open)], progress.Marks.Select(m => (m.Key, m.State)));

        // Was die eine Person abhakt, sieht die andere nicht.
        var other = await GetAsync(admin);
        Assert.DoesNotContain(other.Marks, m => m.Key == "desktop");
        Assert.True(other.Facts.ContainsKey(AuditActions.UserCreated));

        foreach (var (key, state) in new[] { ("Böse", TutorialMarks.Done), (TutorialMarks.ResetKey, TutorialMarks.Done), ("willkommen:suche", "fertig"), ("a:b:c", TutorialMarks.Done) })
        {
            var response = await member.PutAsJsonAsync($"/api/account/tutorial/{Uri.EscapeDataString(key)}", new TutorialMarkRequest(state), Ct);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        var reset = await (await member.PostAsync(new Uri("/api/account/tutorial/reset", UriKind.Relative), null, Ct)).Content.ReadFromJsonAsync<TutorialProgressDto>(Ct);
        Assert.Equal([TutorialMarks.ResetKey], reset!.Marks.Select(m => m.Key));
        Assert.True(reset.Marks[0].At >= reset.Facts[$"{AuditActions.ObjectCreated}:insurance"]);

        using var anonymous = server.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(new Uri("/api/account/tutorial", UriKind.Relative), Ct)).StatusCode);
    }

    private static async Task<TutorialProgressDto> GetAsync(HttpClient client) => (await client.GetFromJsonAsync<TutorialProgressDto>("/api/account/tutorial", Ct))!;

    private static async Task<TutorialProgressDto> MarkAsync(HttpClient client, string key, string state)
    {
        var response = await client.PutAsJsonAsync($"/api/account/tutorial/{key}", new TutorialMarkRequest(state), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TutorialProgressDto>(Ct))!;
    }
}

/// <summary>Erste Schritte im Hilfefenster (276, 293): abhaken, Automatik, Knöpfe, Rollen, Zahl am Fragezeichen und Abschluss.</summary>
public sealed class FirstStepsPanelTests : BunitContext
{
    private static readonly DateTimeOffset Earlier = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
    private readonly FakeApi _api = new();
    private readonly Dictionary<string, TutorialMarkDto> _marks = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTimeOffset> _facts = new(StringComparer.Ordinal);
    private DateTimeOffset _now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    public FirstStepsPanelTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
        _api.OnJson("GET /api/setup/status", new SetupStatusDto(false))
            .OnProblem("GET /api/auth/me", "auth-required", HttpStatusCode.Unauthorized)
            .On("GET /api/account/tutorial", _ => Progress())
            .On("POST /api/account/tutorial/reset", _ =>
            {
                _marks.Clear();
                _marks[TutorialMarks.ResetKey] = new(TutorialMarks.ResetKey, TutorialMarks.Done, Tick());
                return Progress();
            });
        foreach (var key in HelpContent.All["de"].FirstSteps.Select(s => s.Id))
        {
            _api.On($"PUT /api/account/tutorial/{key}", request =>
            {
                var state = ((TutorialMarkRequest)((JsonContent)request.Content!).Value!).State;
                _marks[key] = new(key, state, Tick());
                return Progress();
            });
        }
    }

    [Fact]
    public async Task StepsAreTickedByHandAndRecognisedFromTheLog()
    {
        _facts[$"{AuditActions.ObjectCreated}:insurance"] = Earlier;
        var panel = await OpenAsync(HouseholdRoles.Member);
        Assert.Equal("recognised", State(panel, "eintraege-versicherung"));
        Assert.NotNull(panel.Find("[data-testid=step-eintraege-versicherung] [data-testid=step-recognised]"));
        Assert.Contains("1 von 10", panel.Find("[data-testid=first-steps-progress]").TextContent, StringComparison.Ordinal);

        // Haken herausnehmen: bleibt weg, bis die Handlung noch einmal geschieht.
        await TickAsync(panel, "eintraege-versicherung", false);
        panel.WaitForAssertion(() => Assert.Equal("open", State(panel, "eintraege-versicherung")));
        _facts[$"{AuditActions.ObjectCreated}:insurance"] = Tick();
        await panel.InvokeAsync(() => panel.Services.GetRequiredService<FirstStepsProgress>().RefreshAsync(force: true));
        panel.WaitForAssertion(() => Assert.Equal("recognised", State(panel, "eintraege-versicherung")));

        await TickAsync(panel, "haushalt-personen", true);
        panel.WaitForAssertion(() => Assert.Equal("done", State(panel, "haushalt-personen")));
        Assert.Equal(TutorialMarks.Done, _marks["haushalt:personen"].State);
    }

    /// <summary>Jeder Punkt führt über einen Link in seinen Bereich. Aus einer leeren Adresse macht MudBlazor einen Knopf, der nichts tut.</summary>
    [Fact]
    public async Task EveryStepHasALinkToItsPage()
    {
        var panel = await OpenAsync(HouseholdRoles.Member);

        Assert.Equal(HelpContent.Current.FirstSteps.Select(s => $"step-go-{s.Id.Replace(':', '-')} {s.Page}"),
            panel.FindAll("a[data-testid^=step-go-]").Select(a => $"{a.GetAttribute("data-testid")} {a.GetAttribute("href")}"));
    }

    /// <summary>Haken aus dem Tutorial bis 1.8 gelten weiter, auch übersprungene Aufgaben und Kapitel.</summary>
    [Fact]
    public async Task MarksFromTheOldTutorialStillCount()
    {
        _marks["willkommen:suche"] = new("willkommen:suche", TutorialMarks.Done, Earlier);
        _marks["konto:passkey"] = new("konto:passkey", TutorialMarks.Skipped, Earlier);
        _marks["haushalt"] = new("haushalt", TutorialMarks.Skipped, Earlier);
        var panel = await OpenAsync(HouseholdRoles.Member);

        Assert.All(["willkommen-suche", "konto-passkey", "haushalt-personen", "haushalt-ablageort"], step => Assert.Equal("done", State(panel, step)));
        Assert.Contains("4 von 10", panel.Find("[data-testid=first-steps-progress]").TextContent, StringComparison.Ordinal);

        // Auch aus einem übersprungenen Kapitel lässt sich ein einzelner Haken herausnehmen.
        await TickAsync(panel, "haushalt-personen", false);
        panel.WaitForAssertion(() => Assert.Equal("open", State(panel, "haushalt-personen")));
        Assert.Equal("done", State(panel, "haushalt-ablageort"));
    }

    /// <summary>Gäste sehen nur, was sie selbst tun können.</summary>
    [Fact]
    public async Task GuestsOnlySeeWhatTheyCanDo()
    {
        var panel = await OpenAsync(HouseholdRoles.Guest);

        Assert.Empty(panel.FindAll("[data-testid=step-eintraege-versicherung], [data-testid=step-posteingang-zuordnen]"));
        Assert.NotNull(panel.Find("[data-testid=step-wiedervorlage-erledigen]"));
    }

    [Fact]
    public async Task TheBadgeCountsOpenStepsAndTheLastTickCongratulates()
    {
        var steps = HelpContent.All["de"].FirstSteps;
        foreach (var step in steps.Skip(1))
        {
            _marks[step.Id] = new(step.Id, TutorialMarks.Done, Earlier);
        }

        AddAuthorization().SetAuthorized("Tina").SetRoles(HouseholdRoles.Member).SetClaims(new Claim(ClaimTypes.NameIdentifier, "tina"));
        var layout = Render<MainLayout>(p => p.Add(l => l.Body, "<p>Inhalt</p>"));
        layout.WaitForAssertion(() => Assert.Equal("1", layout.Find("[data-testid=nav-first-steps-count]").TextContent));

        await layout.Find("[data-testid=nav-first-steps]").ClickAsync(new());
        var box = $"input[data-testid=step-check-{steps[0].Id.Replace(':', '-')}]";
        layout.WaitForElement(box);
        await layout.Find(box).ChangeAsync(new ChangeEventArgs { Value = true });

        layout.WaitForAssertion(() => Assert.Empty(layout.FindAll("[data-testid=nav-first-steps-count]")));
        layout.WaitForAssertion(() => Assert.Contains("Erste Schritte abgeschlossen", layout.Markup, StringComparison.Ordinal));
        Assert.NotNull(layout.Find("[data-testid=first-steps-complete]"));
    }

    /// <summary>„Von vorn beginnen“ nimmt alle Haken, auch die erkannten: Was vorher im Protokoll steht, zählt nicht mehr.</summary>
    [Fact]
    public async Task StartingAgainClearsEverything()
    {
        _facts[$"{AuditActions.ObjectCreated}:insurance"] = Earlier;
        _marks["haushalt:personen"] = new("haushalt:personen", TutorialMarks.Done, Earlier);
        var panel = await OpenAsync(HouseholdRoles.Member);
        var dialogs = Render<MudDialogProvider>();
        Assert.Contains("2 von", panel.Find("[data-testid=first-steps-progress]").TextContent, StringComparison.Ordinal);

        // Nicht warten: Der Klick endet erst, wenn der Dialog beantwortet ist.
        panel.Find("[data-testid=first-steps-restart]").Click();
        dialogs.WaitForAssertion(() => Assert.Contains("Alle Haken werden entfernt", dialogs.Markup, StringComparison.Ordinal));
        await dialogs.FindAll("button").First(b => b.TextContent.Contains("Von vorn beginnen", StringComparison.Ordinal)).ClickAsync(new());

        panel.WaitForAssertion(() => Assert.Contains("0 von", panel.Find("[data-testid=first-steps-progress]").TextContent, StringComparison.Ordinal));
    }

    private static string? State(IRenderedComponent<HelpPanel> panel, string step) => panel.Find($"[data-testid=step-{step}]").GetAttribute("data-state");

    private static Task TickAsync(IRenderedComponent<HelpPanel> panel, string step, bool done) =>
        panel.Find($"input[data-testid=step-check-{step}]").ChangeAsync(new ChangeEventArgs { Value = done });

    private async Task<IRenderedComponent<HelpPanel>> OpenAsync(string role)
    {
        AddAuthorization().SetAuthorized("Tina").SetRoles(role).SetClaims(new Claim(ClaimTypes.NameIdentifier, "tina"));
        var panel = Render<HelpPanel>();
        panel.WaitForAssertion(() => Assert.True(Services.GetRequiredService<FirstStepsProgress>().IsLoaded));
        await panel.InvokeAsync(() => Services.GetRequiredService<HelpState>().ShowAsync(HelpView.FirstSteps));
        return panel;
    }

    private DateTimeOffset Tick() => _now = _now.AddMinutes(1);

    private HttpResponseMessage Progress() =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(new TutorialProgressDto([.. _marks.Values.OrderBy(m => m.Key, StringComparer.Ordinal)], new Dictionary<string, DateTimeOffset>(_facts))) };

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _api.Dispose();
        }

        base.Dispose(disposing);
    }
}
