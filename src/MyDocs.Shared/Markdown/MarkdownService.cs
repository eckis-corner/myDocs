// Übernommen aus cleverDocs (QuACX) für die Kapiteldokumente von myDocs (194); Bezeichner wie dort.
#pragma warning disable CA1710, CA1859, CA1861, CA1305, CA1307, CA1309, CA1310, CA1822, CA1062, CA1002, CA2227, CA1716, CA1720, CA1711, CA1724, CA1034, CA1024, CA1805, CA1805, CA1850, CA1847, CA1866, CA1865, IDE0057
using Markdig;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Extensions.Footnotes;
using Markdig.Extensions.Tables;
using Markdig.Renderers;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace MyDocs.Shared.Markdown;

/// <summary>
/// Übersetzt das eingeschränkte Markdown der Kapitel in HTML für die Vorschau – und sagt,
/// wenn etwas darin steht, das die Anwendung nicht abbilden kann.
/// <para>
/// <b>Die Einschränkung ist Absicht.</b> Jedes zugelassene Element muss sich auf ein
/// PDF-Element abbilden lassen. Was sich nicht abbilden lässt, darf gar nicht erst
/// entstehen – sonst verschwände es beim Erzeugen des PDF stillschweigend, und die
/// freigegebene Fassung wäre eine andere als die geprüfte.
/// </para>
/// </summary>
public partial class MarkdownService
{
    /// <summary>
    /// Die Pipeline. <c>DisableHtml</c> ist der wichtigste Schalter: Ohne ihn landete
    /// eingebettetes HTML aus einem Kapitel unverändert in der Vorschau, und wer eine SOP
    /// schreiben darf, könnte damit Skript in den Browser jedes Lesers bringen.
    /// </summary>
    public static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .DisableHtml()
        .UsePipeTables()
        .UseEmphasisExtras(Auszeichnungen)
        .UseFootnotes()
        .Use<MarkdownErweiterung>()
        .Build();

    /// <summary>
    /// Über fett und kursiv hinaus: <c>~~durchgestrichen~~</c> und <c>==Textmarker==</c>. Nicht
    /// mehr – hoch- und tiefgestellt fehlen im PDF, und <c>++eingefügt++</c> wäre die Schreibweise
    /// der Tastenbefehle.
    /// </summary>
    private const EmphasisExtraOptions Auszeichnungen = EmphasisExtraOptions.Strikethrough | EmphasisExtraOptions.Marked;

    /// <summary>
    /// Dieselbe Pipeline für den Kapitel-Editor. Sie liest genauso, schreibt aber HTML, das der
    /// Editor versteht – siehe <see cref="MarkdownErweiterung"/>.
    /// </summary>
    public static readonly MarkdownPipeline EditorPipeline = new MarkdownPipelineBuilder()
        .DisableHtml()
        .UsePipeTables()
        .UseEmphasisExtras(Auszeichnungen)
        .UseFootnotes()
        .Use(new MarkdownErweiterung(fuerEditor: true))
        .Build();

    /// <summary>
    /// Erlaubte Adressen in Verweisen und Bildern. Alles andere – allen voran
    /// <c>javascript:</c> – wird beim Rendern entschärft.
    /// </summary>
    private static readonly string[] ErlaubteSchemata = ["http://", "https://", "mailto:"];

