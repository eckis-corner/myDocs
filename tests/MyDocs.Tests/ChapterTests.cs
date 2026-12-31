using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Markdown;
using MyDocs.Shared.Objects;
using MyDocs.Shared.Search;
using MyDocs.Shared.Templates;

namespace MyDocs.Tests;

/// <summary>Format einer Fassung und die Bausteine des Editors (M7.2, 191, 192, 194, 195).</summary>
public sealed class ChapterFormatTests
{
    [Theory]
    [InlineData("D-000123", 123L)]
    [InlineData("d-123", 123L)]
    [InlineData(" D123 ", 123L)]
    [InlineData("D-1234567", 1234567L)]
    public void DocumentNumbersAreReadWithOrWithoutDashAndZeros(string text, long number)
    {
        Assert.True(DocumentNumbers.TryParse(text, out var parsed));
        Assert.Equal(number, parsed);
    }

    [Theory]
    [InlineData("123")]
    [InlineData("D-")]
    [InlineData("D-0")]
    [InlineData("D-12a")]
    [InlineData("Dach")]
    [InlineData(null)]
    public void OtherTextIsNoDocumentNumber(string? text) => Assert.False(DocumentNumbers.TryParse(text, out _));

    [Fact]
    public void DocumentNumbersHaveSixDigitsAndGrowBeyond() =>
        Assert.Equal(("D-000007", "D-1234567"), (DocumentNumbers.Format(7), DocumentNumbers.Format(1234567)));

    [Fact]
    public void DocumentLinksAcceptIdOrNumber()
    {
        var id = Guid.NewGuid();
        var links = ChapterMarkdown.DocumentLinks([new ChapterDto("a", "A", 1, $"[[dokument:{id}|Eins]] [[dokument:D-000005|Zwei]] [[dokument:d5]] [[dokument:Dach]]")]);

        Assert.Equal([(new DocumentLinkTarget(id, null), "Eins"), (new DocumentLinkTarget(null, 5), "Zwei")], links);
    }

