// Übernommen aus cleverDocs (QuACX) für die Kapiteldokumente von myDocs (194); Bezeichner wie dort.
#pragma warning disable CA1710, CA1859, CA1861, CA1305, CA1307, CA1309, CA1310, CA1822, CA1062, CA1002, CA2227, CA1716, CA1720, CA1711, CA1724, CA1034, CA1024, CA1805, CA1805, CA1850, CA1847, CA1866, CA1865, IDE0057
using System.Globalization;
using Markdig;
using Markdig.Extensions.Footnotes;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Parsers.Inlines;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace MyDocs.Shared.Markdown;

/// <summary>
/// Was cleverDocs über CommonMark hinaus versteht: Tastenbefehle, Abbildungen mit Unterschrift
/// und Fußnoten in einer Form, die zur Vorschau passt.
/// <para>
/// Muss <b>nach</b> <c>UseFootnotes</c> eingehängt werden – es ersetzt dessen Ausgabe.
/// </para>
/// </summary>
/// <param name="fuerEditor">
/// Schreibt HTML für den Kapitel-Editor statt für die Vorschau: Abbildungen mit Datei und Breite
/// als Attribute, Fußnoten als Marke mit dem Text darin, Tasten als ein Element. Gelesen wird
/// in beiden Fällen gleich – nur die Ausgabe unterscheidet sich.
/// </param>
public class MarkdownErweiterung(bool fuerEditor = false) : IMarkdownExtension
{
    /// <summary>Unter diesem Schlüssel hängt <see cref="AbbildungHtml"/> an einem Absatz.</summary>
    public const string AbbildungSchluessel = "cleverDocs.Abbildung";

    /// <summary>Unter diesem Schlüssel hängt an einer Fußnote ihr Text als Markdown – für den Editor.</summary>
    public const string FussnotenTextSchluessel = "cleverDocs.FussnotenText";

    public MarkdownErweiterung() : this(false)
    {
    }

    public void Setup(MarkdownPipelineBuilder pipeline)
    {
        pipeline.InlineParsers.AddIfNotAlready<TastenParser>();
        pipeline.InlineParsers.AddIfNotAlready<KlammerParser>();

        // Vor dem Kurzverweis: Der setzt ebenfalls bei „<“ an.
        if (!pipeline.InlineParsers.Contains<ZellenUmbruchParser>())
        {
            if (pipeline.InlineParsers.Contains<AutolinkInlineParser>())
            {
                pipeline.InlineParsers.InsertBefore<AutolinkInlineParser>(new ZellenUmbruchParser());
            }
            else
            {
                pipeline.InlineParsers.Add(new ZellenUmbruchParser());
            }
        }

        // Vor dem Verweis- und dem Fußnotenleser: Beide setzen ebenfalls bei „[“ an.
        if (!pipeline.InlineParsers.Contains<VerweisParser>())
        {
            pipeline.InlineParsers.Insert(0, new VerweisParser());
        }
    }

    public void Setup(MarkdownPipeline pipeline, IMarkdownRenderer renderer)
    {
        if (renderer is not HtmlRenderer html)
        {
            return;
        }

        html.ObjectRenderers.AddIfNotAlready(new TastenHtmlRenderer(fuerEditor));
        html.ObjectRenderers.AddIfNotAlready(new ZellenUmbruchHtmlRenderer());
        html.ObjectRenderers.AddIfNotAlready(new VerweisHtmlRenderer(fuerEditor));
        html.ObjectRenderers.AddIfNotAlready(new FeldHtmlRenderer(fuerEditor));
        html.ObjectRenderers.AddIfNotAlready(new MarkeHtmlRenderer(fuerEditor));
        html.ObjectRenderers.Replace<ParagraphRenderer>(new AbbildungsAbsatzRenderer(fuerEditor));
        html.ObjectRenderers.Replace<HtmlFootnoteLinkRenderer>(new FussnotenVerweisRenderer(fuerEditor));
        html.ObjectRenderers.Replace<HtmlFootnoteGroupRenderer>(new FussnotenRenderer(fuerEditor));
    }
}

/// <summary>
/// Ein Tastenbefehl: <c>++Strg+Umschalt+S++</c>. Jede Taste steht für sich, das Plus dazwischen
/// trennt sie.
/// <para>
/// Eine eigene Schreibweise statt <c>&lt;kbd&gt;</c>: HTML ist im Kapiteltext abgeschaltet, und
/// das soll so bleiben – eingebettetes HTML ist der Weg, auf dem Skript in die Vorschau käme.
/// </para>
/// </summary>
public class TastenInline : LeafInline
{
    public IReadOnlyList<string> Tasten { get; init; } = [];

    public override string ToString() => string.Join("+", Tasten);
}

/// <summary>Erkennt <c>++…++</c> innerhalb einer Zeile.</summary>
public class TastenParser : InlineParser
{
    public TastenParser()
    {
        OpeningCharacters = ['+'];
    }