    /// <summary>
    /// Etwas, das wie ein HTML-Tag aussieht. Nötig, weil <c>DisableHtml</c> eingebettetes HTML
    /// gar nicht erst als solches erkennt: Es wird zu gewöhnlichem Text und landet wortwörtlich
    /// in Vorschau und PDF. Ungefährlich – aber sicher nicht gemeint, deshalb ein Hinweis.
    /// <para>
    /// Der Buchstabe am Anfang hält Vergleiche wie <c>1&lt;2 und 3&gt;4</c> heraus.
    /// </para>
    /// </summary>
    private static readonly System.Text.RegularExpressions.Regex HtmlAehnlich =
        new(@"</?[a-zA-Z][a-zA-Z0-9]*(\s[^<>]*)?/?>", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>Die Schreibweisen des Zeilenumbruchs, die <see cref="ZellenUmbruchParser"/> erkennt.</summary>
    private static readonly System.Text.RegularExpressions.Regex Zeilenumbruch =
        new(@"^<br( ?/)?>$", System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>
    /// Wie die Vorschau Bilder abruft und wo ihre Zählung beginnt.
    /// </summary>
    /// <param name="BildAdresse">
    /// Die Adresse, unter der der Browser die Datei abrufen darf – oder <c>null</c>, wenn sie
    /// nicht zur Fassung gehört. Ohne Angabe zeigt die Vorschau an der Stelle nur einen Platzhalter.
    /// </param>
    /// <param name="ErsteAbbildung">Die Nummer der ersten Abbildung – im PDF laufen sie durch das ganze Dokument.</param>
    /// <param name="ErsteFussnote">Die Nummer der ersten Fußnote, ebenso.</param>
    /// <param name="Kontext">Löst Verweise und Felder auf. Ohne ihn erscheinen sie als nicht gefunden.</param>
    public sealed record HtmlOptionen(
        Func<Guid, string?>? BildAdresse = null,
        int ErsteAbbildung = 1,
        int ErsteFussnote = 1,
        VerweisKontext? Kontext = null);

    /// <summary>Rendert einen Kapiteltext als HTML für die Vorschau.</summary>
    public string ToHtml(string? markdown, HtmlOptionen? optionen = null)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return string.Empty;
        }

        optionen ??= new HtmlOptionen();

        var dokument = Markdig.Markdown.Parse(markdown, Pipeline);
        Abbildungen(dokument, optionen);
        Fussnoten(dokument, optionen.ErsteFussnote);
        Verweise(dokument, optionen.Kontext);
        NeutralizeUnsafeLinks(dokument);

        using var writer = new StringWriter();
        var renderer = new HtmlRenderer(writer);
        Pipeline.Setup(renderer);
        renderer.Render(dokument);
        writer.Flush();

        return writer.ToString();
    }

