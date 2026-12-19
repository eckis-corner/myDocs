using System.Globalization;
using System.Net.Http.Json;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MyDocs.ApiClient;
using MyDocs.Shared;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.UI;
using MyDocs.UI.Components;

namespace MyDocs.Tests;

public sealed class DocumentPageTests : BunitContext
{
    private static readonly Guid ObjectId = Guid.NewGuid();
    private readonly FakeApi _api = new();

    public DocumentPageTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
        AddAuthorization().SetAuthorized("Anna").SetRoles(HouseholdRoles.Member);
        var now = DateTimeOffset.UtcNow;
        _api.OnJson("GET /api/info", new AppInfoDto("0.1.0", 100))
            .OnJson($"GET /api/objects/{ObjectId}/documents", new List<DocumentDto>
            {
                new(Guid.NewGuid(), "Police 2026", new DateOnly(2026, 1, 15), null,
                    [new(2, "police.pdf", "application/pdf", 250_000, now, "Anna"), new(1, "police.pdf", "application/pdf", 240_000, now.AddDays(-30), "Bea")],
                    [ObjectId], CanEdit: true, now, null) { Kind = "policy" },
                new(Guid.NewGuid(), "Haushaltsbuch", null, null, [new(1, "budget.xlsx", "application/vnd.ms-excel", 12_000, now, "Anna")], [ObjectId], CanEdit: true, now, null),
            });
    }

    [Fact]
    public void InTheBrowserOfficeFilesOpenInWordOrLibreOfficeOverWebDav()
    {
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        _api.OnJson($"GET /api/objects/{ObjectId}/documents", new List<DocumentDto>
            {
                new(id, "Brief", null, null, [new(1, "Brief.docx", "application/octet-stream", 12_000, now, "Anna")], [ObjectId], CanEdit: true, now, null)
                    { EditMode = MyDocs.Shared.Templates.EditModes.Checkout },
            })
            .OnJson($"POST /api/documents/{id}/webdav", new WebDavLinkDto("https://mydocs.example.test/dav/abc/Brief.docx", "Brief.docx", now.AddDays(1)));
        var navigation = Services.GetRequiredService<Bunit.TestDoubles.BunitNavigationManager>();
        var list = Render<DocumentList>(p => p.Add(d => d.ObjectId, ObjectId).Add(d => d.CanEdit, true));

        var button = list.WaitForElement("[data-testid=document-edit-office]");
        Assert.Equal("In Word bearbeiten", button.GetAttribute("aria-label"));
        button.Click();
        list.WaitForAssertion(() => Assert.Equal("ms-word:ofe|u|https://mydocs.example.test/dav/abc/Brief.docx", navigation.History.FirstOrDefault()?.Uri));
        Assert.Contains($"POST /api/documents/{id}/webdav", _api.Calls);
    }

    [Fact]
    public void TheListSwitchesToArchiveAndTrash()
    {
        var now = DateTimeOffset.UtcNow;
        DocumentDto Document(string title) => new(Guid.NewGuid(), title, null, null, [new(1, "a.pdf", "application/pdf", 1000, now, "Anna")], [ObjectId], CanEdit: true, now, null);
        var deleted = Guid.NewGuid();
        _api.OnJson($"GET /api/objects/{ObjectId}/documents", new List<DocumentDto> { Document("Neu"), Document("Alt") with { Archived = true, ArchivedManually = true } })
            .OnJson("GET /api/documents/shelf", new List<ShelfDocumentDto> { new(deleted, "D-000009", "Gelöscht", null, null, "a.pdf", "application/pdf", null, [], true, false, now) })
            .OnJson($"POST /api/documents/{deleted}/restore", new { });
        var list = Render<DocumentList>(p => p.Add(d => d.ObjectId, ObjectId).Add(d => d.CanEdit, true));
        list.WaitForAssertion(() => Assert.Contains("Neu", Assert.Single(list.FindAll("tr.mydocs-document-row")).TextContent, StringComparison.Ordinal));

        list.Find("[data-testid=list-view-archive]").Click();
        list.WaitForAssertion(() => Assert.Contains("Alt", Assert.Single(list.FindAll("tr.mydocs-document-row")).TextContent, StringComparison.Ordinal));

        list.Find("[data-testid=list-view-trash]").Click();
        list.WaitForElement("[data-testid=shelf-back]").Click();
        list.WaitForAssertion(() => Assert.Contains($"POST /api/documents/{deleted}/restore", _api.Calls));
    }

    [Fact]
    public void DocumentsShowTheirVersionsAndSizes()
    {
        var list = Render<DocumentList>(p => p.Add(d => d.ObjectId, ObjectId).Add(d => d.CanEdit, true));

        list.WaitForAssertion(() => Assert.Equal(2, list.FindAll("tr.mydocs-document-row").Count));
        Assert.Contains("244,1 KB", list.Markup, StringComparison.Ordinal);
        Assert.Contains("2 Versionen", list.Markup, StringComparison.Ordinal);
        Assert.Contains("15.01.2026", list.Markup, StringComparison.Ordinal);
        // Office-Dateien nur als Download, keine Vorschau.
        Assert.Contains("download=true", list.FindAll("tr.mydocs-document-row")[1].InnerHtml, StringComparison.Ordinal);
    }

    [Fact]
    public void EachDocumentShowsTheIconOfItsFileType()
    {
        var list = Render<DocumentList>(p => p.Add(d => d.ObjectId, ObjectId).Add(d => d.CanEdit, true));

        list.WaitForAssertion(() => Assert.Equal(2, list.FindAll("tr.mydocs-document-row").Count));
        var kinds = list.FindAll("[data-testid=document-type]").Select(e => e.GetAttribute("data-kind")).ToList();
        Assert.Equal([FileTypeIcons.Pdf, FileTypeIcons.Excel], kinds);
    }

    [Fact]
    public void DocumentsShowTitleAndDocumentKind()
    {
        var list = Render<DocumentList>(p => p.Add(d => d.ObjectId, ObjectId).Add(d => d.CanEdit, true));

        list.WaitForAssertion(() => Assert.Equal(2, list.FindAll("tr.mydocs-document-row").Count));
        Assert.Contains("Titel", list.Find("thead").TextContent, StringComparison.Ordinal);
        Assert.Contains("Dokumentart", list.Find("thead").TextContent, StringComparison.Ordinal);
        var kinds = list.FindAll("[data-testid=document-kind]").Select(e => e.TextContent.Trim()).ToList();
        Assert.Equal(["Police / Versicherungsschein", "–"], kinds);
    }

    [Theory]
    [InlineData("Vertrag.DOCX", null, FileTypeIcons.Word)]
    [InlineData("alt.doc", null, FileTypeIcons.Word)]
    [InlineData("brief.odt", null, FileTypeIcons.Word)]
    [InlineData("liste.xlsm", null, FileTypeIcons.Excel)]
    [InlineData("export.csv", null, FileTypeIcons.Excel)]
    [InlineData("folien.pptx", null, FileTypeIcons.PowerPoint)]
    [InlineData("scan.pdf", null, FileTypeIcons.Pdf)]
    [InlineData("foto.HEIC", null, FileTypeIcons.Image)]
    [InlineData("ohne-endung", "application/pdf", FileTypeIcons.Pdf)]
    [InlineData("ohne-endung", "image/jpeg", FileTypeIcons.Image)]
    [InlineData("archiv.zip", "application/zip", FileTypeIcons.Other)]
    public void FileTypeFollowsTheExtensionThenTheContentType(string fileName, string? contentType, string expected) =>
        Assert.Equal(expected, FileTypeIcons.KindOf(fileName, contentType));

    private static List<string> Titles(IRenderedComponent<DocumentList> list) =>
        [.. list.FindAll("tr.mydocs-document-row").Select(r => r.QuerySelector("a")!.TextContent.Trim())];

    [Fact]
    public void EveryColumnSortsUpAndDown()
    {
        var list = Render<DocumentList>(p => p.Add(d => d.ObjectId, ObjectId).Add(d => d.CanEdit, true));
        list.WaitForAssertion(() => Assert.Equal(2, list.FindAll("tr.mydocs-document-row").Count));

        Assert.Equal(6, list.FindAll("thead .mud-table-sort-label").Count);
        list.FindAll("thead .mud-table-sort-label")[1].Click();
        list.WaitForAssertion(() => Assert.Equal(["Haushaltsbuch", "Police 2026"], Titles(list)));
        list.FindAll("thead .mud-table-sort-label")[1].Click();
        list.WaitForAssertion(() => Assert.Equal(["Police 2026", "Haushaltsbuch"], Titles(list)));

        // Größe: aufsteigend steht das kleine Haushaltsbuch vorn.
        list.FindAll("thead .mud-table-sort-label")[4].Click();
        list.WaitForAssertion(() => Assert.Equal(["Haushaltsbuch", "Police 2026"], Titles(list)));
    }

    [Fact]
    public async Task ColumnFiltersNarrowTheListAndHidingThemShowsAllAgain()
    {
        var (list, popover, _) = RenderWithProviders(2);
        Assert.Empty(list.FindAll("[data-testid=document-filters]"));

        list.Find("[data-testid=document-filter-toggle]").Click();
        list.Find("input[data-testid=document-filter-title]").Input("budget");
        list.WaitForAssertion(() => Assert.Equal(["Haushaltsbuch"], Titles(list)));

        list.Find("input[data-testid=document-filter-title]").Input(string.Empty);
        list.Find("input[data-testid=document-filter-date]").Input("2025");
        list.WaitForAssertion(() => Assert.NotEmpty(list.FindAll("[data-testid=document-filter-empty]")));
        list.Find("input[data-testid=document-filter-date]").Input("2026");
        list.WaitForAssertion(() => Assert.Equal(["Police 2026"], Titles(list)));

        list.Find("[data-testid=document-filter-reset]").Click();
        list.WaitForAssertion(() => Assert.Equal(2, Titles(list).Count));

        // Größe in MB von–bis: die Police hat rund 0,24 MB, das Haushaltsbuch rund 0,01 MB.
        list.Find("input[data-testid=document-filter-size-from]").Input("0,1");
        list.WaitForAssertion(() => Assert.Equal(["Police 2026"], Titles(list)));
        list.Find("input[data-testid=document-filter-size-from]").Input(string.Empty);
        list.Find("input[data-testid=document-filter-size-to]").Input("0,1");
        list.WaitForAssertion(() => Assert.Equal(["Haushaltsbuch"], Titles(list)));
        list.Find("[data-testid=document-filter-reset]").Click();

        // Versionen von–bis: nur die Police hat zwei.
        list.Find("input[data-testid=document-filter-versions-from]").Input("2");
        list.WaitForAssertion(() => Assert.Equal(["Police 2026"], Titles(list)));
        list.Find("input[data-testid=document-filter-versions-to]").Input("1");
        list.WaitForAssertion(() => Assert.NotEmpty(list.FindAll("[data-testid=document-filter-empty]")));
        list.Find("[data-testid=document-filter-reset]").Click();
        list.WaitForAssertion(() => Assert.Equal(2, Titles(list).Count));

        var kindSelect = list.FindComponents<MudBlazor.MudSelect<string>>()[1];
        await list.InvokeAsync(kindSelect.Instance.OpenMenu);
        popover.WaitForElement(".mud-list-item").Click();
        list.WaitForAssertion(() => Assert.Equal(["Police 2026"], Titles(list)));

        list.Find("[data-testid=document-filter-toggle]").Click();
        list.WaitForAssertion(() => Assert.Equal(2, Titles(list).Count));
        Assert.Empty(list.FindAll("[data-testid=document-filters]"));
    }

    [Fact]
    public void ReadersSeeNoUploadButton()
    {
        var list = Render<DocumentList>(p => p.Add(d => d.ObjectId, ObjectId).Add(d => d.CanEdit, false));

        list.WaitForAssertion(() => Assert.Equal(2, list.FindAll("tr.mydocs-document-row").Count));
        Assert.Empty(list.FindAll("[data-testid=document-upload]"));
    }

    [Fact]
    public void ChoosingAFileUploadsIt()
    {
        _api.OnJson($"POST /api/objects/{ObjectId}/documents", new DocumentDto(Guid.NewGuid(), "neu", null, null,
            [new(1, "neu.pdf", "application/pdf", 3, DateTimeOffset.UtcNow, "Anna")], [ObjectId], true, DateTimeOffset.UtcNow, null));
        var list = Render<DocumentList>(p => p.Add(d => d.ObjectId, ObjectId).Add(d => d.CanEdit, true));
        list.WaitForAssertion(() => Assert.NotEmpty(list.FindAll("tr.mydocs-document-row")));

        list.FindComponents<InputFile>()[0].UploadFiles(InputFileContent.CreateFromText("PDF", "neu.pdf", contentType: "application/pdf"));

        list.WaitForAssertion(() => Assert.Contains($"POST /api/objects/{ObjectId}/documents", _api.Calls));
    }

    /// <summary>Schon vorhanden (300): erst fragen, dann je nach Wahl lassen, trotzdem hochladen oder als neue Version ablegen.</summary>
    [Theory]
    [InlineData("duplicate-skip", false, false)]
    [InlineData("duplicate-upload", true, false)]
    [InlineData("duplicate-version", false, true)]
    public async Task UploadingAKnownFileAsksFirst(string choice, bool again, bool version)
    {
        var known = Guid.NewGuid();
        var created = new DocumentDto(known, "Police", null, null, [new(1, "neu.pdf", "application/pdf", 3, DateTimeOffset.UtcNow, "Anna")], [ObjectId], true, DateTimeOffset.UtcNow, null);
        var queries = new List<string>();
        _api.On($"POST /api/objects/{ObjectId}/documents", request =>
            {
                queries.Add(request.RequestUri!.Query);
                return request.RequestUri.Query.Length == 0
                    ? new HttpResponseMessage { Content = System.Net.Http.Json.JsonContent.Create(created) }
                    : new HttpResponseMessage(System.Net.HttpStatusCode.Conflict)
                    {
                        Content = System.Net.Http.Json.JsonContent.Create(new
                        {
                            title = DocumentErrors.Duplicate,
                            duplicates = new[] { new DuplicateDto(known, "D-000007", "Police", "neu.pdf", DateTimeOffset.UtcNow, false, new DocumentObjectRefDto(ObjectId, "Hausrat", "insurance"), true) },
                        }),
                    };
            })
            .OnJson($"POST /api/documents/{known}/versions", created);
        var provider = Render<MudDialogProvider>();
        var list = Render<DocumentList>(p => p.Add(d => d.ObjectId, ObjectId).Add(d => d.CanEdit, true));
        list.WaitForAssertion(() => Assert.NotEmpty(list.FindAll("tr.mydocs-document-row")));

        // UploadFiles kehrt erst zurück, wenn der Dialog beantwortet ist.
        var input = list.FindComponents<InputFile>()[0];
        var upload = Task.Run(() => input.UploadFiles(InputFileContent.CreateFromText("PDF", "neu.pdf", contentType: "application/pdf")), Xunit.TestContext.Current.CancellationToken);

        Assert.Contains("D-000007", provider.WaitForElement("[data-testid=duplicate-match]").TextContent, StringComparison.Ordinal);
        Assert.Equal($"object/{ObjectId}", provider.Find("[data-testid=duplicate-link]").GetAttribute("href"));
        provider.Find($"[data-testid={choice}]").Click();
        provider.WaitForAssertion(() => Assert.Empty(provider.FindAll("[data-testid=duplicate-match]")));
        list.WaitForAssertion(() => Assert.Equal(version, _api.Calls.Contains($"POST /api/documents/{known}/versions")));
        list.WaitForAssertion(() => Assert.Equal(again ? ["?check=true", ""] : ["?check=true"], queries));
        await upload.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
    }

    [Fact]
    public void ProcessingNoticeDisappearsOnceTheWorkerIsDone()
    {
        var id = Guid.NewGuid();
        var loads = 0;
        _api.On($"GET /api/objects/{ObjectId}/documents", _ =>
        {
            var state = Interlocked.Increment(ref loads) == 1 ? ProcessingStates.Pending : ProcessingStates.Done;
            var document = new DocumentDto(id, "Brief", null, null,
                [new(1, "brief.jpg", "image/jpeg", 3, DateTimeOffset.UtcNow, "Anna") { Processing = state }], [ObjectId], true, DateTimeOffset.UtcNow, null);
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = System.Net.Http.Json.JsonContent.Create(new List<DocumentDto> { document }) };
        });

        var list = Render<DocumentList>(p => p.Add(d => d.ObjectId, ObjectId).Add(d => d.ProcessingPollInterval, TimeSpan.FromMilliseconds(20)));

        list.WaitForAssertion(() => Assert.NotEmpty(list.FindAll("[data-testid=document-processing]")));
        list.WaitForAssertion(() => Assert.Empty(list.FindAll("[data-testid=document-processing]")));
        Assert.Equal(2, loads);
    }

    private static readonly Guid FlatId = Guid.NewGuid();
    private static readonly Guid RightId = Guid.NewGuid();

    /// <summary>Ein Dokument, das bei der Police (<see cref="ObjectId"/>) und bei der Wohnung liegt (228).</summary>
    private DocumentDto SharedDocument()
    {
        var document = new DocumentDto(Guid.NewGuid(), "Hausrat-Police", null, null, [new(1, "hausrat.pdf", "application/pdf", 3, DateTimeOffset.UtcNow, "Anna")],
            [ObjectId, FlatId], CanEdit: true, DateTimeOffset.UtcNow, null)
        {
            Objects = [new(ObjectId, "Hausrat", "insurance"), new(FlatId, "Wohnung", "property")],
        };
        _api.OnJson($"GET /api/objects/{ObjectId}/documents", new List<DocumentDto> { document });
        return document;
    }

    /// <summary>Merkt sich die Zuordnung, die die Liste schickt.</summary>
    private List<IReadOnlyList<Guid>> CaptureObjects(DocumentDto document)
    {
        var sent = new List<IReadOnlyList<Guid>>();
        _api.On($"PUT /api/documents/{document.Id}/objects", request =>
        {
            var body = request.Content!.ReadFromJsonAsync<DocumentObjectsRequest>().GetAwaiter().GetResult()!;
            sent.Add(body.ObjectIds);
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = System.Net.Http.Json.JsonContent.Create(document) };
        });
        return sent;
    }

    /// <summary>Liste mit den Anbietern für Menüs, Auswahllisten und Dialoge.</summary>
    private (IRenderedComponent<DocumentList> List, IRenderedComponent<MudBlazor.MudPopoverProvider> Popover, IRenderedComponent<MudBlazor.MudDialogProvider> Dialogs) RenderWithProviders(int rows)
    {
        var popover = Render<MudBlazor.MudPopoverProvider>();
        var dialogs = Render<MudBlazor.MudDialogProvider>();
        var list = Render<DocumentList>(p => p.Add(d => d.ObjectId, ObjectId).Add(d => d.CanEdit, true));
        list.WaitForAssertion(() => Assert.Equal(rows, list.FindAll("tr.mydocs-document-row").Count));
        return (list, popover, dialogs);
    }

    private static void OpenMenuItem(IRenderedComponent<DocumentList> list, IRenderedComponent<MudBlazor.MudPopoverProvider> popover, string testId)
    {
        list.Find("tr.mydocs-document-row .mud-menu button").Click();
        popover.WaitForElement($"[data-testid={testId}]").Click();
    }

    [Fact]
    public void ASharedDocumentNamesTheOtherEntriesButNotThisOne()
    {
        SharedDocument();
        var (list, _, _) = RenderWithProviders(1);

        var also = list.Find("[data-testid=document-also]");
        Assert.Contains("Wohnung", also.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("Hausrat (", also.TextContent, StringComparison.Ordinal);
        Assert.Equal($"object/{FlatId}", list.Find("[data-testid=document-also-link]").GetAttribute("href"));
    }

    [Fact]
    public void DeletingASharedDocumentSaysSoAndCanRemoveItHereOnly()
    {
        var document = SharedDocument();
        var sent = CaptureObjects(document);
        var (list, popover, dialogs) = RenderWithProviders(1);

        OpenMenuItem(list, popover, "document-delete");

        dialogs.WaitForAssertion(() => Assert.Contains("gehört auch zu: Wohnung", dialogs.Markup, StringComparison.Ordinal));
        dialogs.FindAll("button").Single(b => b.TextContent.Contains("Nur hier entfernen", StringComparison.Ordinal)).Click();

        list.WaitForAssertion(() => Assert.Single(sent));
        Assert.Equal([FlatId], sent[0]);
        Assert.DoesNotContain($"DELETE /api/documents/{document.Id}", _api.Calls);
    }

    [Fact]
    public void DeletingADocumentOfOneEntryAsksAsBefore()
    {
        var (list, popover, dialogs) = RenderWithProviders(2);

        OpenMenuItem(list, popover, "document-delete");

        dialogs.WaitForAssertion(() => Assert.Contains("Alle Versionen kommen in den Papierkorb", dialogs.Markup, StringComparison.Ordinal));
        Assert.DoesNotContain("Nur hier entfernen", dialogs.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void MovingADocumentReplacesOnlyThisEntry()
    {
        var document = SharedDocument();
        var sent = CaptureObjects(document);
        _api.OnJson("GET /api/objects", new List<MyDocs.Shared.Objects.ObjectSummaryDto>
        {
            new(ObjectId, "insurance", "Hausrat", null, null, null, DateTimeOffset.UtcNow, []),
            new(FlatId, "property", "Wohnung", null, null, null, DateTimeOffset.UtcNow, []),
            new(RightId, "insurance", "Richtige Police", null, null, null, DateTimeOffset.UtcNow, []),
        });
        var (list, popover, dialogs) = RenderWithProviders(1);

        OpenMenuItem(list, popover, "document-move");

        dialogs.WaitForAssertion(() => Assert.Contains("Hausrat", dialogs.Find("input[data-testid=document-move-from]").GetAttribute("value"), StringComparison.Ordinal));
        Assert.True(dialogs.Find("[data-testid=document-objects-save]").HasAttribute("disabled"));
        dialogs.Find(".mud-autocomplete input").Input("Richtig");
        popover.WaitForAssertion(() => Assert.Contains("Richtige Police", popover.Markup, StringComparison.Ordinal));
        // Eigene Einträge des Dokuments stehen nicht zur Wahl.
        Assert.DoesNotContain("Wohnung (", popover.Markup, StringComparison.Ordinal);
        popover.FindAll(".mud-list-item").Single(e => e.TextContent.Contains("Richtige Police", StringComparison.Ordinal)).Click();
        dialogs.WaitForAssertion(() => Assert.False(dialogs.Find("[data-testid=document-objects-save]").HasAttribute("disabled")));
        dialogs.Find("[data-testid=document-objects-save]").Click();

        list.WaitForAssertion(() => Assert.Single(sent));
        Assert.Equal([FlatId, RightId], sent[0]);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _api.Dispose();
        }

        base.Dispose(disposing);
    }
}