    [Fact]
    public void AFassungSurvivesWritingAndReadingWithItsFrontMatter()
    {
        var related = Guid.NewGuid();
        var front = new ChapterFrontDto
        {
            Subtitle = "Heizung „und“ Wasser",
            LayoutTemplateId = Guid.NewGuid(),
            LayoutVersion = 3,
            Settings = new PdfSettingsDto { ChapterOnNewPage = false, TocDepth = 2 },
            Letter = new LetterDto { SenderName = "Anna", SenderAddress = "Weg 1\n12345 Ort", Subject = "Kündigung {{Eintrag.policyNumber}}" },
            Related = [new RelatedDocumentDto(related, "Wartungsvertrag", new DateOnly(2025, 1, 15)) { Number = "D-000042" }, new RelatedDocumentDto(Guid.Empty, "Alt", null)],
            History = [new ChangeLogEntryDto(1, new DateOnly(2026, 11, 29), "Anna", "Erste Fassung: \"neu\"")],
        };
        ChapterDto[] chapters =
        [
            new("ueberblick", "Überblick", 1, "Text mit **fett**.\n\n```\n# kein Kapitel\n```"),
            new("zaehler", "Zähler", 2, "| A | B |\n|---|---|\n| 1 | 2 |"),
            new("leer", "Leer", 3, string.Empty),
            new("wasser", "Wasser", 1, "Siehe [[kapitel:zaehler]]."),
        ];

        var markdown = ChapterMarkdown.Write("Haus-Dokumentation", front, chapters);
        var file = ChapterMarkdown.Read(markdown, "Fallback");

        Assert.True(file.OwnFrontMatter);
        Assert.Equal("Haus-Dokumentation", file.Title);
        Assert.Equal(chapters, file.Chapters);
        Assert.Equal(front.Subtitle, file.Front.Subtitle);
        Assert.Equal(front.LayoutTemplateId, file.Front.LayoutTemplateId);
        Assert.Equal(3, file.Front.LayoutVersion);
        Assert.Equal(front.Settings, file.Front.Settings);
        Assert.Equal(front.Letter, file.Front.Letter);
        Assert.Equal(front.Related, file.Front.Related);
        Assert.Equal(front.History, file.Front.History);
        Assert.Contains("## Zähler {#zaehler}", markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void ForeignMarkdownTurnsASingleH1IntoTheTitleAndKeepsDeepHeadingsAsText()
    {
        const string markdown = "---\nauthor: jemand\n---\n# Reiseplanung\n\nVorab.\n\n## Anreise\n\nZug.\n\n##### Detail\n\n## Unterkunft\n\n### Hotel\n";
        var file = ChapterMarkdown.Read(markdown, "Datei");

        Assert.False(file.OwnFrontMatter);
        Assert.Equal("Reiseplanung", file.Title);
        Assert.Equal(["Einleitung", "Anreise", "Unterkunft", "Hotel"], file.Chapters.Select(c => c.Title));
        Assert.Equal([1, 1, 1, 2], file.Chapters.Select(c => c.Level));
        Assert.Contains("**Detail**", file.Chapters[1].Body, StringComparison.Ordinal);
        Assert.Contains("front-matter", file.Warnings);
        Assert.Contains("deep-heading", file.Warnings);
    }

    [Fact]
    public void ForeignMarkdownMovesFootnoteTextsFromTheEndIntoTheChapterThatReferencesThem()
    {
        const string markdown = """
            # Haus

            ## Heizung

            Wartung im Herbst[^wartung], Pumpe neu[^pumpe].

            ## Elektrik

            Zähler im Keller[^wartung].

            ## Wasser

            Hahn hinter der Tür[^eigene].

            [^eigene]: Bleibt hier.
            [^wartung]: Vertrag mit dem Installateur,
            Kündigung bis 30.09.

                Zweiter Absatz der Fußnote.
            [^pumpe]: Seit 2019.

            ```
            [^code]: kein Fußnotentext
            ```
            """;
        var file = ChapterMarkdown.Read(markdown, "Datei");

        Assert.Equal(["Heizung", "Elektrik", "Wasser"], file.Chapters.Select(c => c.Title));
        const string wartung = "[^wartung]: Vertrag mit dem Installateur,\nKündigung bis 30.09.\n\n    Zweiter Absatz der Fußnote.";
        Assert.Equal("Wartung im Herbst[^wartung], Pumpe neu[^pumpe].\n\n" + wartung + "\n\n[^pumpe]: Seit 2019.", file.Chapters[0].Body);
        Assert.Equal("Zähler im Keller[^wartung].\n\n" + wartung, file.Chapters[1].Body);
        Assert.Equal("Hahn hinter der Tür[^eigene].\n\n```\n[^code]: kein Fußnotentext\n```\n\n[^eigene]: Bleibt hier.", file.Chapters[2].Body);

        // Im PDF und im Editor: keine offene Marke mehr.
        var service = new MarkdownService();
        Assert.Empty(service.ValidateSections(file.Chapters.Select(c => (c.Title, c.Body))));
    }

    [Fact]
    public void FootnotesThatAlreadySitInTheirChapterStayUntouched()
    {
        ChapterDto[] chapters =
        [
            new("eins", "Eins", 1, "Text[^1].\n\n[^1]: Erste."),
            new("zwei", "Zwei", 1, "Text[^1].\n\n[^1]: Zweite, gleiche Marke."),
        ];
        var file = ChapterMarkdown.Read(ChapterMarkdown.Write("Doku", new ChapterFrontDto(), chapters), "Datei");

        Assert.Equal(chapters, file.Chapters);
    }

    [Fact]
    public void LinksAndPlaceholdersGoIntoTheEditorAndComeBackUnchanged()
    {
        var id = Guid.NewGuid();
        var markdown = $"Siehe [[dokument:{id}|Wartungsvertrag]] und [[eintrag:{id}|Haftpflicht]], Nummer {{{{Eintrag.policyNumber}}}}.";
        var html = new MarkdownService().ToEditorHtml(markdown, _ => null);

        Assert.Contains($"data-verweis=\"dokument:{id}\"", html, StringComparison.Ordinal);
        Assert.Contains(">Wartungsvertrag<", html, StringComparison.Ordinal);
        Assert.Contains("data-feld=\"Eintrag.policyNumber\"", html, StringComparison.Ordinal);

        // So liefert Tiptap den Absatz zurück (ProseMirror-JSON).
        var json = $$$"""
            {"type":"doc","content":[{"type":"paragraph","content":[
              {"type":"text","text":"Siehe "},
              {"type":"verweis","attrs":{"art":"dokument","ziel":"{{{id}}}","darstellung":"beides","text":"Wartungsvertrag"}},
              {"type":"text","text":" und "},
              {"type":"verweis","attrs":{"art":"eintrag","ziel":"{{{id}}}","darstellung":"beides","text":"Haftpflicht"}},
              {"type":"text","text":", Nummer "},
              {"type":"feld","attrs":{"name":"Eintrag.policyNumber","text":"Eintrag.policyNumber"}},
              {"type":"text","text":"."}]}]}
            """;
        var back = EditorMarkdown.AusJson(json);
        Assert.Equal(markdown, back.Trim());
        Assert.True(MarkdownNormalizer.Gleichwertig(markdown, back));
    }

    [Fact]
    public void OutlineNumbersAndMovesKeepSubchaptersTogether()
    {
        int[] levels = [1, 2, 2, 1, 2];
        Assert.Equal(["1", "1.1", "1.2", "2", "2.1"], SectionOutline.Numbers(levels));
        Assert.Equal(3, SectionOutline.BlockEnd(levels, 0));
        Assert.Equal(2, SectionOutline.MoveTarget(levels, 0, 1));
        Assert.True(SectionOutline.CanIndent(levels, 2));
        Assert.False(SectionOutline.CanIndent(levels, 0));
    }

    [Theory]
    [InlineData("1 2 2 1 2", "0 1 2", "1 2")]
    [InlineData("1 2 2 1 2", "0", "1 1 1 2")]
    [InlineData("1 2 3 4 1", "1", "1 2 3 1")]
    [InlineData("1 2 3 4 1", "0 2", "1 2 1")]
    [InlineData("1 2 3 2 1", "1 3", "1 2 1")]
    [InlineData("1 2", "0 1", "")]
    [InlineData("1 2 3", "", "1 2 3")]
    public void WithoutTheirParentSubchaptersMoveUp(string levels, string removed, string expected) =>
        Assert.Equal(expected, string.Join(' ', SectionOutline.LevelsWithout(Numbers(levels), Numbers(removed).ToHashSet())));

    private static List<int> Numbers(string text) => [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse)];
}

/// <summary>Arbeitsstand, Fassung, Sperre, Bilder und Texteditor über die API (M7.2).</summary>
public sealed class ChapterTests(ServerFixture server) : IClassFixture<ServerFixture>, IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static int _counter;
    private HttpClient _admin = null!;
    private HttpClient _member = null!;
    private HttpClient _other = null!;
    private Guid _memberPerson;