    public override bool Match(InlineProcessor processor, ref StringSlice slice)
    {
        if (slice.PeekChar(1) != '+')
        {
            return false;
        }

        var anfang = slice.Start;
        var text = slice.Text;
        var innen = anfang + 2;
        var ende = text.IndexOf("++", innen, slice.End - innen + 1, StringComparison.Ordinal);

        if (ende <= innen)
        {
            return false;
        }

        var inhalt = text[innen..ende];

        if (inhalt.Contains('\n') || char.IsWhiteSpace(inhalt[0]) || char.IsWhiteSpace(inhalt[^1]))
        {
            return false;
        }

        var tasten = inhalt.Split('+').Select(t => t.Trim()).ToList();

        if (tasten.Any(t => t.Length == 0))
        {
            return false;
        }

        processor.Inline = new TastenInline
        {
            Tasten = tasten,
            Span = new SourceSpan(processor.GetSourcePosition(anfang, out var zeile, out var spalte),
                processor.GetSourcePosition(ende + 1)),
            Line = zeile,
            Column = spalte
        };

        slice.Start = ende + 2;
        return true;
    }
}

/// <summary>
/// Jede Taste als <c>&lt;kbd&gt;</c>, das Plus dazwischen als gewöhnlicher Text. Für den Editor
/// der ganze Befehl in einem <c>&lt;kbd&gt;</c> – dort ist er eine Auszeichnung am Text.
/// </summary>
public class TastenHtmlRenderer(bool fuerEditor = false) : HtmlObjectRenderer<TastenInline>
{
    protected override void Write(HtmlRenderer renderer, TastenInline obj)
    {
        if (!renderer.EnableHtmlForInline)
        {
            renderer.WriteEscape(obj.ToString());
            return;
        }

        if (fuerEditor)
        {
            renderer.Write("<kbd>").WriteEscape(obj.ToString()).Write("</kbd>");
            return;
        }

        for (var i = 0; i < obj.Tasten.Count; i++)
        {
            if (i > 0)
            {
                renderer.Write("+");
            }

            renderer.Write("<kbd>").WriteEscape(obj.Tasten[i]).Write("</kbd>");
        }
    }
}

/// <summary>
/// Ein Zeilenumbruch, geschrieben <c>&lt;br&gt;</c> – der einzige Weg zu einem Umbruch in einer
/// Tabellenzelle, denn eine Zeile der Pipe-Tabelle endet mit der Zeile im Quelltext.
/// <para>
/// <b>Kein HTML.</b> HTML bleibt abgeschaltet; erkannt wird nur genau diese Schreibweise, auch als
/// <c>&lt;br/&gt;</c> und <c>&lt;br /&gt;</c>. Wer die Zeichen als Text meint, schreibt <c>\&lt;br&gt;</c>.
/// </para>
/// <para>
/// Bewusst kein <see cref="LineBreakInline"/>: Daran trennt Markdig die Zeilen einer Pipe-Tabelle,
/// und ein Umbruch in einer Zelle zerbräche die Tabelle.
/// </para>
/// </summary>
public class ZellenUmbruchInline : LeafInline
{
    /// <summary>Die einheitliche Schreibweise.</summary>
    public const string Markdown = "<br>";

    public override string ToString() => Markdown;
}

/// <summary>Erkennt <c>&lt;br&gt;</c>, <c>&lt;br/&gt;</c> und <c>&lt;br /&gt;</c>, ohne Rücksicht auf Groß- und Kleinschreibung.</summary>
public class ZellenUmbruchParser : InlineParser
{
    private static readonly string[] Schreibweisen = ["<br>", "<br/>", "<br />"];

    public ZellenUmbruchParser()
    {
        OpeningCharacters = ['<'];
    }

