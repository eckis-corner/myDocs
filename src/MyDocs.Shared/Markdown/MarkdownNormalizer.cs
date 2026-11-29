// Übernommen aus cleverDocs (QuACX) für die Kapiteldokumente von myDocs (194); Bezeichner wie dort.
#pragma warning disable CA1710, CA1859, CA1861, CA1305, CA1307, CA1309, CA1310, CA1822, CA1062, CA1002, CA2227, CA1716, CA1720, CA1711, CA1724, CA1034, CA1024, CA1805, CA1805, CA1850, CA1847, CA1866, CA1865, IDE0057
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Extensions.Footnotes;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace MyDocs.Shared.Markdown;

/// <summary>
/// Bringt einen Kapiteltext in eine einheitliche Schreibweise: <c>**fett**</c>, <c>*kursiv*</c>,
/// <c>-</c> für Aufzählungen, ein Absatz je Zeile, Codeblöcke mit <c>```</c>, Verweise inline.
/// <para>
/// <b>Wozu:</b> Der Editor schreibt immer dieselbe Form. Ohne Vereinheitlichung zeigte der
/// Fassungsvergleich beim ersten Speichern eines alten Kapitels Änderungen, die keine sind – aus
/// <c>__fett__</c> würde <c>**fett**</c>, aus zwei Zeilen eine.
/// </para>
/// <para>
/// <b>Sicherheitsnetz:</b> Die neue Schreibweise gilt nur, wenn die Vorschau daraus genau dasselbe
/// macht wie aus der alten. Weicht etwas ab – ein Fall, den diese Klasse nicht vorhergesehen
/// hat –, bleibt der Text, wie er war. Vereinheitlichen darf nie heißen, den Inhalt zu ändern.
/// </para>
/// </summary>
public static partial class MarkdownNormalizer
{
    /// <summary>Die einheitliche Schreibweise – oder der Text unverändert, wo sie den Inhalt änderte.</summary>
    public static string Normalize(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return string.Empty;
        }

        // Zeilenenden gehören immer dazu – auch dort, wo der Text sonst bleibt, wie er ist.
        markdown = markdown.Replace("\r\n", "\n").Replace('\r', '\n');

        string neu;

        try
        {
            neu = Schreiben(Markdig.Markdown.Parse(markdown, MarkdownService.Pipeline));
        }
        catch (NichtVereinheitlichbar)
        {
            return markdown;
        }

