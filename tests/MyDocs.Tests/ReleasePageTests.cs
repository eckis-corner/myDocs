using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MyDocs.ApiClient;
using MyDocs.Shared;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Markdown;
using MyDocs.UI;
using MyDocs.UI.Components;
using MyDocs.UI.Components.Editor;
using MyDocs.UI.Help;
using MyDocs.UI.Pages;

namespace MyDocs.Tests;

/// <summary>Oberfläche der Freigabe (310), Sicherung im Texteditor (312), Markdown-Hilfe (313) und Gliederung (314).</summary>
public sealed class ReleasePageTests : BunitContext
{
    private static readonly Guid ObjectId = Guid.NewGuid();
    private static readonly Guid Id = Guid.NewGuid();
    private readonly FakeApi _api = new();
    private readonly List<string?> _notes = [];

    public ReleasePageTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
        AddAuthorization().SetAuthorized("Anna").SetRoles(HouseholdRoles.Member);
        _api.OnJson("GET /api/info", new AppInfoDto("0.1.0", 100));
    }

    private static DocumentVersionDto Version(int number, string? status, string file = "Liste.xlsx") =>
        new(number, file, "application/octet-stream", 12_000, DateTimeOffset.UtcNow, "Anna")
        {
            Status = status, Note = status == ReleaseStates.Released ? $"Notiz {number}" : null,
            ReleasedAt = status == ReleaseStates.Released ? DateTimeOffset.UtcNow : null, ReleasedByName = status == ReleaseStates.Released ? "Bea" : null,
        };

    private static DocumentDto Document(Guid id, string title, params DocumentVersionDto[] versions) =>
        new(id, title, null, null, versions, [ObjectId], CanEdit: true, DateTimeOffset.UtcNow, null);

    private IRenderedComponent<DocumentList> List(params DocumentDto[] documents)
    {
        _api.OnJson($"GET /api/objects/{ObjectId}/documents", documents.ToList());
        foreach (var document in documents)
        {
            _api.OnJson($"GET /api/documents/{document.Id}", document).On($"POST /api/documents/{document.Id}/release", request =>
            {
                _notes.Add(request.Content!.ReadFromJsonAsync<ReleaseRequest>().GetAwaiter().GetResult()!.Note);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(document) };
            }).OnJson($"POST /api/documents/{document.Id}/draft", document);
        }

        var list = Render<DocumentList>(p => p.Add(d => d.ObjectId, ObjectId).Add(d => d.CanEdit, true));
        list.WaitForAssertion(() => Assert.Equal(documents.Length, list.FindAll("tr.mydocs-document-row").Count));
        return list;
    }

    [Fact]
    public void TheTableShowsTheStatusAndOffersOnlyWhatFits()
    {
        var provider = Render<MudPopoverProvider>();
        var dialogs = Render<MudDialogProvider>();
        var list = List(Document(Id, "Entwurf", Version(2, ReleaseStates.Draft), Version(1, ReleaseStates.Released)),
            Document(Guid.NewGuid(), "Fertig", Version(1, ReleaseStates.Released)), Document(Guid.NewGuid(), "Scan", Version(1, null, "scan.pdf")));

        var states = list.FindAll("[data-testid=document-status]").Select(e => e.QuerySelector("[data-status]")?.GetAttribute("data-status")).ToList();
        Assert.Equal([ReleaseStates.Draft, ReleaseStates.Released, null], states);
        // „Neue Fassung“ gibt es nur beim freigegebenen Dokument.
        Assert.Single(list.FindAll("[data-testid=document-new-draft]"));

        list.FindAll("tr.mydocs-document-row")[0].QuerySelector("button[aria-label=Aktionen]")!.Click();
        provider.WaitForElement("[data-testid=document-discard-draft]");
        Assert.Empty(provider.FindAll("[data-testid=document-withdraw]"));
        provider.Find("[data-testid=document-publish]").Click();
        dialogs.WaitForElement("textarea[data-testid=release-note]").Input("Geprüft");
        dialogs.Find("[data-testid=release-ok]").Click();
        list.WaitForAssertion(() => Assert.Equal(["Geprüft"], _notes));
    }

    [Fact]
    public void ManyDraftsAreReleasedAtOnceAndOthersAreLeftAlone()
    {
        var dialogs = Render<MudDialogProvider>();
        Render<MudPopoverProvider>();
        var list = List(Document(Id, "Entwurf", Version(1, ReleaseStates.Draft)), Document(Guid.NewGuid(), "Fertig", Version(1, ReleaseStates.Released)));

        list.FindAll("[data-testid=selection-bar] input")[0].Change(true);
        list.FindAll("[data-testid=selection-bar] input")[1].Change(true);
        list.WaitForElement("[data-testid=bulk-release]").Click();
        dialogs.WaitForElement("[data-testid=release-ok]").Click();
        list.WaitForAssertion(() => Assert.Single(_notes));
        Assert.Contains($"POST /api/documents/{Id}/release", _api.Calls);
    }

    [Fact]
    public void TheHistoryListsEveryFassungWithStatusPersonAndNote()
    {
        var document = Document(Id, "Vertrag", Version(2, ReleaseStates.Draft), Version(1, ReleaseStates.Released));
        var dialogs = Render<MudDialogProvider>();
        Render<MudPopoverProvider>();
        _ = dialogs.InvokeAsync(() => Services.GetRequiredService<IDialogService>()
            .ShowAsync<DocumentHistoryDialog>("Vertrag", new DialogParameters<DocumentHistoryDialog> { { d => d.Document, document } }));

        var rows = dialogs.WaitForElement("[data-testid=document-history-table]").QuerySelectorAll("tbody tr");
        Assert.Equal(["2", "1"], dialogs.FindAll("[data-testid=history-number]").Select(e => e.TextContent));
        Assert.Contains("Entwurf", rows[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("Bea", rows[1].TextContent, StringComparison.Ordinal);
        Assert.Contains("Notiz 1", rows[1].TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTextEditorOffersTheBackupAndOnlySavesOnTheButton()
    {
        var saved = new List<TextSaveRequest>();
        var text = new TextDocumentDto(Id, "Notiz", "alt", 1, true) { Status = ReleaseStates.Draft, Revision = 3, Backup = "ungespeichert", BackupByName = "Anna", BackupAt = DateTimeOffset.UtcNow };
        _api.OnJson($"GET /api/documents/{Id}", Document(Id, "Notiz", Version(1, ReleaseStates.Draft, "Notiz.txt")))
            .OnJson($"POST /api/documents/{Id}/editor", new { })
            .OnJson($"GET /api/documents/{Id}/text", text)
            .On($"PUT /api/documents/{Id}/text", request =>
            {
                saved.Add(request.Content!.ReadFromJsonAsync<TextSaveRequest>().GetAwaiter().GetResult()!);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(text with { Text = "ungespeichert", Backup = null, Revision = 4 }) };
            });
        var page = Render<TextEditorPage>(p => p.Add(e => e.Id, Id));

        page.WaitForElement("[data-testid=editor-backup]");
        Assert.Equal("ungespeichert", page.Find("textarea").GetAttribute("value"));
        Assert.Empty(saved);
        page.Find("[data-testid=text-save]").Click();
        page.WaitForAssertion(() => Assert.True(page.Find("[data-testid=text-save]").HasAttribute("disabled")));
        Assert.Equal(("ungespeichert", (int?)3), (Assert.Single(saved).Text, saved[0].BaseRevision));
        Assert.Empty(page.FindAll("[data-testid=editor-backup]"));
    }

    [Fact]
    public void AReleasedTextIsReadOnlyAndOffersANewFassung()
    {
        _api.OnJson($"GET /api/documents/{Id}", Document(Id, "Notiz", Version(1, ReleaseStates.Released, "Notiz.txt")))
            .OnProblem($"POST /api/documents/{Id}/editor", DocumentErrors.Released, HttpStatusCode.Conflict)
            .OnJson($"GET /api/documents/{Id}/text", new TextDocumentDto(Id, "Notiz", "fertig", 1, false) { Status = ReleaseStates.Released });
        var page = Render<TextEditorPage>(p => p.Add(e => e.Id, Id));

        page.WaitForElement("[data-testid=text-readonly]");
        Assert.True(page.Find("textarea").HasAttribute("readonly"));
        Assert.Empty(page.FindAll("[data-testid=text-save]"));
        Assert.NotNull(page.Find("[data-testid=text-new-draft]"));
    }

    [Fact]
    public void TheOutlineIndentsSubchaptersAndDeletesSeveralAtOnce()
    {
        List<ChapterDto> chapters = [new("a", "A", 1, ""), new("a1", "A1", 2, ""), new("a2", "A2", 2, ""), new("b", "B", 1, ""), new("b1", "B1", 2, "")];
        var changes = 0;
        var dialogs = Render<MudDialogProvider>();
        Render<MudPopoverProvider>();
        var workspace = Render<ChapterWorkspace>(p => p.Add(w => w.Chapters, chapters).Add(w => w.Editing, true).Add(w => w.Changed, () => changes++));

        // Eine Ebene als ganze Zahl: Ein deutsches Komma in der Angabe ließ den Einzug früher verschwinden.
        Assert.Equal(["0", "1", "1", "0", "1"], workspace.FindAll("[data-testid=chapter-item]").Select(e => e.GetAttribute("style")!.Split(": ")[1]));

        workspace.Find("[data-testid=chapter-choose] input, input[data-testid=chapter-choose]").Change(true);
        Tick(0, true);
        Assert.Contains("(3)", workspace.Find("[data-testid=chapter-delete-chosen]").TextContent, StringComparison.Ordinal);
        Tick(3, true);
        Assert.True(workspace.Find("[data-testid=chapter-delete-chosen]").HasAttribute("disabled"));
        Assert.NotEmpty(workspace.FindAll("[data-testid=chapter-keep-one]"));
        Tick(2, false);
        Tick(4, false);

        workspace.Find("[data-testid=chapter-delete-chosen]").Click();
        Assert.Equal(5, chapters.Count);
        dialogs.WaitForElement(".mud-message-box__yes-button").Click();
        workspace.WaitForAssertion(() => Assert.Equal([("a2", 1), ("b1", 1)], chapters.Select(c => (c.Key, c.Level))));
        workspace.WaitForAssertion(() => Assert.Empty(workspace.FindAll("[data-testid=chapter-check]")));
        Assert.Equal(1, changes);

        void Tick(int index, bool on) => workspace.FindAll("[data-testid=chapter-item]")[index].QuerySelector("input")!.Change(on);
    }

    /// <summary>Die Hilfe zeigt nur, was der Editor auch annimmt, und in beiden Sprachen dasselbe.</summary>
    [Fact]
    public void EveryMarkdownSampleIsAllowedAndBothLanguagesMatch()
    {
        var service = new MarkdownService();
        var (german, english) = (MarkdownSamples.For("de"), MarkdownSamples.For("en"));
        Assert.Equal(german.Select(g => g.Samples.Length), english.Select(g => g.Samples.Length));
        foreach (var sample in german.Concat(english).SelectMany(g => g.Samples).Where(s => s.Rendered))
        {
            Assert.True(service.Validate(sample.Markdown, kontext: MarkdownReference.Example) is [], $"{sample.Name}: {string.Join("; ", service.Validate(sample.Markdown, kontext: MarkdownReference.Example))}");
        }

        var reference = Render<MarkdownReference>();
        Assert.Equal(german.Sum(g => g.Samples.Length), reference.FindAll("[data-testid=markdown-sample]").Count);
        Assert.Contains("Mietvertrag", reference.Markup, StringComparison.Ordinal);
    }
}