    public async ValueTask InitializeAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        _admin = await TestAccounts.AdminAsync(server);
        _member = await TestAccounts.CreateAsync(server, _admin, $"chap-bea{n}@example.test", $"Bea {n}", HouseholdRoles.Member);
        _other = await TestAccounts.CreateAsync(server, _admin, $"chap-carl{n}@example.test", $"Carl {n}", HouseholdRoles.Member);
        _memberPerson = (await TestAccounts.MeAsync(_member)).PersonId!.Value;
    }

    public ValueTask DisposeAsync()
    {
        _admin.Dispose();
        _member.Dispose();
        _other.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task EditingWorksOnABackupAndSavingOverwritesTheDraft()
    {
        var document = await NewChapterDocumentAsync("Haus-Dokumentation");
        Assert.Equal(EditModes.Chapters, document.EditMode);

        // Ohne Sperre nur lesen
        var read = (await _member.GetFromJsonAsync<ChapterDocumentDto>($"/api/documents/{document.Id}/chapters", Ct))!;
        Assert.False(read.Editing);
        Assert.Equal("Haus-Dokumentation", read.Title);
        Assert.Equal(HttpStatusCode.Conflict, (await _member.PutAsJsonAsync($"/api/documents/{document.Id}/chapters", Save(read), Ct)).StatusCode);

        var locked = await _member.PostAsync($"/api/documents/{document.Id}/editor", null, Ct);
        Assert.Equal(HttpStatusCode.OK, locked.StatusCode);
        Assert.Equal(LockKinds.Editor, (await locked.Content.ReadFromJsonAsync<DocumentDto>(Ct))!.LockKind);
        // Andere warten, auch mit dem Editor.
        Assert.Equal(HttpStatusCode.Conflict, (await _other.PostAsync($"/api/documents/{document.Id}/editor", null, Ct)).StatusCode);

        var draft = (await _member.GetFromJsonAsync<ChapterDocumentDto>($"/api/documents/{document.Id}/chapters", Ct))!;
        Assert.True(draft.Editing);
        Assert.Null(draft.ChangedSince);
        var request = new ChapterSaveRequest("Haus-Dokumentation Gartenstraße", draft.Front with { Subtitle = "Technik" },
        [
            new("heizung", "Heizung", 1, "Die Gastherme heißt **Vitodens**."),
            new("druck", "Druck prüfen", 2, "1,5 bis 2,0 bar."),
            new("wasser", "Wasser", 1, "Hauptwasserhahn im Keller."),
        ]);
        var saved = await _member.PutAsJsonAsync($"/api/documents/{document.Id}/chapters", request, Ct);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.NotNull((await saved.Content.ReadFromJsonAsync<ChapterDocumentDto>(Ct))!.ChangedSince);

        // Noch nicht im Dokument, und der Arbeitsstand ist nicht durchsuchbar (206).
        Assert.Single((await _member.GetFromJsonAsync<DocumentDto>($"/api/documents/{document.Id}", Ct))!.Versions);
        Assert.DoesNotContain(await SearchAsync("Vitodens"), h => h.Id == document.Id);

        var committed = await _member.PostAsJsonAsync($"/api/documents/{document.Id}/chapters/commit", new ChapterCommitRequest("Heizung ergänzt"), Ct);
        Assert.Equal(HttpStatusCode.OK, committed.StatusCode);
        var after = (await committed.Content.ReadFromJsonAsync<ChapterDocumentDto>(Ct))!;
        Assert.Null(after.ChangedSince);
        // Speichern überschreibt den Entwurf (310): weiter Fassung 1.
        Assert.Equal((1, ReleaseStates.Draft), (after.BaseVersion, after.Status));
        Assert.Equal("Heizung ergänzt", Assert.Single(after.Front.History).Note);

        var dto = (await _member.GetFromJsonAsync<DocumentDto>($"/api/documents/{document.Id}", Ct))!;
        Assert.Equal("Haus-Dokumentation Gartenstraße", dto.Title);
        Assert.Matches("^Haus-Dokumentation Gartenstraße - \\d{4}-\\d{2}-\\d{2}\\.md$", dto.Current.FileName);
        Assert.Equal((1, "Heizung ergänzt"), (Assert.Single(dto.Versions).Number, dto.Current.Note));
        Assert.Contains(await SearchAsync("Vitodens"), h => h.Id == document.Id);

        var markdown = await _member.GetStringAsync($"/api/documents/{document.Id}/content?download=true", Ct);
        Assert.Contains("## Druck prüfen {#druck}", markdown, StringComparison.Ordinal);
        Assert.Contains("untertitel: \"Technik\"", markdown, StringComparison.Ordinal);

        // Freigeben, neue Fassung ohne die Heizung; dann den Inhalt von Fassung 1 zurückholen.
        Assert.Equal(HttpStatusCode.OK, (await _member.PostAsJsonAsync($"/api/documents/{document.Id}/release", new ReleaseRequest(null), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _member.PostAsync($"/api/documents/{document.Id}/draft", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _member.PostAsync($"/api/documents/{document.Id}/editor", null, Ct)).StatusCode);
        await _member.PutAsJsonAsync($"/api/documents/{document.Id}/chapters", request with { Chapters = [new("wasser", "Wasser", 1, "Nur Wasser.")] }, Ct);
        Assert.Equal(HttpStatusCode.OK, (await _member.PostAsJsonAsync($"/api/documents/{document.Id}/chapters/commit", new ChapterCommitRequest(null), Ct)).StatusCode);
        var restored = await _member.PostAsync($"/api/documents/{document.Id}/chapters/restore?version=1", null, Ct);
        var back = (await restored.Content.ReadFromJsonAsync<ChapterDocumentDto>(Ct))!;
        Assert.NotNull(back.ChangedSince);
        Assert.Contains(back.Chapters, c => c.Key == "heizung");
        var discarded = await _member.DeleteAsync($"/api/documents/{document.Id}/chapters", Ct);
        Assert.DoesNotContain((await discarded.Content.ReadFromJsonAsync<ChapterDocumentDto>(Ct))!.Chapters, c => c.Key == "heizung");

        // Freigeben: dann darf der andere.
        Assert.Equal(HttpStatusCode.NoContent, (await _member.DeleteAsync($"/api/documents/{document.Id}/checkout", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _other.PostAsync($"/api/documents/{document.Id}/editor", null, Ct)).StatusCode);
    }

    [Fact]
    public async Task ChapterTemplatesKeepTheirOutlineAndSettings()
    {
        var templates = (await _member.GetFromJsonAsync<List<TemplateDto>>("/api/templates?kind=chapter", Ct))!;
        var protocol = templates.Single(t => t.BuiltInKey == "chapter-protocol");
        var created = await _member.PostAsJsonAsync("/api/documents/new", new NewDocumentRequest(protocol.Id, "Eigentümerversammlung 2026") { ObjectId = await ObjectAsync() }, Ct);
        var document = (await created.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
        var chapters = (await _member.GetFromJsonAsync<ChapterDocumentDto>($"/api/documents/{document.Id}/chapters", Ct))!;
        Assert.Equal("Eigentümerversammlung 2026", chapters.Title);
        Assert.Equal("Rahmen", chapters.Chapters[0].Title);
        // Platzhalter bleiben im Text; sie füllt erst das PDF (201).
        Assert.Contains("{{Datum}}", chapters.Chapters[0].Body, StringComparison.Ordinal);
        Assert.Equal(false, chapters.Front.Settings?.Cover);
        Assert.Equal("other", document.Kind);
    }

    [Fact]
    public async Task InvalidOutlinesAreRejected()
    {
        var document = await NewChapterDocumentAsync("Gliederung");
        await _member.PostAsync($"/api/documents/{document.Id}/editor", null, Ct);
        var front = new ChapterFrontDto();
        async Task<string?> Code(params ChapterDto[] chapters) =>
            (await (await _member.PutAsJsonAsync($"/api/documents/{document.Id}/chapters", new ChapterSaveRequest("T", front, chapters), Ct))
                .Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(Ct)).GetProperty("title").GetString();

        Assert.Equal(ChapterErrors.InvalidStructure, await Code(new ChapterDto("a", "A", 2, "")));
        Assert.Equal(ChapterErrors.InvalidStructure, await Code(new ChapterDto("a", "A", 1, ""), new ChapterDto("b", "B", 3, "")));
        Assert.Equal(ChapterErrors.DuplicateKey, await Code(new ChapterDto("a", "A", 1, ""), new ChapterDto("a", "B", 1, "")));
        Assert.Equal(ChapterErrors.InvalidKey, await Code(new ChapterDto("A B", "A", 1, "")));
        Assert.Equal(ChapterErrors.TitleRequired, await Code(new ChapterDto("a", " ", 1, "")));
    }

    [Fact]
    public async Task ImagesBecomeAttachmentsOfTheDocument()
    {
        var document = await NewChapterDocumentAsync("Mit Bild");
        await _member.PostAsync($"/api/documents/{document.Id}/editor", null, Ct);
        var png = TestImages.RgbJpeg;
        var uploaded = await UploadAsync(_member, $"/api/documents/{document.Id}/attachments", png, "foto.jpg");
        Assert.Equal(HttpStatusCode.OK, uploaded.StatusCode);
        var attachment = (await uploaded.Content.ReadFromJsonAsync<AttachmentDto>(Ct))!;
        Assert.Equal((64, 48), (attachment.Width, attachment.Height));
        using var image = await _member.GetAsync($"/api/documents/{document.Id}/attachments/{attachment.Id}", Ct);
        Assert.Equal("image/jpeg", image.Content.Headers.ContentType?.MediaType);
        Assert.Equal(png, await image.Content.ReadAsByteArrayAsync(Ct));

        var bad = await UploadAsync(_member, $"/api/documents/{document.Id}/attachments", "<svg/>"u8.ToArray(), "x.svg");
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task TextFilesAreEditedWithTheSameLockAndOverwriteTheDraft()
    {
        var templates = (await _member.GetFromJsonAsync<List<TemplateDto>>("/api/templates", Ct))!;
        var created = await _member.PostAsJsonAsync("/api/documents/new", new NewDocumentRequest(templates.Single(t => t.BuiltInKey == "blank-txt").Id, "Notizen")
        { ObjectId = await ObjectAsync() }, Ct);
        var document = (await created.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
        Assert.Equal(EditModes.Text, document.EditMode);

        var text = (await _member.GetFromJsonAsync<TextDocumentDto>($"/api/documents/{document.Id}/text", Ct))!;
        Assert.False(text.Editing);
        Assert.Equal(HttpStatusCode.Conflict, (await _member.PutAsJsonAsync($"/api/documents/{document.Id}/text", new TextSaveRequest("x", 1), Ct)).StatusCode);
        await _member.PostAsync($"/api/documents/{document.Id}/editor", null, Ct);
        var saved = await _member.PutAsJsonAsync($"/api/documents/{document.Id}/text", new TextSaveRequest("Einkaufsliste:\n- Salz", text.Version), Ct);
        var after = (await saved.Content.ReadFromJsonAsync<TextDocumentDto>(Ct))!;
        Assert.Equal((1, text.Revision + 1), (after.Version, after.Revision));
        Assert.Equal("Einkaufsliste:\n- Salz", await _member.GetStringAsync($"/api/documents/{document.Id}/content?download=true", Ct));
        // Mit veraltetem Stand: Konflikt statt Überschreiben.
        Assert.Equal(HttpStatusCode.Conflict,
            (await _member.PutAsJsonAsync($"/api/documents/{document.Id}/text", new TextSaveRequest("alt", 1) { BaseRevision = text.Revision }, Ct)).StatusCode);

        // Ungespeichertes liegt als Sicherung daneben (312), bis es gespeichert oder verworfen ist.
        Assert.Equal(HttpStatusCode.NoContent, (await _member.PutAsJsonAsync($"/api/documents/{document.Id}/text/backup", new TextBackupRequest("Entwurf im Kopf"), Ct)).StatusCode);
        var open = (await _member.GetFromJsonAsync<TextDocumentDto>($"/api/documents/{document.Id}/text", Ct))!;
        Assert.Equal(("Einkaufsliste:\n- Salz", "Entwurf im Kopf"), (open.Text, open.Backup));
        Assert.NotNull(open.BackupByName);
        Assert.Equal(HttpStatusCode.Conflict, (await _other.PutAsJsonAsync($"/api/documents/{document.Id}/text/backup", new TextBackupRequest("fremd"), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _member.DeleteAsync($"/api/documents/{document.Id}/text/backup", Ct)).StatusCode);
        Assert.Null((await _member.GetFromJsonAsync<TextDocumentDto>($"/api/documents/{document.Id}/text", Ct))!.Backup);
        await _member.PutAsJsonAsync($"/api/documents/{document.Id}/text/backup", new TextBackupRequest("neu"), Ct);
        await _member.PutAsJsonAsync($"/api/documents/{document.Id}/text", new TextSaveRequest("neu", 1) { BaseRevision = after.Revision }, Ct);
        Assert.Null((await _member.GetFromJsonAsync<TextDocumentDto>($"/api/documents/{document.Id}/text", Ct))!.Backup);
    }

    // ----- Hilfen -----

    [Fact]
    public async Task LinksByNumberBecomeRelatedDocumentsWithNumberAndHiddenOnesKeepOnlyTheNumber()
    {
        var target = await NewChapterDocumentAsync("Wartungsvertrag Heizung");
        // Ein privates Dokument eines anderen im eigenen Posteingang: der Verfasser sieht es nicht.
        var templates = (await _other.GetFromJsonAsync<List<TemplateDto>>("/api/templates", Ct))!;
        var hidden = (await (await _other.PostAsJsonAsync("/api/documents/new", new NewDocumentRequest(templates.Single(t => t.BuiltInKey == "blank-md").Id, "Geheim Carl"), Ct))
            .Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
        var document = await NewChapterDocumentAsync("Hausakte");
        await _member.PostAsync($"/api/documents/{document.Id}/editor", null, Ct);
        var draft = (await _member.GetFromJsonAsync<ChapterDocumentDto>($"/api/documents/{document.Id}/chapters", Ct))!;
        var lower = target.Number!.ToLowerInvariant().Replace("-", string.Empty, StringComparison.Ordinal);
        var body = $"Siehe [[dokument:{target.Number}|Vertrag]], noch einmal [[dokument:{target.Id}|Vertrag]] und [[dokument:{lower}]], "
            + $"dazu [[dokument:{hidden.Number}|Notiz]] und [[dokument:{document.Number}|selbst]].";
        Assert.Equal(HttpStatusCode.OK, (await _member.PutAsJsonAsync($"/api/documents/{document.Id}/chapters",
            new ChapterSaveRequest("Hausakte", draft.Front, [new("a", "A", 1, body)]), Ct)).StatusCode);

        var committed = (await (await _member.PostAsJsonAsync($"/api/documents/{document.Id}/chapters/commit", new ChapterCommitRequest(null), Ct))
            .Content.ReadFromJsonAsync<ChapterDocumentDto>(Ct))!;

        Assert.Equal(
            [(target.Id, "Wartungsvertrag Heizung", target.Number), (Guid.Empty, "Notiz", hidden.Number)],
            committed.Front.Related.Select(r => (r.Id, r.Title, r.Number)).ToList());
        var markdown = await _member.GetStringAsync($"/api/documents/{document.Id}/content?download=true", Ct);
        Assert.Contains($"nummer: \"{target.Number}\"", markdown, StringComparison.Ordinal);
        Assert.DoesNotContain("Geheim Carl", markdown, StringComparison.Ordinal);
    }

    private async Task<DocumentDto> NewChapterDocumentAsync(string title)
    {
        var templates = (await _member.GetFromJsonAsync<List<TemplateDto>>("/api/templates", Ct))!;
        var created = await _member.PostAsJsonAsync("/api/documents/new", new NewDocumentRequest(templates.Single(t => t.BuiltInKey == "blank-md").Id, title)
        { ObjectId = await ObjectAsync() }, Ct);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        return (await created.Content.ReadFromJsonAsync<DocumentDto>(Ct))!;
    }

    private async Task<Guid> ObjectAsync()
    {
        var response = await _member.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("contact", new ObjectData { Title = "Haus", Fields = new() { ["name"] = "Haus" } }, null, _memberPerson), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ObjectDto>(Ct))!.Id;
    }

    private async Task<List<SearchHitDto>> SearchAsync(string text) =>
        (await _member.GetFromJsonAsync<List<SearchHitDto>>($"/api/search?q={Uri.EscapeDataString(text)}", Ct))!;

    private static ChapterSaveRequest Save(ChapterDocumentDto dto) => new(dto.Title, dto.Front, dto.Chapters);

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, string path, byte[] content, string fileName)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", fileName);
        return await client.PostAsync(new Uri(path, UriKind.Relative), form, Ct);
    }
}
