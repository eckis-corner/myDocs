using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MyDocs.ApiClient;
using MyDocs.Shared;
using MyDocs.Shared.Auth;
using MyDocs.Shared.Household;
using MyDocs.UI;
using MyDocs.UI.Components;
using MyDocs.UI.Help;
using MyDocs.UI.Layout;
using MyDocs.UI.Pages;

namespace MyDocs.Tests;

/// <summary>
/// Hilfefenster mit Ersten Schritten und Anleitung (224, 270) und das Menü unten in der Seitenleiste (225): Beide Sprachen
/// sind gleich gegliedert, alle Texte bleiben im erlaubten Markdown, Verweise führen nie ins Leere, und Verwaltung,
/// Hilfe und Konto stehen in dieser Reihenfolge unten.
/// </summary>
public sealed partial class HelpTests : BunitContext
{
    private readonly FakeApi _api = new();

    public HelpTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
        _api.OnJson("GET /api/setup/status", new SetupStatusDto(false))
            .OnProblem("GET /api/auth/me", "auth-required", HttpStatusCode.Unauthorized);
    }

    public static TheoryData<string> Languages => new() { "de", "en" };

    [Fact]
    public void BothLanguagesHaveTheSameStructure()
    {
        var german = HelpContent.All["de"];
        var english = HelpContent.All["en"];

        Assert.Equal(german.Tutorial.Select(c => (c.Id, string.Join(',', c.Topics))), english.Tutorial.Select(c => (c.Id, string.Join(',', c.Topics))));
        Assert.Equal(
            german.Tutorial.SelectMany(c => c.Steps.Select(s => (c.Id, c.Role))),
            english.Tutorial.SelectMany(c => c.Steps.Select(s => (c.Id, c.Role))));
        Assert.Equal(german.Guide.Select(p => p.Id), english.Guide.Select(p => p.Id));
        Assert.Equal(
            german.Guide.SelectMany(p => p.Topics).Select(t => (t.Id, t.Page, t.Steps.Length, t.Notes.Length)),
            english.Guide.SelectMany(p => p.Topics).Select(t => (t.Id, t.Page, t.Steps.Length, t.Notes.Length)));
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void IdsAreUniqueAndReferencesResolve(string language)
    {
        var texts = HelpContent.All[language];
        var topics = texts.Guide.SelectMany(p => p.Topics).ToList();

        Assert.Empty(texts.Tutorial.GroupBy(c => c.Id).Where(g => g.Count() > 1).Select(g => g.Key));
        Assert.Empty(texts.Guide.GroupBy(p => p.Id).Where(g => g.Count() > 1).Select(g => g.Key));
        Assert.Empty(topics.GroupBy(t => t.Id).Where(g => g.Count() > 1).Select(g => g.Key));

        var ids = topics.Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        var dangling = texts.Tutorial.SelectMany(c => c.Topics.Where(t => !ids.Contains(t)).Select(t => $"{c.Id} → {t}"));
        Assert.Empty(dangling);
        Assert.All(topics, t => Assert.NotEmpty(t.Steps));
        Assert.All(texts.Tutorial, c => Assert.NotEmpty(c.Topics));
        Assert.All(texts.Tutorial, c => Assert.NotEmpty(c.Steps));
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void AllTextsAreAllowedMarkdown(string language)
    {
        var texts = HelpContent.All[language];
        var all = texts.Tutorial.SelectMany(c => c.Steps.Select(x => (c.Id, x.Text)).Prepend((c.Id, c.Intro)))
            .Concat(texts.Guide.SelectMany(p => p.Topics).SelectMany(t =>
                new[] { t.Intro }.Concat(t.Steps).Concat(t.Notes).Select(text => (t.Id, text))));

        var errors = all.SelectMany(x => HelpMarkdown.Validate(x.Item2).Select(e => $"{x.Item1}: {e}")).ToList();

        Assert.Empty(errors);
    }

    /// <summary>Im Englischen keine Umlaute, außer in `Code`: Platzhalter wie {{Empfänger.Adresse}} heißen überall so.</summary>
    [Fact]
    public void EnglishContainsNoGerman()
    {
        var texts = HelpContent.All["en"];
        var all = texts.Tutorial.SelectMany(c => c.Steps.SelectMany(x => new[] { x.Title, x.Text }).Concat([c.Title, c.Intro]))
            .Concat(texts.Guide.SelectMany(p => new[] { p.Title, p.Description }))
            .Concat(texts.Guide.SelectMany(p => p.Topics).SelectMany(t =>
                new[] { t.Title, t.Who, t.Intro, t.PageName ?? string.Empty }.Concat(t.Steps).Concat(t.Notes)));

        Assert.DoesNotContain(all, text => Umlaut().IsMatch(Code().Replace(text, string.Empty)));
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void AdministrationComesLast(string language)
    {
        var texts = HelpContent.All[language];

        Assert.Equal(HelpContent.AdministrationChapter, texts.Tutorial[^1].Id);
        Assert.Equal(HelpContent.AdministrationPart, texts.Guide[^1].Id);
    }

    /// <summary>Jede Seite, auf die ein Thema verweist, gibt es; Bereiche nur, wenn myDocs sie führt.</summary>
    [Fact]
    public void LinkedPagesExist()
    {
        var root = ResourceParityTests.FindRepositoryRoot();
        var routes = Directory.GetFiles(Path.Combine(root, "src", "MyDocs.UI", "Pages"), "*.razor", SearchOption.AllDirectories)
            .SelectMany(f => Route().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value.TrimStart('/')))
            .ToHashSet(StringComparer.Ordinal);
        var areas = Areas.Visible.Select(a => $"area/{a.Number}").ToHashSet(StringComparer.Ordinal);

        var missing = HelpContent.All["de"].Guide.SelectMany(p => p.Topics)
            .Where(t => t.Page is not null && !routes.Contains(t.Page == "./" ? string.Empty : t.Page.Split('?')[0]) && !areas.Contains(t.Page))
            .Select(t => $"{t.Id} → {t.Page}");

        Assert.Empty(missing);
        Assert.Contains("tutorial", routes);
        Assert.Contains("guide", routes);
    }

    [Fact]
    public void MarkdownIsEncodedAndRendered()
    {
        var html = HelpMarkdown.ToHtml("""
            Text mit **fett** und <script>alert(1)</script>.

            - eins
            - zwei

            1. erstens
            2. zweitens

            > Hinweis

            | A | B |
            | --- | --- |
            | `x` | y |
            """);

        Assert.Contains("<strong>fett</strong>", html);
        Assert.DoesNotContain("<script>", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains("<ul><li>eins</li><li>zwei</li></ul>", html);
        Assert.Contains("<ol><li>erstens</li><li>zweitens</li></ol>", html);
        Assert.Contains("<blockquote>Hinweis</blockquote>", html);
        Assert.Contains("<th>A</th>", html);
        Assert.Contains("<td><code>x</code></td>", html);
        Assert.NotEmpty(HelpMarkdown.Validate("- Liste\nText"));
        Assert.NotEmpty(HelpMarkdown.Validate("**offen"));
    }

    /// <summary>Alle Themen, die Seiten und Dialoge dem Hilfefenster nennen, gibt es in der Anleitung.</summary>
    [Fact]
    public void WindowHelpNamesExistingTopics()
    {
        var ids = HelpContent.All["de"].Guide.SelectMany(p => p.Topics).Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        var sources = Directory.GetFiles(Path.Combine(ResourceParityTests.FindRepositoryRoot(), "src", "MyDocs.UI"), "*.razor", SearchOption.AllDirectories);
        var named = sources.Where(f => !f.EndsWith("HelpDialogTitle.razor", StringComparison.Ordinal)).SelectMany(f => WindowHelpTopics().Matches(File.ReadAllText(f))
            .SelectMany(m => TopicList().Matches(m.Groups[1].Value.Contains('?') ? string.Join(' ', Quoted().Matches(m.Groups[1].Value)) : m.Groups[1].Value))
            .Select(m => (File: Path.GetFileName(f), Topic: m.Value))).ToList();

        Assert.NotEmpty(named);
        Assert.DoesNotContain(named, n => !ids.Contains(n.Topic));
    }

    /// <summary>Die alte Adresse des Tutorials öffnet das Kapitel im Hilfefenster, auch ohne Anmeldung, und führt zur Anleitung.</summary>
    [Fact]
    public void TheTutorialAddressOpensTheModuleInThePanel()
    {
        AddAuthorization();
        var panel = Render<HelpPanel>();
        Open<TutorialPage>("tutorial?chapter=wiedervorlage");

        panel.WaitForAssertion(() => Assert.Equal("Vorgänge und Wiedervorlage", panel.Find("[data-testid=chapter-title]").TextContent));
        Assert.NotNull(panel.Find("[data-testid=help-topic-pruefung]"));
        Assert.EndsWith("/guide", Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal);
    }

    /// <summary>Die Übersicht zeigt die Themen der Seite; ein offener Dialog geht vor, danach gilt wieder die Seite.</summary>
    [Fact]
    public async Task ThePanelFollowsPageTabAndDialog()
    {
        AddAuthorization();
        var help = Services.GetRequiredService<HelpState>();
        var panel = Render<HelpPanel>();
        Assert.Empty(panel.FindAll("[data-testid=help-title]"));

        var dialog = new HelpContext("Dialog", ["anmelden"], HelpContextKind.Dialog);
        var tab = new HelpContext(null, ["suche"], HelpContextKind.Tab);
        await panel.InvokeAsync(() => help.ToggleGuideAsync());
        await panel.InvokeAsync(() => help.Register(new HelpContext("Seite", ["passkeys", "suche"], HelpContextKind.Page)));
        panel.WaitForAssertion(() => Assert.Equal("Seite", panel.Find("[data-testid=help-title]").TextContent));
        Assert.NotNull(panel.Find("[data-testid=help-page-topics] [data-testid=help-topic-passkeys]"));

        await panel.InvokeAsync(() => help.Register(tab));
        Assert.Equal(["suche", "passkeys"], help.Topics);

        await panel.InvokeAsync(() => help.Register(dialog));
        Assert.Equal(["anmelden"], help.Topics);
        panel.WaitForAssertion(() => Assert.Equal("Dialog", panel.Find("[data-testid=help-title]").TextContent));

        await panel.InvokeAsync(() => help.Unregister(dialog));
        await panel.InvokeAsync(() => help.Unregister(tab));
        Assert.Equal(["passkeys", "suche"], help.Topics);
    }

    /// <summary>Das Fragezeichen in der Titelzeile eines Dialogs öffnet die Hilfe zum Dialog; mit dem Dialog meldet sie sich ab.</summary>
    [Fact]
    public async Task DialogsHaveTheirOwnHelp()
    {
        AddAuthorization();
        var help = Services.GetRequiredService<HelpState>();
        Render<MudPopoverProvider>();
        var provider = Render<MudDialogProvider>();
        IDialogReference? dialog = null;
        await provider.InvokeAsync(async () => dialog = await Services.GetRequiredService<IDialogService>().ShowAsync<PriceChangeDialog>("Ein Dialog"));

        await provider.WaitForElement("[data-testid=dialog-help]").ClickAsync(new());
        Assert.True(help.ShowsGuide);
        Assert.Equal("Ein Dialog", help.Current?.Title);

        // Anders als das in der Kopfzeile schließt es nie, führt aber von einem Thema zur Hilfe des Dialogs.
        await provider.InvokeAsync(() => help.ShowTopicAsync("passkeys"));
        await provider.Find("[data-testid=dialog-help]").ClickAsync(new());
        Assert.True(help.ShowsGuide);
        Assert.Null(help.TopicId);
        Assert.Contains("vertraege-termine", help.Topics);

        await provider.InvokeAsync(() => dialog!.Close());
        provider.WaitForAssertion(() => Assert.Null(help.Current));
    }

    /// <summary>Der Kern von 270: Wer einem Thema folgt, behält es beim Seitenwechsel, bei Dialogen und nach dem Schließen.</summary>
    [Fact]
    public async Task AnOpenTopicStaysWhileWorkingElsewhere()
    {
        AddAuthorization();
        var help = Services.GetRequiredService<HelpState>();
        var page = new HelpContext("Sicherheit", ["passkeys", "suche"], HelpContextKind.Page);
        var panel = Render<HelpPanel>();
        await panel.InvokeAsync(() => help.Register(page));
        await panel.InvokeAsync(() => help.ToggleGuideAsync());
        await panel.Find("[data-testid=help-page-topics] [data-testid=help-topic-passkeys]").ClickAsync(new());
        var title = HelpContent.Topic("passkeys")!.Title;
        Assert.Equal(title, panel.Find("[data-testid=help-topic-title]").TextContent);
        Assert.True(help.StartsAtTop);

        await panel.InvokeAsync(() => help.Register(new HelpContext("Suche", ["suche"], HelpContextKind.Page), page));
        await panel.InvokeAsync(() => help.Register(new HelpContext("Dialog", ["anmelden"], HelpContextKind.Dialog)));
        Assert.Equal(title, panel.Find("[data-testid=help-topic-title]").TextContent);

        // Schließen und wieder öffnen führt an dieselbe Stelle; noch einmal „?“ zur Übersicht, dann zu.
        await panel.Find("[data-testid=help-close]").ClickAsync(new());
        Assert.Empty(panel.FindAll("[data-testid=help-topic-title]"));
        await panel.InvokeAsync(() => help.ToggleGuideAsync());
        Assert.Equal(("passkeys", false), (help.TopicId, help.StartsAtTop));
        await panel.InvokeAsync(() => help.ToggleGuideAsync());
        Assert.Equal("Dialog", panel.Find("[data-testid=help-title]").TextContent);
        await panel.InvokeAsync(() => help.ToggleGuideAsync());
        Assert.False(help.IsOpen);
    }

    /// <summary>Auf dem Handy verdeckt das Fenster die Seite: Ein Sprung dorthin schließt es, das Thema bleibt gemerkt.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task FollowingAPageLinkClosesThePanelOnlyWithoutRoom(bool wide, bool staysOpen)
    {
        JSInterop.Setup<bool>("myDocs.hasRoomForHelp").SetResult(wide);
        AddAuthorization();
        var help = Services.GetRequiredService<HelpState>();
        var panel = Render<HelpPanel>();
        await panel.InvokeAsync(() => help.ShowTopicAsync("passkeys"));

        Assert.Equal("account/security", panel.Find("[data-testid=help-go-to]").GetAttribute("href"));
        await panel.InvokeAsync(() => help.PageLinkFollowedAsync());

        Assert.Equal((staysOpen, "passkeys"), (help.IsOpen, help.TopicId));
    }

    [Fact]
    public async Task TheOverviewSearchesTheWholeGuide()
    {
        AddAuthorization();
        var help = Services.GetRequiredService<HelpState>();
        var panel = Render<HelpPanel>();
        await panel.InvokeAsync(() => help.ToggleGuideAsync());
        Assert.NotNull(panel.Find("[data-testid=help-part-vorgaenge]"));

        panel.Find("input[data-testid=help-search]").Input("Hauptschlüssel");
        // Die Suche wartet 200 ms auf weitere Eingaben; erst danach verschwinden die anderen Themen.
        panel.WaitForAssertion(() => Assert.Empty(panel.FindAll("[data-testid=help-topic-passkeys]")));
        Assert.NotNull(panel.Find("[data-testid=help-topic-hauptschluessel]"));

        panel.Find("input[data-testid=help-search]").Input("Quxbazfoo");
        panel.WaitForAssertion(() => Assert.NotNull(panel.Find("[data-testid=help-no-hits]")));
    }

    /// <summary>Die Ersten Schritte sind zum Lesen (272); ein Thema daraus führt mit „Zurück“ wieder ins Kapitel.</summary>
    [Fact]
    public async Task FirstStepsAreForReadingAndLeadIntoTheGuideAndBack()
    {
        AddAuthorization();
        var help = Services.GetRequiredService<HelpState>();
        var chapter = HelpContent.Current.Tutorial[0];
        var panel = Render<HelpPanel>();
        await panel.InvokeAsync(() => help.ToggleFirstStepsAsync());
        await panel.Find($"[data-testid=chapter-{chapter.Id}]").ClickAsync(new());

        Assert.Equal(chapter.Steps.Select((step, i) => $"{i + 1}. {step.Title}"), panel.FindAll("[data-testid^=step-] h4").Select(e => e.TextContent));
        Assert.Empty(panel.FindAll("input[type=checkbox], [role=progressbar]"));

        await panel.Find($"[data-testid=help-topic-{chapter.Topics[0]}]").ClickAsync(new());
        Assert.Equal(chapter.Topics[0], help.TopicId);
        await panel.Find("[data-testid=help-back]").ClickAsync(new());
        Assert.Equal(chapter.Title, panel.Find("[data-testid=chapter-title]").TextContent);

        await panel.Find("[data-testid=chapter-next]").ClickAsync(new());
        Assert.Equal(HelpContent.Current.Tutorial[1].Id, help.ChapterId);
        await panel.InvokeAsync(() => help.ToggleFirstStepsAsync());
        Assert.False(help.IsOpen);
    }

    /// <summary>Beim ersten Mal gehen die Ersten Schritte von selbst auf; danach gilt, was der Browser für das Konto gespeichert hat.</summary>
    [Fact]
    public async Task ThePanelOpensOnceAndThenRemembers()
    {
        JSInterop.Setup<bool>("myDocs.hasRoomForHelp").SetResult(true);
        JSInterop.Setup<string?>("myDocs.getHelpState", "bea").SetResult("""{"Open":false,"FirstSteps":true,"Chapter":"anmelden","Done":{"anmelden":[1]}}""");
        JSInterop.Setup<string?>("myDocs.getHelpState", "cem").SetResult("kaputt");
        JSInterop.Setup<string?>("myDocs.getHelpState", "dora").SetResult("""{"Open":true,"FirstSteps":false,"Chapter":null,"Topic":"passkeys"}""");
        JSInterop.Setup<string?>("myDocs.getHelpState", "emil").SetResult("""{"Open":true,"FirstSteps":false,"Chapter":null,"Topic":"gibt-es-nicht"}""");
        var help = Services.GetRequiredService<HelpState>();

        await help.LoadAsync("anna");
        Assert.True(help.IsOpen);
        Assert.Equal(HelpContent.WelcomeChapter, help.ChapterId);
        JSInterop.VerifyInvoke("myDocs.setHelpState");

        await help.LoadAsync(null);
        Assert.False(help.IsOpen);

        // Stand aus 1.7.2 mit abgehakten Schritten: Er zählt als „schon gesehen“, die Haken entfallen.
        await help.LoadAsync("bea");
        Assert.Equal((false, HelpView.FirstSteps, "anmelden"), (help.IsOpen, help.View, help.ChapterId));

        await help.LoadAsync(null);
        await help.LoadAsync("cem");
        Assert.Equal(HelpContent.WelcomeChapter, help.ChapterId);

        await help.LoadAsync(null);
        await help.LoadAsync("dora");
        Assert.Equal((true, "passkeys"), (help.ShowsGuide, help.TopicId));

        await help.LoadAsync(null);
        await help.LoadAsync("emil");
        Assert.Equal((true, null), (help.ShowsGuide, help.TopicId));
    }

    /// <summary>Angemeldet sieht man nur Kapitel, die man ausführen kann; die Verwaltung also nur als Administrator.</summary>
    [Fact]
    public async Task ModulesFollowTheRole()
    {
        var authorization = AddAuthorization();
        authorization.SetAuthorized("Bea");
        var help = Services.GetRequiredService<HelpState>();

        var panel = Render<HelpPanel>();
        await panel.InvokeAsync(() => help.ShowFirstStepsAsync());
        Assert.Empty(panel.FindAll($"[data-testid=chapter-{HelpContent.AdministrationChapter}]"));

        authorization.SetRoles("admin");
        panel.WaitForAssertion(() => Assert.NotNull(panel.Find($"[data-testid=chapter-{HelpContent.AdministrationChapter}]")));
    }

    [Fact]
    public void GuideOpensTheRequestedTopic()
    {
        var page = Open<GuidePage>("guide?topic=passkeys");

        var topic = page.Find("[data-testid=topic-passkeys]");
        Assert.Contains("Passkey hinzufügen", topic.TextContent, StringComparison.Ordinal);
        Assert.Contains(page.FindAll("a"), a => a.GetAttribute("href") == "account/security");

        page.Find("[data-testid=open-beside-passkeys]").Click();
        var help = Services.GetRequiredService<HelpState>();
        Assert.Equal((true, "passkeys"), (help.ShowsGuide, help.TopicId));
    }

    [Fact]
    public void GuideSearchFindsTopicsAndSaysWhenThereIsNothing()
    {
        var page = Render<GuidePage>();

        page.Find("input[data-testid=guide-search]").Input("Hauptschlüssel");
        // Die Suche wartet 200 ms auf weitere Eingaben; erst danach verschwinden die anderen Themen.
        page.WaitForAssertion(() => Assert.Empty(page.FindAll("[data-testid=topic-passkeys]")));
        Assert.NotNull(page.Find("[data-testid=topic-hauptschluessel]"));

        page.Find("input[data-testid=guide-search]").Input("Quxbazfoo");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=guide-no-hits]")));
    }

    [Fact]
    public void EnglishPagesUseEnglishContent()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
        try
        {
            AddAuthorization();
            var panel = Render<HelpPanel>();
            Open<TutorialPage>("tutorial?chapter=wiedervorlage");
            panel.WaitForAssertion(() => Assert.Equal("Tasks and follow-ups", panel.Find("[data-testid=chapter-title]").TextContent));
        }
        finally
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");
        }
    }

    /// <summary>In der unteren, immer sichtbaren Leiste: Verwaltung, darunter „Hilfe“ mit Ersten Schritten und Anleitung direkt über „Konto“ (273).</summary>
    [Fact]
    public void HelpLinksSitDirectlyAboveAccount()
    {
        AddAuthorization().SetAuthorized("Bea").SetRoles(HouseholdRoles.Member);

        var layout = Render<MainLayout>(p => p.Add(x => x.Body, (RenderFragment)(_ => { })));

        string[] order = ["nav-admin", "nav-help", "nav-first-steps", "nav-guide", "nav-account"];
        var bottom = layout.Find(".mydocs-nav-account");
        var items = bottom.QuerySelectorAll("[data-testid]").Select(e => e.GetAttribute("data-testid")).Where(order.Contains).ToList();
        Assert.Equal(order, items);
        Assert.Empty(layout.Find(".mydocs-nav-main").QuerySelectorAll(
            "[data-testid=nav-admin], [data-testid=nav-first-steps], [data-testid=nav-guide], [data-testid=nav-account], [data-testid=nav-trash]"));
        Assert.Equal(2, layout.Find("[data-testid=nav-help]").QuerySelectorAll("[data-testid=nav-first-steps], [data-testid=nav-guide]").Length);
        Assert.Equal("guide", layout.Find("[data-testid=nav-guide]").GetAttribute("href"));
    }

    /// <summary>Verwaltung ist wie in myLife ein Link auf eine Seite mit Reitern; Konto mit allen eigenen Seiten.</summary>
    [Fact]
    public void AdministrationAndAccountHoldTheirPages()
    {
        AddAuthorization().SetAuthorized("Bea").SetRoles(HouseholdRoles.Member);
        var layout = Render<MainLayout>(p => p.Add(x => x.Body, (RenderFragment)(_ => { })));

        Assert.Equal("admin", layout.Find("[data-testid=nav-admin]").GetAttribute("href"));
        Assert.Empty(layout.FindAll("[data-testid=nav-audit], [data-testid=nav-trash], [data-testid=nav-settings], [data-testid=nav-users]"));

        var account = layout.Find("[data-testid=nav-account]");
        var links = account.QuerySelectorAll("[data-testid]").Select(e => e.GetAttribute("data-testid")).ToList();
        Assert.Equal(["nav-notifications", "nav-calendar", "nav-security", "nav-profile", "nav-devices", "nav-mylife", "nav-logout"], links);
    }

    /// <summary>„Konto“ in der Seitenleiste endet mit „Abmelden“; das führt zur Anmeldeseite.</summary>
    [Fact]
    public async Task TheAccountGroupEndsWithLogout()
    {
        _api.On("POST /api/auth/logout", _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        AddAuthorization().SetAuthorized("Bea").SetRoles(HouseholdRoles.Member);
        var navigation = Services.GetRequiredService<NavigationManager>();

        var layout = Render<MainLayout>(p => p.Add(x => x.Body, (RenderFragment)(_ => { })));
        await layout.Find("[data-testid=nav-account] button").ClickAsync(new());

        var logout = layout.Find("[data-testid=nav-account] [data-testid=nav-logout]");
        Assert.Equal("Abmelden", logout.TextContent.Trim());
        await logout.ClickAsync(new());
        layout.WaitForAssertion(() => Assert.EndsWith("/login", navigation.Uri, StringComparison.Ordinal), TimeSpan.FromSeconds(10));
        Assert.Contains("POST /api/auth/logout", _api.Calls);
    }

    /// <summary>Erste Schritte und Anleitung gehen ohne Anmeldung; die Seitenleiste bleibt dann leer.</summary>
    [Fact]
    public void HelpWorksWithoutLogin()
    {
        AddAuthorization();

        var layout = Render<MainLayout>(p => p.Add(x => x.Body, (RenderFragment)(_ => { })));

        Assert.Empty(layout.FindAll(".mydocs-nav"));
        Assert.NotNull(layout.Find("[data-testid=help-toggle]"));
        Assert.DoesNotContain(typeof(TutorialPage).GetCustomAttributes(true), a => a is Microsoft.AspNetCore.Authorization.AuthorizeAttribute);
        Assert.DoesNotContain(typeof(GuidePage).GetCustomAttributes(true), a => a is Microsoft.AspNetCore.Authorization.AuthorizeAttribute);
    }

    /// <summary>Parameter aus der Adresse kommen in bUnit nur über den NavigationManager.</summary>
    private IRenderedComponent<TPage> Open<TPage>(string uri)
        where TPage : IComponent
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo(uri);
        return Render<TPage>();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _api.Dispose();
        }

        base.Dispose(disposing);
    }

    [GeneratedRegex("""<(?:WindowHelp|HelpDialogTitle)[^\n]* Topics="(@\([^\n]*\)|[^"]*)" />""")]
    private static partial Regex WindowHelpTopics();

    [GeneratedRegex("\"[^\"]*\"")]
    private static partial Regex Quoted();

    [GeneratedRegex("[a-z0-9-]+")]
    private static partial Regex TopicList();

    [GeneratedRegex("[äöüÄÖÜß]")]
    private static partial Regex Umlaut();

    [GeneratedRegex("`[^`]*`")]
    private static partial Regex Code();

    [GeneratedRegex("""@page "([^"{]*)"(?=\s)""")]
    private static partial Regex Route();
}
