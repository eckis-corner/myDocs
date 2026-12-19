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

/// <summary>Inhalt des Tutorials (275, 276): Schlüssel, Automatik und Seiten passen zu dem, was myDocs kennt.</summary>
public sealed partial class TutorialContentTests
{
    [Fact]
    public void BothLanguagesHaveTheSameSteps()
    {
        static IEnumerable<string> Shape(HelpTexts texts) => texts.Tutorial.SelectMany(c =>
            c.Steps.Select(s => $"{c.Id}:{s.Id} {c.Role} {s.Role} {s.Page} {s.Check}"));

        Assert.Equal(Shape(HelpContent.All["de"]), Shape(HelpContent.All["en"]));
    }

    [Fact]
    public void KeysAreValidAndUnique()
    {
        var keys = HelpContent.All["de"].Tutorial.SelectMany(c => c.Steps.Select(s => $"{c.Id}:{s.Id}").Prepend(c.Id)).ToList();

        Assert.All(keys, key => Assert.True(TutorialMarks.IsKey(key), key));
        Assert.Empty(keys.GroupBy(k => k).Where(g => g.Count() > 1).Select(g => g.Key));
    }

    /// <summary>Jede Automatik nennt eine Aktion, die das Protokoll wirklich schreibt, und Arten aus dem Katalog.</summary>
    [Fact]
    public void ChecksNameKnownActionsAndTypes()
    {
        var actions = typeof(AuditActions).GetFields().Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()!).ToHashSet(StringComparer.Ordinal);
        var types = ObjectCatalog.Types.Select(t => t.Key).ToHashSet(StringComparer.Ordinal);
        var checks = HelpContent.All["de"].Tutorial.SelectMany(c => c.Steps).Where(s => s.Check is not null).SelectMany(s => s.Check!.Split('|')).ToList();

        Assert.NotEmpty(checks);
        Assert.All(checks, check => Assert.True(check == TutorialStep.HelpOpened
            || actions.Contains(check)
            || (check.Split(':') is [AuditActions.ObjectCreated, var type] && types.Contains(type)), check));
    }

    /// <summary>„Hier hin“ führt auf eine Seite, die es gibt.</summary>
    [Fact]
    public void StepPagesExist()
    {
        var routes = Directory.GetFiles(Path.Combine(ResourceParityTests.FindRepositoryRoot(), "src", "MyDocs.UI", "Pages"), "*.razor", SearchOption.AllDirectories)
            .SelectMany(f => Route().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value.TrimStart('/').Split('/')))
            .ToList();
        var pages = HelpContent.All["de"].Tutorial.SelectMany(c => c.Steps).Where(s => s.Page is not null).Select(s => s.Page!).Distinct().ToList();

        Assert.All(pages, page => Assert.Contains(routes, route => Matches(route, page == "./" ? [string.Empty] : page.Split('?')[0].Split('/'))));
    }

    private static bool Matches(string[] route, string[] path) =>
        route.Length == path.Length && route.Zip(path).All(x => x.First == x.Second || (x.First.StartsWith('{') && x.Second.Length > 0));

    [GeneratedRegex("""@page "([^"]*)"(?=\s)""")]
    private static partial Regex Route();
}

/// <summary>Fortschritt am Konto (275, 276): Marken, Automatik aus dem Protokoll und „Von vorn beginnen“.</summary>
public sealed class TutorialServerTests(ServerFixture server) : IClassFixture<ServerFixture>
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

/// <summary>Das Tutorial im Hilfefenster (275–277): abhaken, überspringen, Automatik, Zahl am Doktorhut und Abschluss.</summary>
public sealed class TutorialPanelTests : BunitContext
{
    private static readonly DateTimeOffset Earlier = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
    private readonly FakeApi _api = new();
    private readonly Dictionary<string, TutorialMarkDto> _marks = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTimeOffset> _facts = new(StringComparer.Ordinal);
    private DateTimeOffset _now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    public TutorialPanelTests()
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
        foreach (var key in HelpContent.All["de"].Tutorial.SelectMany(c => c.Steps.Select(s => $"{c.Id}:{s.Id}").Prepend(c.Id)))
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
        var (help, panel) = await OpenAsync(HouseholdRoles.Member);

        await panel.InvokeAsync(() => help.ShowTutorialAsync("eintraege"));
        var insurance = panel.Find("[data-testid=step-versicherung]");
        Assert.Equal("recognised", insurance.GetAttribute("data-state"));
        Assert.NotNull(insurance.QuerySelector("[data-testid=step-recognised]"));
        Assert.Equal("1 von 5", panel.Find("[data-testid=chapter-status]").TextContent);