        return Gleichwertig(markdown, neu) ? neu : markdown;
    }

    /// <summary>
    /// Ob zwei Texte dasselbe darstellen. Verglichen wird das HTML der Vorschau, mit Leerraum
    /// zusammengefasst: Ein Zeilenumbruch innerhalb eines Absatzes ist dort ein Leerzeichen.
    /// </summary>
    public static bool Gleichwertig(string alt, string neu)
    {
        var service = new MarkdownService();
        var optionen = new MarkdownService.HtmlOptionen(id => $"/{id}");

        return Leerraum(service.ToHtml(alt, optionen)) == Leerraum(service.ToHtml(neu, optionen));
    }

    private static string Leerraum(string html)
    {
        var text = MehrfacherLeerraum().Replace(html, " ").Trim().Replace("> <", "><");

        // Direkt ineinander verschachtelte Auszeichnungen in fester Reihenfolge: <del><strong>
        // und <strong><del> sehen gleich aus. Der Editor kennt keine Reihenfolge und schreibt
        // sie immer gleich – ohne das fiele jedes solche Kapitel in den Markdown-Modus.
        text = OeffnendeFolge().Replace(text, m => string.Concat(
            Tags(m.Value).OrderBy(t => Array.IndexOf(Auszeichnungsrang, t)).Select(t => $"<{t}>")));
        text = SchliessendeFolge().Replace(text, m => string.Concat(
            Tags(m.Value).OrderByDescending(t => Array.IndexOf(Auszeichnungsrang, t)).Select(t => $"</{t}>")));

        return text;
    }

    private static readonly string[] Auszeichnungsrang = ["strong", "em", "del", "mark"];

    private static IEnumerable<string> Tags(string folge) =>
        folge.Split(['<', '>', '/'], StringSplitOptions.RemoveEmptyEntries);

    [GeneratedRegex(@"(?:<(?:strong|em|del|mark)>){2,}")]
    private static partial Regex OeffnendeFolge();

    [GeneratedRegex(@"(?:</(?:strong|em|del|mark)>){2,}")]
    private static partial Regex SchliessendeFolge();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MehrfacherLeerraum();

    /// <summary>Etwas, das hier nicht vorgesehen ist – dann bleibt der Text, wie er ist.</summary>
    private sealed class NichtVereinheitlichbar : Exception;

    // ---- Blöcke ----------------------------------------------------------------------------

    private static string Schreiben(MarkdownDocument dokument)
    {
        var bloecke = new List<string>();

        foreach (var block in dokument)
        {
            switch (block)
            {
                // Fußnoten ans Ende, Verweisdefinitionen entfallen: Die Verweise stehen inline.
                case FootnoteGroup:
                case LinkReferenceDefinitionGroup:
                    continue;

                default:
                    bloecke.Add(Block(block));
                    break;
            }
        }

        foreach (var gruppe in dokument.OfType<FootnoteGroup>())
        {
            foreach (var fussnote in gruppe.OfType<Footnote>().OrderBy(f => f.Order))
            {
                bloecke.Add(Fussnote(fussnote));
            }
        }

        return string.Join("\n\n", bloecke.Where(b => b.Length > 0)).TrimEnd();
    }

    private static string Block(Block block) => block switch
    {
        ParagraphBlock absatz => Inlines(absatz.Inline).Trim(),
        ListBlock liste => Liste(liste),
        QuoteBlock zitat => Einruecken(Bloecke(zitat), "> ", "> ", leer: ">"),
        FencedCodeBlock code => Codeblock(code, code.Info),
        CodeBlock code => Codeblock(code, null),
        Table tabelle => Tabelle(tabelle),
        _ => throw new NichtVereinheitlichbar()
    };

    /// <summary>Die Blöcke eines Behälters, durch Leerzeilen getrennt.</summary>
    private static string Bloecke(ContainerBlock behaelter, string trenner = "\n\n") =>
        string.Join(trenner, behaelter.Where(b => b is not LinkReferenceDefinitionGroup).Select(Block));

    /// <summary>
    /// Setzt vor die erste Zeile <paramref name="erste"/>, vor jede weitere <paramref name="weitere"/>;
    /// eine leere Zeile bekommt <paramref name="leer"/> (bei Listen nichts, bei Zitaten <c>&gt;</c>).
    /// </summary>
    private static string Einruecken(string text, string erste, string weitere, string leer = "")
    {
        var zeilen = text.Split('\n');
        var aus = new StringBuilder();

        for (var i = 0; i < zeilen.Length; i++)
        {
            if (i > 0)
            {
                aus.Append('\n');
            }

            if (zeilen[i].Length == 0)
            {
                aus.Append(i == 0 ? erste.TrimEnd() : leer);
            }
            else
            {
                aus.Append(i == 0 ? erste : weitere).Append(zeilen[i]);
            }
        }

        return aus.ToString();
    }

    private static string Liste(ListBlock liste)
    {
        var nummer = liste.IsOrdered && int.TryParse(liste.OrderedStart, out var start) ? start : 1;
        var eintraege = new List<string>();

        foreach (var eintrag in liste.Cast<ListItemBlock>())
        {
            var marke = liste.IsOrdered ? $"{nummer++}. " : "- ";
            var trenner = liste.IsLoose ? "\n\n" : "\n";
            var inhalt = Bloecke(eintrag, trenner);

            eintraege.Add(Einruecken(inhalt, marke, new string(' ', marke.Length)));
        }

        return string.Join(liste.IsLoose ? "\n\n" : "\n", eintraege);
    }

    private static string Codeblock(LeafBlock code, string? info)
    {
        var zeilen = code.Lines.Lines.Take(code.Lines.Count).Select(z => z.Slice.ToString()).ToList();

        // Ein eingerückter Codeblock trägt Leerzeilen am Ende mit; im Zaun wären sie Inhalt.
        while (zeilen.Count > 0 && string.IsNullOrWhiteSpace(zeilen[^1]))
        {
            zeilen.RemoveAt(zeilen.Count - 1);
        }

        var laengster = zeilen.Select(z => LaengsteFolge(z, '`')).DefaultIfEmpty(0).Max();
        var zaun = new string('`', Math.Max(3, laengster + 1));

        return $"{zaun}{info?.Trim()}\n{string.Join('\n', zeilen)}{(zeilen.Count > 0 ? "\n" : "")}{zaun}";
    }

    private static string Tabelle(Table tabelle)
    {
        var zeilen = tabelle.OfType<TableRow>().ToList();
        var spalten = zeilen.Max(z => z.Count);

        if (zeilen.Count == 0 || !zeilen[0].IsHeader)
        {
            throw new NichtVereinheitlichbar();
        }

        string Zeile(TableRow zeile)
        {
            var zellen = zeile.OfType<TableCell>()
                .Select(z => string.Join(" ", z.OfType<ParagraphBlock>().Select(a => Inlines(a.Inline, inTabelle: true).Trim())))
                .ToList();

            while (zellen.Count < spalten)
            {
                zellen.Add(string.Empty);
            }

            return "| " + string.Join(" | ", zellen) + " |";
        }

        var aus = new StringBuilder();
        aus.Append(Zeile(zeilen[0])).Append('\n');

        aus.Append('|');
        for (var i = 0; i < spalten; i++)
        {
            var ausrichtung = i < tabelle.ColumnDefinitions.Count ? tabelle.ColumnDefinitions[i].Alignment : null;
            aus.Append(ausrichtung switch
            {
                TableColumnAlign.Left => ":---|",
                TableColumnAlign.Center => ":---:|",
                TableColumnAlign.Right => "---:|",
                _ => "---|"
            });
        }

        foreach (var zeile in zeilen.Skip(1))
        {
            aus.Append('\n').Append(Zeile(zeile));
        }

        return aus.ToString();
    }

    /// <summary>
    /// Der Text einer Tabellenzelle in der einheitlichen Schreibweise – so, wie er in der Zeile
    /// der Tabelle steht. Für das Formular, das Tabellen aus Vorlage und Eingaben neu zusammensetzt.
    /// Was sich nicht vereinheitlichen lässt, kommt als maskierter reiner Text zurück.
    /// </summary>
    public static string Zelle(TableCell zelle)
    {
        try
        {
            return string.Join(" ", zelle.OfType<ParagraphBlock>().Select(a => Inlines(a.Inline, inTabelle: true).Trim()));
        }
        catch (NichtVereinheitlichbar)
        {
            var text = string.Concat(zelle.Descendants<LiteralInline>().Select(l => l.Content.ToString())).Trim();
            return Text(text, inTabelle: true, amAnfang: false, inVerweis: false, amEnde: true);
        }
    }

    /// <summary>
    /// Der Text einer Fußnote als Markdown auf einer Zeile – so, wie der Editor ihn an der Marke
    /// hält. Mehrere Absätze kennt er dort nicht; sie werden zu einem, und die Prüfung nach dem
    /// Laden bemerkt das und schickt das Kapitel in den Markdown-Modus.
    /// </summary>
    public static string FussnotenText(Footnote fussnote)
    {
        try
        {
            return string.Join(" ", fussnote.OfType<ParagraphBlock>().Select(a => Inlines(a.Inline).Trim()));
        }
        catch (NichtVereinheitlichbar)
        {
            return string.Empty;
        }
    }

    /// <summary>Die Marke einer Fußnote, „^1“ – Markdig führt das Dach schon in der Bezeichnung.</summary>
    private static string Marke(Footnote fussnote) =>
        fussnote.Label is { } marke && marke.StartsWith('^') ? marke : $"^{fussnote.Label}";

    private static string Fussnote(Footnote fussnote)
    {
        var inhalt = Bloecke(fussnote);
        return Einruecken(inhalt, $"[{Marke(fussnote)}]: ", "    ");
    }

    // ---- Inline ----------------------------------------------------------------------------

    /// <summary>
    /// Die Inlines in Lesereihenfolge. Was hinter einer offenen Klammer folgt, hängt Markdig
    /// manchmal an die Klammer statt daneben – hier steht es wieder in einer Reihe.
    /// </summary>
    private static IEnumerable<Inline> Flach(ContainerInline inlines)
    {
        foreach (var inline in inlines)
        {
            yield return inline;

            if (inline is DelimiterInline offen)
            {
                foreach (var kind in Flach(offen))
                {
                    yield return kind;
                }
            }
        }
    }

    /// <param name="inVerweis">Im Text eines Verweises oder Bildes: Dort beendete eine nackte „]“ ihn vorzeitig.</param>
    private static string Inlines(ContainerInline? inlines, bool inTabelle = false, bool inVerweis = false)
    {
        if (inlines is null)
        {
            return string.Empty;
        }

        var aus = new StringBuilder();

        // Aufeinanderfolgender Text wird gesammelt: Markdig zerlegt „TC_QAX“ an jedem
        // möglichen Auszeichnungszeichen. Erst am Stück lässt sich sagen, ob ein Unterstrich
        // mitten im Wort steht – und dann keinen Rückstrich braucht.
        var text = new StringBuilder();

        void Text(bool amEnde = false)
        {
            if (text.Length > 0)
            {
                // In einer Tabellenzelle beginnt nichts eine Liste oder ein Zitat – dort gibt es
                // nur Text.
                var amAnfang = !inTabelle && (aus.Length == 0 || aus[^1] == '\n');
                aus.Append(MarkdownNormalizer.Text(text.ToString(), inTabelle, amAnfang, inVerweis, amEnde));
                text.Clear();
            }
        }

        foreach (var inline in Flach(inlines))
        {
            if (inline is LiteralInline literal)
            {
                text.Append(literal.Content.ToString());
                continue;
            }

            // Eine Klammer ohne Gegenstück lässt Markdig als offenen Platzhalter stehen – sie ist Text.
            if (inline is DelimiterInline offen)
            {
                text.Append(offen.ToLiteral());
                continue;
            }

            Text();
            aus.Append(Inline(inline, inTabelle, inVerweis));
        }

        Text(amEnde: true);
        return aus.ToString();
    }

    private static string Inline(Inline inline, bool inTabelle, bool inVerweis) => inline switch
    {
        // Das Original lassen: „&amp;“ bleibt „&amp;“ und wird nicht zu einem nackten „&“,
        // das vor einem Wort zur Entität würde.
        HtmlEntityInline entitaet => entitaet.Original.ToString(),

        EmphasisInline betonung => Betonung(betonung, inTabelle, inVerweis),

        CodeInline code => Code(code.Content),

        TastenInline tasten => $"++{string.Join("+", tasten.Tasten)}++",

        VerweisInline verweis => verweis.ToString(),
        FeldInline feld => feld.ToString(),
        MarkeInline marke => marke.ToString(),

        FootnoteLink { IsBackLink: true } => string.Empty,
        FootnoteLink verweis => $"[{Marke(verweis.Footnote)}]",

        LinkInline { IsImage: true } bild => $"![{Inlines(bild, inTabelle, inVerweis: true)}]({Adresse(bild.Url, bild.Title)})",
        LinkInline verweis => $"[{Inlines(verweis, inTabelle, inVerweis: true)}]({Adresse(verweis.Url, verweis.Title)})",

        AutolinkInline kurz => $"<{kurz.Url}>",

        // In einer Zelle geht ein Umbruch nur als <br>. Außerhalb ist der Rückstrich die
        // einheitliche Form – dieselbe, die der Editor dort schreibt.
        ZellenUmbruchInline => inTabelle ? ZellenUmbruchInline.Markdown : "\\\n",

        // Ein harter Umbruch als Rückstrich – sichtbar, anders als zwei Leerzeichen am Zeilenende.
        LineBreakInline { IsHard: true } => inTabelle ? throw new NichtVereinheitlichbar() : "\\\n",
        LineBreakInline => " ",

        _ => throw new NichtVereinheitlichbar()
    };

    private static string Betonung(EmphasisInline betonung, bool inTabelle, bool inVerweis)
    {
        var zeichen = betonung.DelimiterChar switch
        {
            '*' or '_' => new string('*', betonung.DelimiterCount),
            '~' or '=' when betonung.DelimiterCount == 2 => new string(betonung.DelimiterChar, 2),
            _ => throw new NichtVereinheitlichbar()
        };

        return zeichen + Inlines(betonung, inTabelle, inVerweis) + zeichen;
    }

    internal static string Code(string inhalt)
    {
        var zaun = new string('`', LaengsteFolge(inhalt, '`') + 1);

        // Beginnt oder endet der Code mit einem Backtick, braucht er Abstand zum Zaun. Ein
        // Leerzeichen auf beiden Seiten streicht CommonMark beim Lesen wieder.
        var abstand = inhalt.StartsWith('`') || inhalt.EndsWith('`')
                      || (inhalt.Length > 0 && inhalt.StartsWith(' ') && inhalt.EndsWith(' ') && inhalt.Trim().Length > 0)
            ? " "
            : "";

        return zaun + abstand + inhalt + abstand + zaun;
    }

    internal static string Adresse(string? url, string? titel)
    {
        var adresse = url ?? string.Empty;

        if (adresse.Length == 0 || adresse.Any(c => char.IsWhiteSpace(c) || c is '(' or ')' or '<' or '>'))
        {
            adresse = $"<{adresse.Replace("<", "\\<").Replace(">", "\\>")}>";
        }

        return string.IsNullOrEmpty(titel)
            ? adresse
            : $"{adresse} \"{titel.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"";
    }

    /// <summary>
    /// Maskiert, was sonst als Auszeichnung gelesen würde – und nur das. Ein Unterstrich mitten
    /// im Wort, ein „&amp;“ vor einem Leerzeichen, ein Rückstrich in einem Pfad bleiben, wie sie
    /// sind; ein Rückstrich zu viel machte den Quelltext unleserlich.
    /// </summary>
    /// <param name="amEnde">Nach dem Text kommt nichts mehr – eine Klammer am Schluss kann keinen Verweis beginnen.</param>
    internal static string Text(string text, bool inTabelle, bool amAnfang, bool inVerweis, bool amEnde)
    {
        var aus = new StringBuilder(text.Length + 8);

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            var vorher = i > 0 ? text[i - 1] : '\0';
            var nachher = i + 1 < text.Length ? text[i + 1] : '\0';

            var maskieren = c switch
            {
                '`' => true,

                // Zwischen zwei Leerzeichen – „2 * 3“ – kann ein Sternchen nichts öffnen oder schließen.
                '*' => !(char.IsWhiteSpace(vorher) && char.IsWhiteSpace(nachher)),

                // Eine eckige Klammer nur, wo sie einen Verweis oder eine Fußnote begänne –
                // „[offen]“ in einer Tabelle bleibt, wie es ist.
                '[' => inVerweis || nachher is '^' or '[' || KoennteVerweisSein(text, i, amEnde),

                // Was einen Verweis, ein Feld, Durchgestrichenes oder Markiertes begänne.
                '{' => nachher == '{',
                '~' => nachher == '~' || vorher == '~',
                '=' => nachher == '=' || vorher == '=',
                ']' => inVerweis,

                // Mitten im Wort öffnet und schließt ein Unterstrich nichts.
                '_' => !(char.IsLetterOrDigit(vorher) && char.IsLetterOrDigit(nachher))
                       && !(char.IsWhiteSpace(vorher) && char.IsWhiteSpace(nachher)),

                // Nur vor einem Satzzeichen – oder am Ende, wo das Nächste unbekannt ist.
                '\\' => nachher == '\0' || (char.IsAscii(nachher) && (char.IsPunctuation(nachher) || char.IsSymbol(nachher))),

                // Nur vor etwas, das ein Tag oder ein Kurzverweis sein könnte.
                '<' => char.IsAsciiLetter(nachher) || nachher is '/' or '!' or '?',

                // Nur vor etwas, das eine Entität sein könnte: „&amp;“, „&#160;“.
                '&' => Entitaet().IsMatch(text.AsSpan(i)),

                // Nur wo ein Tastenbefehl begänne: „++“ und direkt ein Zeichen danach. „C++ und“ nicht.
                '+' => nachher == '+' && i + 2 < text.Length && !char.IsWhiteSpace(text[i + 2]) && text[i + 2] != '+',
                '|' => inTabelle,
                _ => false
            };

            if (maskieren)
            {
                aus.Append('\\');
            }

            aus.Append(c);
        }

        var ergebnis = aus.ToString();

        // Was am Zeilenanfang eine Liste, ein Zitat oder eine Überschrift begänne. Bei einer
        // Zahl gehört der Rückstrich vor den Punkt – „\1.“ wäre kein gültiges Maskieren.
        return amAnfang
            ? Zeilenanfang().Replace(ergebnis, m => m.Groups["z"].Success
                ? "\\" + m.Value
                : m.Groups["n"].Value + "\\" + m.Groups["p"].Value, 1)
            : ergebnis;
    }

    /// <summary>
    /// Was am Zeilenanfang einen Block begänne: ein Zitat, eine Überschrift, eine Aufzählung,
    /// eine nummerierte Liste. Die letzten drei nur mit Leerzeichen oder Zeilenende danach –
    /// „14.11.2025“ oder „-5 °C“ beginnen nichts.
    /// </summary>
    [GeneratedRegex(@"^(?:(?<z>>|#{1,6}(?=[ \t]|$)|[+\-](?=[ \t]|$))|(?<n>\d{1,9})(?<p>[.)])(?=[ \t]|$))")]
    private static partial Regex Zeilenanfang();

    [GeneratedRegex(@"^&(?:#[0-9]+|#[xX][0-9a-fA-F]+|[A-Za-z][A-Za-z0-9]*);")]
    private static partial Regex Entitaet();

    /// <summary>
    /// Ob auf die Klammer bei <paramref name="i"/> ein „](“ oder „][“ folgt – oder folgen
    /// könnte, weil der Text vorher endet und ein Verweis danach käme.
    /// </summary>
    private static bool KoennteVerweisSein(string text, int i, bool amEnde)
    {
        var zu = text.IndexOf(']', i + 1);

        if (zu < 0 || zu + 1 >= text.Length)
        {
            return !amEnde;
        }

        return text[zu + 1] is '(' or '[' or ':';
    }

    internal static int LaengsteFolge(string text, char zeichen)
    {
        int laengste = 0, aktuell = 0;

        foreach (var c in text)
        {
            aktuell = c == zeichen ? aktuell + 1 : 0;
            laengste = Math.Max(laengste, aktuell);
        }

        return laengste;
    }
}
