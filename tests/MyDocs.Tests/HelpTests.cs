using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.ApiClient;
using MyDocs.Shared;
using MyDocs.Shared.Auth;
using MyDocs.Shared.Household;
using MyDocs.UI;
using MyDocs.UI.Help;
using MyDocs.UI.Layout;
using MyDocs.UI.Pages;

namespace MyDocs.Tests;

/// <summary>
/// Tutorial und Anleitung wie in myLife (Entscheidung 224) und das Menü unten in der Seitenleiste (225): Beide Sprachen
/// sind gleich gegliedert, alle Texte bleiben im erlaubten Markdown, Verweise führen nie ins Leere, und Verwaltung,
/// Tutorial, Anleitung und Konto stehen in dieser Reihenfolge unten.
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
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void AllTextsAreAllowedMarkdown(string language)
    {
        var texts = HelpContent.All[language];
        var all = texts.Tutorial.SelectMany(c => new[] { (c.Id, c.Intro), (c.Id, c.Text) })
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
        var all = texts.Tutorial.SelectMany(c => new[] { c.Title, c.Intro, c.Text })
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
            .Where(t => t.Page is not null && !routes.Contains(t.Page == "./" ? string.Empty : t.Page) && !areas.Contains(t.Page))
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

    [Fact]
    public void TutorialOpensTheRequestedChapterAndLinksOn()
    {
        var page = Open<TutorialPage>("tutorial?chapter=wiedervorlage");

        Assert.Equal("Vorgänge und Wiedervorlage", page.Find("[data-testid=chapter-title]").TextContent);
        var chapters = HelpContent.All["de"].Tutorial;
        var index = Array.FindIndex(chapters, c => c.Id == "wiedervorlage");
        Assert.Equal($"tutorial?chapter={chapters[index + 1].Id}", page.Find("[data-testid=chapter-next]").GetAttribute("href"));
        Assert.Equal($"tutorial?chapter={chapters[index - 1].Id}", page.Find("[data-testid=chapter-previous]").GetAttribute("href"));
        Assert.Contains(page.FindAll("a"), a => a.GetAttribute("href") == "guide?topic=pruefung");
    }

    [Fact]
    public void TutorialStartsWithTheFirstChapterAndEndsAtTheOverview()
    {
        var first = Render<TutorialPage>();
        Assert.Equal(HelpContent.All["de"].Tutorial[0].Title, first.Find("[data-testid=chapter-title]").TextContent);

        var last = Open<TutorialPage>($"tutorial?chapter={HelpContent.AdministrationChapter}");
        Assert.Equal("./", last.Find("[data-testid=chapter-finish]").GetAttribute("href"));
    }

    [Fact]
    public void GuideOpensTheRequestedTopic()
    {
        var page = Open<GuidePage>("guide?topic=passkeys");

        var topic = page.Find("[data-testid=topic-passkeys]");
        Assert.Contains("Passkey hinzufügen", topic.TextContent, StringComparison.Ordinal);
        Assert.Contains(page.FindAll("a"), a => a.GetAttribute("href") == "account/security");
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
            var page = Open<TutorialPage>("tutorial?chapter=wiedervorlage");
            Assert.Equal("Tasks and follow-ups", page.Find("[data-testid=chapter-title]").TextContent);
        }
        finally
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");
        }
    }

    /// <summary>In der unteren, immer sichtbaren Leiste: Verwaltung, darunter Tutorial und Anleitung direkt über „Konto“.</summary>
    [Fact]
    public void HelpLinksSitDirectlyAboveAccount()
    {
        AddAuthorization().SetAuthorized("Bea").SetRoles(HouseholdRoles.Member);

        var layout = Render<MainLayout>(p => p.Add(x => x.Body, (RenderFragment)(_ => { })));

        string[] order = ["nav-admin", "nav-tutorial", "nav-guide", "nav-account"];
        var bottom = layout.Find(".mydocs-nav-account");
        var items = bottom.QuerySelectorAll("[data-testid]").Select(e => e.GetAttribute("data-testid")).Where(order.Contains).ToList();
        Assert.Equal(order, items);
        Assert.Empty(layout.Find(".mydocs-nav-main").QuerySelectorAll(
            "[data-testid=nav-admin], [data-testid=nav-tutorial], [data-testid=nav-guide], [data-testid=nav-account], [data-testid=nav-trash]"));
        Assert.Equal("tutorial", layout.Find("[data-testid=nav-tutorial]").GetAttribute("href"));
        Assert.Equal("guide", layout.Find("[data-testid=nav-guide]").GetAttribute("href"));
    }

    /// <summary>Verwaltung: Protokoll und Papierkorb für alle, der Rest nur für Administratoren; Konto mit allen eigenen Seiten.</summary>
    [Fact]
    public void AdministrationAndAccountHoldTheirPages()
    {
        var member = AddAuthorization();
        member.SetAuthorized("Bea").SetRoles(HouseholdRoles.Member);
        var layout = Render<MainLayout>(p => p.Add(x => x.Body, (RenderFragment)(_ => { })));

        var admin = layout.Find("[data-testid=nav-admin]");
        Assert.NotNull(admin.QuerySelector("[data-testid=nav-audit]"));
        Assert.NotNull(admin.QuerySelector("[data-testid=nav-trash]"));
        Assert.Null(admin.QuerySelector("[data-testid=nav-settings]"));

        var account = layout.Find("[data-testid=nav-account]");
        var links = account.QuerySelectorAll("[data-testid]").Select(e => e.GetAttribute("data-testid")).ToList();
        Assert.Equal(["nav-notifications", "nav-security", "nav-profile", "nav-devices", "nav-mylife", "nav-logout"], links);

        member.SetRoles(HouseholdRoles.Member, HouseholdRoles.Admin);
        layout.Render();
        var adminLinks = layout.Find("[data-testid=nav-admin]").QuerySelectorAll("[data-testid]").Select(e => e.GetAttribute("data-testid")).ToList();
        Assert.Equal(["nav-audit", "nav-trash", "nav-settings", "nav-users", "nav-admin-audit", "nav-backup"], adminLinks);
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

    /// <summary>Tutorial und Anleitung gehen ohne Anmeldung; die Seitenleiste bleibt dann leer.</summary>
    [Fact]
    public void HelpWorksWithoutLogin()
    {
        AddAuthorization();

        var layout = Render<MainLayout>(p => p.Add(x => x.Body, (RenderFragment)(_ => { })));
        var tutorial = Render<TutorialPage>();

        Assert.Empty(layout.FindAll(".mydocs-nav"));
        Assert.NotEmpty(tutorial.FindAll("[data-testid=chapter-title]"));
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

    [GeneratedRegex("[äöüÄÖÜß]")]
    private static partial Regex Umlaut();

    [GeneratedRegex("`[^`]*`")]
    private static partial Regex Code();

    [GeneratedRegex("""@page "([^"{]*)"(?=\s)""")]
    private static partial Regex Route();
}