    public override bool Match(InlineProcessor processor, ref StringSlice slice)
    {
        var anfang = slice.Start;
        var rest = slice.Text.AsSpan(anfang, slice.End - anfang + 1);

        foreach (var schreibweise in Schreibweisen)
        {
            if (!rest.StartsWith(schreibweise, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            processor.Inline = new ZellenUmbruchInline
            {
                Span = new SourceSpan(processor.GetSourcePosition(anfang, out var zeile, out var spalte),
                    processor.GetSourcePosition(anfang + schreibweise.Length - 1)),
                Line = zeile,
                Column = spalte
            };

            slice.Start = anfang + schreibweise.Length;
            return true;
        }

        return false;
    }
}

/// <summary>Der Umbruch als <c>&lt;br /&gt;</c> – in der Vorschau wie im Editor, dort wird er zum harten Umbruch.</summary>
public class ZellenUmbruchHtmlRenderer : HtmlObjectRenderer<ZellenUmbruchInline>
{
    protected override void Write(HtmlRenderer renderer, ZellenUmbruchInline obj)
    {
        // Mit Zeilenende wie Markdigs harter Umbruch – sonst hielte der Vergleich beim
        // Vereinheitlichen „<br>“ und „\“ außerhalb von Tabellen für verschieden.
        if (renderer.EnableHtmlForInline)
        {
            renderer.WriteLine("<br />");
        }
        else
        {
            renderer.WriteLine();
        }
    }
}

/// <summary>Was die Vorschau für eine Abbildung braucht. <c>Quelle</c> leer: Bild nicht abrufbar.</summary>
public sealed record AbbildungHtml(int Nummer, string Beschriftung, string? Quelle, int Breite, Guid FileId);

/// <summary>
/// Ein Absatz, der nur aus einem Bild besteht, wird zur Abbildung mit Unterschrift – wie im PDF.
/// Alle anderen Absätze bleiben, wie Markdig sie schreibt.
/// </summary>
public class AbbildungsAbsatzRenderer(bool fuerEditor = false) : ParagraphRenderer
{
    protected override void Write(HtmlRenderer renderer, ParagraphBlock obj)
    {
        if (obj.GetData(MarkdownErweiterung.AbbildungSchluessel) is not AbbildungHtml abbildung)
        {
            base.Write(renderer, obj);
            return;
        }

        var unterschrift = $"Abbildung {abbildung.Nummer.ToString(CultureInfo.InvariantCulture)}: {abbildung.Beschriftung}";

        if (!renderer.EnableHtmlForBlock)
        {
            renderer.WriteEscape(unterschrift).WriteLine();
            return;
        }

        renderer.EnsureLine();

        if (fuerEditor)
        {
            // Die Nummer zählt der Editor selbst; Datei und Breite braucht er zum Zurückschreiben.
            renderer.Write($"<figure data-datei=\"{abbildung.FileId}\" data-breite=\"{abbildung.Breite.ToString(CultureInfo.InvariantCulture)}\">");

            if (abbildung.Quelle is { } adresse)
            {
                renderer.Write("<img src=\"").WriteEscapeUrl(adresse).Write("\" />");
            }

            renderer.Write("<figcaption>").WriteEscape(abbildung.Beschriftung).Write("</figcaption></figure>").WriteLine();
            return;
        }

        renderer.Write($"<figure class=\"abbildung abbildung-{abbildung.Breite.ToString(CultureInfo.InvariantCulture)}\">");

        if (abbildung.Quelle is { } quelle)
        {
            renderer.Write("<img src=\"").WriteEscapeUrl(quelle).Write("\" alt=\"")
                .WriteEscape(abbildung.Beschriftung).Write("\" />");
        }
        else
        {
            renderer.Write("<div class=\"abbildung-fehlt\">Bild nicht verfügbar</div>");
        }

        renderer.Write("<figcaption>").WriteEscape(unterschrift).Write("</figcaption></figure>").WriteLine();
    }
}

/// <summary>
/// Die Fußnotenmarke als hochgestellte Zahl – ohne Sprungverweis. Ein <c>href="#fn:1"</c> löste
/// in Blazor gegen die Basisadresse auf und führte aus der Seite heraus.
/// </summary>
public class FussnotenVerweisRenderer(bool fuerEditor = false) : HtmlObjectRenderer<FootnoteLink>
{
    protected override void Write(HtmlRenderer renderer, FootnoteLink obj)
    {
        // Den Rücksprung hängt Markdig an den Fußnotentext. Ohne Sprungverweise braucht es ihn nicht.
        if (obj.IsBackLink)
        {
            return;
        }

        var nummer = obj.Footnote.Order.ToString(CultureInfo.InvariantCulture);

        if (fuerEditor && renderer.EnableHtmlForInline)
        {
            var text = obj.Footnote.GetData(MarkdownErweiterung.FussnotenTextSchluessel) as string ?? string.Empty;
            renderer.Write("<sup data-fussnote=\"").WriteEscape(text).Write("\"></sup>");
            return;
        }

        if (renderer.EnableHtmlForInline)
        {
            renderer.Write("<sup class=\"fussnote-verweis\">").Write(nummer).Write("</sup>");
        }
        else
        {
            renderer.Write(nummer);
        }
    }
}

/// <summary>Die Fußnoten am Ende des Kapitels, wie im PDF.</summary>
public class FussnotenRenderer(bool fuerEditor = false) : HtmlObjectRenderer<FootnoteGroup>
{
    protected override void Write(HtmlRenderer renderer, FootnoteGroup obj)
    {
        // Im Editor steht der Text an der Marke selbst.
        if (fuerEditor)
        {
            return;
        }

        if (!renderer.EnableHtmlForBlock)
        {
            foreach (var fussnote in obj.OfType<Footnote>())
            {
                renderer.WriteChildren(fussnote);
            }

            return;
        }

        renderer.EnsureLine();
        renderer.WriteLine("<ol class=\"fussnoten\">");

        foreach (var fussnote in obj.OfType<Footnote>())
        {
            renderer.Write($"<li value=\"{fussnote.Order.ToString(CultureInfo.InvariantCulture)}\">");
            renderer.WriteChildren(fussnote);
            renderer.WriteLine("</li>");
        }

        renderer.WriteLine("</ol>");
    }
}