    /// <summary>
    /// Rendert eine Tabellenzelle als HTML ohne umschließenden Absatz – für die festen Zellen
    /// eines Formulars, das seine Tabellen selbst zeichnet.
    /// </summary>
    public string ToInlineHtml(string? markdown, VerweisKontext? kontext = null)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return string.Empty;
        }

        var dokument = Markdig.Markdown.Parse(markdown, Pipeline);
        Verweise(dokument, kontext);
        NeutralizeUnsafeLinks(dokument);

        using var writer = new StringWriter();
        var renderer = new HtmlRenderer(writer) { ImplicitParagraph = true };
        Pipeline.Setup(renderer);
        renderer.Render(dokument);
        writer.Flush();

        return writer.ToString().Trim();
    }

    /// <summary>
    /// Prüft einen Kapiteltext gegen den zugelassenen Umfang. Leere Liste heißt: in Ordnung.
    /// <para>
    /// Die Prüfung läuft schon beim Schreiben und nicht erst bei der Freigabe – wer erst dort
    /// erfährt, dass seine Tabelle nicht geht, hat sie umsonst gebaut.
    /// </para>
    /// </summary>
    /// <param name="bilder">
    /// Die Bilddateien, die als Anlage an der Fassung hängen. Ohne Angabe wird nur die Form der
    /// Bildverweise geprüft, nicht, ob es die Datei gibt.
    /// </param>
    /// <param name="kontext">
    /// Die Ziele von Verweisen und Feldern. Ohne Angabe wird nur geprüft, ob ein Feld bekannt
    /// ist – nicht, ob es Kapitel, Marke oder Dokument gibt.
    /// </param>
    public List<string> Validate(string? markdown, IReadOnlySet<Guid>? bilder = null, VerweisKontext? kontext = null)
    {
        var fehler = new List<string>();

        if (string.IsNullOrWhiteSpace(markdown))
        {
            return fehler;
        }

        // <br> ist der Zeilenumbruch in einer Tabellenzelle (ZellenUmbruchInline), kein HTML.
        if (HtmlAehnlich.Matches(markdown).FirstOrDefault(t => !Zeilenumbruch.IsMatch(t.Value)) is { } treffer)
        {
            fehler.Add(treffer.Value.StartsWith("<kbd", StringComparison.OrdinalIgnoreCase)
                ? $"„{treffer.Value}“ ist HTML und nicht zugelassen. Tasten so schreiben: ++Strg+C++."
                : $"„{treffer.Value}“ sieht nach HTML aus. HTML ist nicht zugelassen und erscheint " +
                  "wortwörtlich im Text – für Auszeichnungen **Sternchen** verwenden.");
        }

        var dokument = Markdig.Markdown.Parse(markdown, Pipeline);

        foreach (var block in dokument.Descendants<Block>())
        {
            var meldung = Beanstandung(block);
            if (meldung is not null && !fehler.Contains(meldung))
            {
                fehler.Add(meldung);
            }
        }

        foreach (var meldung in BilderPruefen(dokument, bilder).Concat(FussnotenPruefen(dokument))
                     .Concat(VerweisePruefen(dokument, kontext)))
        {
            if (!fehler.Contains(meldung))
            {
                fehler.Add(meldung);
            }
        }

        var adressen = dokument.Descendants<LinkInline>().Where(l => !l.IsImage).Select(l => l.Url)
            .Concat(dokument.Descendants<AutolinkInline>().Where(a => !a.IsEmail).Select(a => a.Url));

        foreach (var adresse in adressen)
        {
            if (!IstSichereAdresse(adresse))
            {
                var meldung = $"Der Verweis „{adresse}“ ist nicht zugelassen. Erlaubt sind http, https und mailto.";
                if (!fehler.Contains(meldung))
                {
                    fehler.Add(meldung);
                }
            }
        }

        return fehler;
    }

    /// <summary>
    /// Was an den Bildern eines Kapiteltexts nicht stimmt. Ein Bild ist nur als Abbildung
    /// zugelassen: allein in seinem Absatz, als Anlage der Fassung, mit Beschriftung. Nur so
    /// lässt es sich im PDF an seinen Platz setzen und nummerieren.
    /// </summary>
    private static IEnumerable<string> BilderPruefen(MarkdownDocument dokument, IReadOnlySet<Guid>? bilder)
    {
        var abbildungen = dokument.Descendants<ParagraphBlock>()
            .Select(BildVerweis.Abbildung)
            .OfType<LinkInline>()
            .ToHashSet();

        foreach (var bild in dokument.Descendants<LinkInline>().Where(l => l.IsImage))
        {
            var beschriftung = BildVerweis.Beschriftung(bild);
            var name = beschriftung.Length > 0 ? $"„{beschriftung}“" : "ohne Beschriftung";

            if (!BildVerweis.TryParse(bild.Url, out var verweis))
            {
                yield return $"Das Bild {name} ist keine Anlage der Version. Bilder über „Bild einfügen“ hochladen – " +
                             "eine Adresse von außerhalb lässt sich nicht ins PDF übernehmen.";
                continue;
            }

            if (bild.Parent?.ParentBlock is ParagraphBlock { Parent: Markdig.Extensions.Tables.TableCell })
            {
                yield return $"Das Bild {name} steht in einer Tabelle. Bilder sind nur außerhalb von Tabellen möglich.";
            }
            else if (!abbildungen.Contains(bild))
            {
                yield return $"Das Bild {name} steht mitten im Text. Ein Bild braucht einen eigenen Absatz.";
            }

            if (beschriftung.Length == 0)
            {
                yield return "Jedes Bild braucht eine Beschriftung – sie wird zur Unterschrift „Abbildung n: …“.";
            }

            if (bilder is not null && !bilder.Contains(verweis.FileId))
            {
                yield return $"Das Bild {name} ist kein Bild unter den Anlagen der Version.";
            }
        }
    }

    /// <summary>Verweise ins Leere, unbekannte Felder, ungültige oder doppelte Textmarken.</summary>
    private static IEnumerable<string> VerweisePruefen(MarkdownDocument dokument, VerweisKontext? kontext)
    {
        foreach (var feld in dokument.Descendants<FeldInline>().Where(f => !Felder.Gibt(f.Name)))
        {
            yield return $"Das Feld „{feld.Name}“ gibt es nicht. Felder über „{{ }}“ in der Werkzeugleiste auswählen.";
        }

        foreach (var marke in dokument.Descendants<MarkeInline>())
        {
            if (!Kennung.IstGueltig(marke.Name))
            {
                yield return $"„{marke.Name}“ taugt nicht als Name einer Textmarke: nur Kleinbuchstaben, Ziffern und Bindestrich.";
            }
            else if (kontext?.DoppelteMarken.Contains(marke.Name) == true)
            {
                yield return $"Die Textmarke „{marke.Name}“ steht mehr als einmal in der Version. Ein Verweis darauf wäre nicht eindeutig.";
            }
        }

        if (kontext is null)
        {
            yield break;
        }

        foreach (var verweis in dokument.Descendants<VerweisInline>().Where(v => kontext.Aufloesen(v) is null))
        {
            yield return verweis.Art switch
            {
                VerweisArt.Kapitel => $"Den Verweis „{verweis}“ gibt es nicht: In dieser Version hat kein Kapitel die Kennung „{verweis.Ziel}“.",
                VerweisArt.Marke => $"Den Verweis „{verweis}“ gibt es nicht: Die Textmarke „{verweis.Ziel}“ steht in keinem Kapitel.",
                _ => $"Den Verweis „{verweis}“ gibt es nicht: Ein Dokument „{verweis.Ziel}“ ist nicht bekannt."
            };
        }
    }

    /// <summary>
    /// Fußnoten, auf die im Text verwiesen wird, deren Text aber fehlt. Markdig lässt solche
    /// Marken als gewöhnlichen Text stehen – im PDF stünde dann „[^1]“.
    /// </summary>
    private static IEnumerable<string> FussnotenPruefen(MarkdownDocument dokument)
    {
        // Markdig zerlegt die Marke in mehrere Textstücke – geprüft wird deshalb der Text je Absatz.
        foreach (var block in dokument.Descendants<LeafBlock>().Where(b => b.Inline is not null))
        {
            var text = string.Concat(block.Inline!.Descendants<LiteralInline>().Select(l => l.Content.ToString()));

            foreach (System.Text.RegularExpressions.Match marke in OffeneFussnote.Matches(text))
            {
                yield return $"Zur Fußnote „{marke.Value}“ fehlt der Text. Ergänzen mit „{marke.Value}: …“ am Ende des Kapitels.";
            }
        }
    }

    private static readonly System.Text.RegularExpressions.Regex OffeneFussnote =
        new(@"\[\^[^\]\s]+\]", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>Prüft alle Kapitel einer Fassung auf einmal, mit dem Kapiteltitel davor.</summary>
    /// <param name="bilder">Wie bei <see cref="Validate"/>.</param>
    public List<string> ValidateSections(IEnumerable<(string Title, string Body)> sections, IReadOnlySet<Guid>? bilder = null,
        VerweisKontext? kontext = null)
    {
        var fehler = new List<string>();

        foreach (var (titel, text) in sections)
        {
            foreach (var meldung in Validate(text, bilder, kontext))
            {
                fehler.Add($"Kapitel „{titel}“: {meldung}");
            }
        }

        return fehler;
    }

    /// <summary>
    /// Warum ein Block nicht zugelassen ist – oder <c>null</c>, wenn er es ist.
    /// <para>
    /// Überschriften fehlen bewusst: Die Gliederung entsteht aus den Kapiteln, und deren
    /// Nummerierung erzeugt die Anwendung. Eine Überschrift im Text würde damit konkurrieren
    /// und im PDF zwei Nummernkreise nebeneinanderstellen.
    /// </para>
    /// </summary>
    private static string? Beanstandung(Block block) => block switch
    {
        ParagraphBlock or ListBlock or ListItemBlock or QuoteBlock => null,
        FootnoteGroup or Footnote => null,
        CodeBlock => null,
        Table or TableRow or TableCell => null,
        MarkdownDocument => null,

        HeadingBlock =>
            "Überschriften gehören nicht in den Text – dafür gibt es Kapitel. " +
            "Die Nummerierung vergibt die Anwendung.",

        // Bei der aktuellen Pipeline unerreichbar – DisableHtml macht aus HTML gewöhnlichen
        // Text, den die Prüfung oben abfängt. Steht hier, damit ein späteres Einschalten der
        // HTML-Erweiterung nicht stillschweigend ein Loch aufreißt.
        HtmlBlock =>
            "Eingebettetes HTML ist nicht zugelassen.",

        ThematicBreakBlock =>
            "Trennlinien sind nicht zugelassen. Ein neues Kapitel trennt deutlicher.",

        LinkReferenceDefinitionGroup or LinkReferenceDefinition => null,

        _ => $"„{block.GetType().Name}“ lässt sich nicht ins PDF übernehmen und ist deshalb nicht zugelassen."
    };

    /// <summary>
    /// HTML für den Kapitel-Editor. Die Fußnoten tragen ihren Text als Markdown an der Marke –
    /// der Editor zeigt ihn dort und gibt ihn so zurück.
    /// </summary>
    public string ToEditorHtml(string? markdown, Func<Guid, string?>? bildAdresse, VerweisKontext? kontext = null)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return string.Empty;
        }

        var dokument = Markdig.Markdown.Parse(markdown, EditorPipeline);
        Abbildungen(dokument, new HtmlOptionen(bildAdresse));
        Verweise(dokument, kontext);
        NeutralizeUnsafeLinks(dokument);

        foreach (var fussnote in dokument.Descendants<Footnote>())
        {
            fussnote.SetData(MarkdownErweiterung.FussnotenTextSchluessel, MarkdownNormalizer.FussnotenText(fussnote));
        }

        using var writer = new StringWriter();
        var renderer = new HtmlRenderer(writer);
        EditorPipeline.Setup(renderer);
        renderer.Render(dokument);
        writer.Flush();

        return writer.ToString();
    }

    /// <summary>
    /// Merkt an jedem Absatz, der eine Abbildung ist, was die Vorschau davon zeigt. Das Bild
    /// selbst verschwindet aus dem Absatz – sonst ersetzte es <see cref="NeutralizeUnsafeLinks"/>
    /// durch einen Platzhalter, und der Absatz wäre keine Abbildung mehr.
    /// </summary>
    private static void Abbildungen(MarkdownDocument dokument, HtmlOptionen optionen)
    {
        var nummer = optionen.ErsteAbbildung;

        foreach (var absatz in dokument.Descendants<ParagraphBlock>())
        {
            if (BildVerweis.Abbildung(absatz) is not { } bild || !BildVerweis.TryParse(bild.Url, out var verweis))
            {
                continue;
            }

            var quelle = optionen.BildAdresse?.Invoke(verweis.FileId);
            absatz.SetData(MarkdownErweiterung.AbbildungSchluessel,
                new AbbildungHtml(nummer++, BildVerweis.Beschriftung(bild), quelle, verweis.Breite, verweis.FileId));
        }
    }

    /// <summary>
    /// Verschiebt die Nummern der Fußnoten, damit sie in der Vorschau einer ganzen Fassung so
    /// durchlaufen wie im PDF.
    /// </summary>
    private static void Fussnoten(MarkdownDocument dokument, int erste)
    {
        foreach (var fussnote in dokument.Descendants<Footnote>())
        {
            fussnote.Order += erste - 1;
        }
    }

    /// <summary>
    /// Rendert die Kapitel einer ganzen Fassung, mit Abbildungen und Fußnoten durchgezählt wie
    /// im PDF. Ein HTML je Kapitel, in derselben Reihenfolge.
    /// </summary>
    /// <param name="bildAdresse">Wie bei <see cref="HtmlOptionen.BildAdresse"/>.</param>
    public List<string> ToHtml(IEnumerable<string?> kapitel, Func<Guid, string?>? bildAdresse, VerweisKontext? kontext = null)
    {
        var html = new List<string>();
        var abbildung = 1;
        var fussnote = 1;

        foreach (var text in kapitel)
        {
            html.Add(ToHtml(text, new HtmlOptionen(bildAdresse, abbildung, fussnote, kontext)));

            var (abbildungen, fussnoten) = Zaehlen(text);
            abbildung += abbildungen;
            fussnote += fussnoten;
        }

        return html;
    }

    /// <summary>Hängt an Verweise und Felder, was sie zeigen – die Renderer lesen es dort.</summary>
    private static void Verweise(MarkdownDocument dokument, VerweisKontext? kontext)
    {
        kontext ??= VerweisKontext.Leer;

        foreach (var verweis in dokument.Descendants<VerweisInline>())
        {
            if (kontext.Aufloesen(verweis) is { } ziel)
            {
                verweis.SetData(VerweisHtmlRenderer.ZielSchluessel, ziel);
            }
        }

        foreach (var feld in dokument.Descendants<FeldInline>())
        {
            if (kontext.Wert(feld.Name) is { } wert)
            {
                feld.SetData(FeldHtmlRenderer.WertSchluessel, wert);
            }
        }
    }

    /// <summary>Die Namen der Textmarken in einem Kapiteltext.</summary>
    public static List<string> Marken(string? markdown) =>
        string.IsNullOrWhiteSpace(markdown)
            ? []
            : Markdig.Markdown.Parse(markdown, Pipeline).Descendants<MarkeInline>().Select(m => m.Name).ToList();

    /// <summary>Die Nummern der Dokumente, auf die ein Kapiteltext verweist.</summary>
    public static List<string> Dokumentverweise(string? markdown) =>
        string.IsNullOrWhiteSpace(markdown)
            ? []
            : Markdig.Markdown.Parse(markdown, Pipeline).Descendants<VerweisInline>()
                .Where(v => v.Art == VerweisArt.Dokument).Select(v => v.Ziel).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>
    /// Setzt Felder fest in den Text ein – beim Anlegen einer Aufzeichnung aus einer Vorlage.
    /// Ersetzt wird genau die Stelle im Quelltext; der Rest bleibt Zeichen für Zeichen.
    /// </summary>
    public static string FelderEinsetzen(string? markdown, IReadOnlyDictionary<string, string> werte)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return markdown ?? string.Empty;
        }

        var text = markdown.Replace("\r\n", "\n");
        var felder = Markdig.Markdown.Parse(text, Pipeline).Descendants<FeldInline>()
            .Where(f => werte.ContainsKey(f.Name))
            .OrderByDescending(f => f.Span.Start)
            .ToList();

        foreach (var feld in felder)
        {
            // Mehrzeilig – etwa die Beschreibung einer Meldung – mit <br>: Der Umbruch hält in einer
            // Tabellenzelle und wird außerhalb beim Vereinheitlichen zum gewohnten Rückstrich.
            var zeilen = werte[feld.Name].Replace("\r\n", "\n").Split('\n').Select(z => z.Trim()).Where(z => z.Length > 0);
            var wert = string.Join(ZellenUmbruchInline.Markdown, zeilen.Select(z =>
                MarkdownNormalizer.Text(z, inTabelle: true, amAnfang: false, inVerweis: false, amEnde: false)));
            text = text[..feld.Span.Start] + wert + text[(feld.Span.End + 1)..];
        }

        return text;
    }

    /// <summary>Wie viele Abbildungen und Fußnoten ein Kapiteltext hat – für die Zählung über Kapitel hinweg.</summary>
    public static (int Abbildungen, int Fussnoten) Zaehlen(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return (0, 0);
        }

        var dokument = Markdig.Markdown.Parse(markdown, Pipeline);

        return (
            dokument.Descendants<ParagraphBlock>().Count(a => BildVerweis.Abbildung(a) is { } b && BildVerweis.TryParse(b.Url, out _)),
            dokument.Descendants<Footnote>().Count());
    }

    /// <summary>Die Texte der Fußnoten eines Kapitels als Markdown, in der Reihenfolge ihrer Marken.</summary>
    public static List<string> FussnotenTexte(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return [];
        }

        return Markdig.Markdown.Parse(markdown, Pipeline)
            .Descendants<Footnote>()
            .OrderBy(f => f.Order)
            .Select(MarkdownNormalizer.FussnotenText)
            .ToList();
    }

    /// <summary>Die Dateien, auf die die Bilder eines Kapiteltexts verweisen.</summary>
    public static IEnumerable<Guid> Bilder(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return [];
        }

        return Markdig.Markdown.Parse(markdown, Pipeline)
            .Descendants<LinkInline>()
            .Where(l => l.IsImage)
            .Select(l => BildVerweis.TryParse(l.Url, out var v) ? v.FileId : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();
    }

    /// <summary>
    /// Die Beschriftung jedes Bildes im Text, nach Datei. Steht dieselbe Datei mehrfach da,
    /// zählt die erste.
    /// </summary>
    public static IReadOnlyDictionary<Guid, string> Beschriftungen(string? markdown)
    {
        var ergebnis = new Dictionary<Guid, string>();

        if (string.IsNullOrWhiteSpace(markdown))
        {
            return ergebnis;
        }

        foreach (var bild in Markdig.Markdown.Parse(markdown, Pipeline).Descendants<LinkInline>().Where(l => l.IsImage))
        {
            if (BildVerweis.TryParse(bild.Url, out var verweis))
            {
                ergebnis.TryAdd(verweis.FileId, BildVerweis.Beschriftung(bild));
            }
        }

        return ergebnis;
    }

    /// <summary>
    /// Setzt die Beschriftung jedes Bildes dieser Datei neu. Breite und Stelle bleiben.
    /// </summary>
    public static string BeschriftungSetzen(string markdown, Guid fileId, string beschriftung) =>
        Bildmarkdown().Replace(markdown, m =>
            BildVerweis.TryParse(m.Groups["url"].Value, out var verweis) && verweis.FileId == fileId
                ? verweis.Markdown(beschriftung)
                : m.Value);

    /// <summary><c>![Beschriftung](anlage:…)</c> – die Beschriftung mit maskierten Klammern, wie <see cref="BildVerweis.Markdown"/> sie schreibt.</summary>
    [System.Text.RegularExpressions.GeneratedRegex(@"!\[(?:\\.|[^\\\]])*\]\((?<url>anlage:[^)\s]+)\)", System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
    private static partial System.Text.RegularExpressions.Regex Bildmarkdown();

    /// <summary>
    /// Entschärft Verweise mit unerlaubtem Schema. Die Vorschau soll auch dann etwas zeigen,
    /// wenn der Text noch Fehler enthält – nur eben nichts Gefährliches.
    /// <para>
    /// Auch die Kurzform in spitzen Klammern zählt: Aus <c>&lt;javascript:…&gt;</c> machte
    /// Markdig sonst einen anklickbaren Verweis. Sie wird zu gewöhnlichem Text.
    /// </para>
    /// </summary>
    private static void NeutralizeUnsafeLinks(MarkdownDocument dokument)
    {
        // Was nicht schon als Abbildung vorgemerkt ist, erscheint nur als Hinweis: ein Bild
        // mitten im Text ist nicht zugelassen, und eine fremde Adresse darin ließe jeden Leser
        // beim Öffnen den fremden Server anfragen. Eine Abbildung schreibt ihr eigener Renderer.
        foreach (var bild in dokument.Descendants<LinkInline>().Where(l => l.IsImage).ToList())
        {
            var beschriftung = string.Concat(bild.Descendants<LiteralInline>().Select(l => l.Content.ToString()));
            bild.ReplaceBy(new LiteralInline(
                string.IsNullOrWhiteSpace(beschriftung) ? "[Bild]" : $"[Bild: {beschriftung}]"));
        }

        foreach (var link in dokument.Descendants<LinkInline>())
        {
            if (!IstSichereAdresse(link.Url))
            {
                link.Url = string.Empty;
            }
        }

        foreach (var autolink in dokument.Descendants<AutolinkInline>().ToList())
        {
            if (!autolink.IsEmail && !IstSichereAdresse(autolink.Url))
            {
                autolink.ReplaceBy(new LiteralInline(autolink.Url));
            }
        }
    }

    private static bool IstSichereAdresse(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return true;
        }

        var adresse = url.Trim();

        // Verweise innerhalb des Dokuments und relative Pfade sind unbedenklich.
        if (adresse.StartsWith('#') || adresse.StartsWith('/'))
        {
            return true;
        }

        // Ohne Doppelpunkt gibt es kein Schema – dann ist es ein relativer Pfad.
        if (!adresse.Contains(':'))
        {
            return true;
        }

        return ErlaubteSchemata.Any(s => adresse.StartsWith(s, StringComparison.OrdinalIgnoreCase));
    }
}