        // Haken herausnehmen: bleibt weg, bis die Handlung noch einmal geschieht.
        await panel.Find("input[data-testid=step-check-versicherung]").ChangeAsync(new ChangeEventArgs { Value = false });
        panel.WaitForAssertion(() => Assert.Equal("open", panel.Find("[data-testid=step-versicherung]").GetAttribute("data-state")));
        _facts[$"{AuditActions.ObjectCreated}:insurance"] = Tick();
        await panel.InvokeAsync(() => panel.Services.GetRequiredService<TutorialProgress>().RefreshAsync(force: true));
        panel.WaitForAssertion(() => Assert.Equal("recognised", panel.Find("[data-testid=step-versicherung]").GetAttribute("data-state")));

        await panel.Find("input[data-testid=step-check-zustaendig]").ChangeAsync(new ChangeEventArgs { Value = true });
        panel.WaitForAssertion(() => Assert.Equal("done", panel.Find("[data-testid=step-zustaendig]").GetAttribute("data-state")));
        Assert.Equal(TutorialMarks.Done, _marks["eintraege:zustaendig"].State);
        Assert.Equal("object/new/insurance", panel.Find("[data-testid=step-go-versicherung]").GetAttribute("href"));
    }

    /// <summary>Jedes „Hier hin“ ist ein Link. Aus einer leeren Adresse macht MudBlazor einen Knopf, der nichts tut.</summary>
    [Fact]
    public async Task EveryGoThereIsALink()
    {
        var (help, panel) = await OpenAsync(HouseholdRoles.Member);
        foreach (var chapter in panel.Services.GetRequiredService<TutorialProgress>().Chapters)
        {
            await panel.InvokeAsync(() => help.ShowTutorialAsync(chapter.Id));

            Assert.Equal(chapter.Steps.Where(s => s.Page is not null).Select(s => $"step-go-{s.Id} {s.Page}"),
                panel.FindAll("a[data-testid^=step-go-]").Select(a => $"{a.GetAttribute("data-testid")} {a.GetAttribute("href")}"));
        }

        await panel.InvokeAsync(() => help.ShowTutorialAsync("willkommen"));
        Assert.Equal("./", panel.Find("[data-testid=step-go-uebersicht]").GetAttribute("href"));
    }

    [Fact]
    public async Task StepsAndChaptersCanBeSkipped()
    {
        var (help, panel) = await OpenAsync(HouseholdRoles.Member);
        await panel.InvokeAsync(() => help.ShowTutorialAsync("desktop"));

        await panel.Find("[data-testid=step-skip-ordner]").ClickAsync(new());
        panel.WaitForAssertion(() => Assert.Equal("skipped", panel.Find("[data-testid=step-ordner]").GetAttribute("data-state")));
        Assert.Equal("Doch nötig", panel.Find("[data-testid=step-skip-ordner]").TextContent);
        Assert.Equal("1 von 4", panel.Find("[data-testid=chapter-status]").TextContent);

        await panel.Find("[data-testid=chapter-skip]").ClickAsync(new());
        panel.WaitForAssertion(() => Assert.Equal("Übersprungen", panel.Find("[data-testid=chapter-status]").TextContent));
        Assert.All(panel.FindAll("[data-testid^=step-][data-state]"), step => Assert.Equal("skipped", step.GetAttribute("data-state")));
        Assert.Empty(panel.FindAll("[data-testid^=step-skip-]"));
        Assert.Equal("Kapitel wieder aufnehmen", panel.Find("[data-testid=chapter-skip]").TextContent);
    }

    /// <summary>Gäste sehen nur, was sie selbst tun können; Aufgaben für Mitglieder fehlen auch in gemeinsamen Kapiteln.</summary>
    [Fact]
    public async Task GuestsOnlySeeWhatTheyCanDo()
    {
        var (help, panel) = await OpenAsync(HouseholdRoles.Guest);
        await panel.InvokeAsync(() => help.ShowTutorialAsync());

        Assert.Empty(panel.FindAll("[data-testid=chapter-eintraege], [data-testid=chapter-verwaltung]"));
        await panel.Find("[data-testid=chapter-wiedervorlage]").ClickAsync(new());
        Assert.Empty(panel.FindAll("[data-testid=step-anlegen], [data-testid=step-datei]"));
        Assert.NotNull(panel.Find("[data-testid=step-erledigen]"));
    }

    [Fact]
    public async Task OpeningTheGuideTicksItsStep()
    {
        var (help, panel) = await OpenAsync(HouseholdRoles.Member);

        await panel.InvokeAsync(() => help.ToggleGuideAsync());

        panel.WaitForAssertion(() => Assert.Equal(TutorialMarks.Done, _marks.GetValueOrDefault("willkommen:anleitung")?.State));
    }

    [Fact]
    public async Task TheBadgeCountsOpenChaptersAndTheLastTickCongratulates()
    {
        var chapters = HelpContent.All["de"].Tutorial.Where(c => c.Role is null or HouseholdRoles.Member).ToList();
        foreach (var chapter in chapters.Skip(1))
        {
            _marks[chapter.Id] = new(chapter.Id, TutorialMarks.Skipped, Earlier);
        }

        var welcome = chapters[0];
        foreach (var step in welcome.Steps.Skip(1))
        {
            _marks[$"{welcome.Id}:{step.Id}"] = new($"{welcome.Id}:{step.Id}", TutorialMarks.Done, Earlier);
        }

        AddAuthorization().SetAuthorized("Tina").SetRoles(HouseholdRoles.Member).SetClaims(new Claim(ClaimTypes.NameIdentifier, "tina"));
        var layout = Render<MainLayout>(p => p.Add(l => l.Body, "<p>Inhalt</p>"));
        layout.WaitForAssertion(() => Assert.Equal("1", layout.Find("[data-testid=nav-tutorial-count]").TextContent));

        var help = layout.Services.GetRequiredService<HelpState>();
        await layout.InvokeAsync(() => help.ShowTutorialAsync(welcome.Id));
        layout.WaitForElement($"input[data-testid=step-check-{welcome.Steps[0].Id}]");
        await layout.Find($"input[data-testid=step-check-{welcome.Steps[0].Id}]").ChangeAsync(new ChangeEventArgs { Value = true });

        layout.WaitForAssertion(() => Assert.Empty(layout.FindAll("[data-testid=nav-tutorial-count]")));
        layout.WaitForAssertion(() => Assert.Contains("Tutorial abgeschlossen", layout.Markup, StringComparison.Ordinal));
        await layout.InvokeAsync(() => help.ShowTutorialAsync());
        Assert.NotNull(layout.Find("[data-testid=tutorial-complete]"));
    }

    /// <summary>„Von vorn beginnen“ nimmt alle Haken, auch die erkannten: Was vorher im Protokoll steht, zählt nicht mehr.</summary>
    [Fact]
    public async Task StartingAgainClearsEverything()
    {
        _facts[$"{AuditActions.ObjectCreated}:insurance"] = Earlier;
        _marks["desktop"] = new("desktop", TutorialMarks.Skipped, Earlier);
        var (help, panel) = await OpenAsync(HouseholdRoles.Member);
        var dialogs = Render<MudDialogProvider>();
        await panel.InvokeAsync(() => help.ShowTutorialAsync());
        Assert.Contains("Übersprungen", panel.Find("[data-testid=chapter-desktop]").TextContent, StringComparison.Ordinal);

        // Nicht warten: Der Klick endet erst, wenn der Dialog beantwortet ist.
        panel.Find("[data-testid=tutorial-restart]").Click();
        dialogs.WaitForAssertion(() => Assert.Contains("Alle Haken werden entfernt", dialogs.Markup, StringComparison.Ordinal));
        await dialogs.FindAll("button").First(b => b.TextContent.Contains("Von vorn beginnen", StringComparison.Ordinal)).ClickAsync(new());

        panel.WaitForAssertion(() => Assert.DoesNotContain("Übersprungen", panel.Find("[data-testid=chapter-desktop]").TextContent, StringComparison.Ordinal));
        Assert.Contains("0 von", panel.Find("[data-testid=tutorial-progress]").TextContent, StringComparison.Ordinal);
    }

    private async Task<(HelpState Help, IRenderedComponent<HelpPanel> Panel)> OpenAsync(string role)
    {
        AddAuthorization().SetAuthorized("Tina").SetRoles(role).SetClaims(new Claim(ClaimTypes.NameIdentifier, "tina"));
        var help = Services.GetRequiredService<HelpState>();
        var panel = Render<HelpPanel>();
        panel.WaitForAssertion(() => Assert.True(Services.GetRequiredService<TutorialProgress>().IsLoaded));
        await panel.InvokeAsync(() => help.ShowTutorialAsync());
        return (help, panel);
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
