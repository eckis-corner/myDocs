// Übernommen aus cleverDocs (QuACX) für die Kapiteldokumente von myDocs (194); Bezeichner wie dort.
#pragma warning disable CA1710, CA1859, CA1861, CA1305, CA1307, CA1309, CA1310, CA1822, CA1062, CA1002, CA2227, CA1716, CA1720, CA1711, CA1724, CA1034, CA1024, CA1805, CA1805, CA1850, CA1847, CA1866, CA1865, IDE0057
using System.Globalization;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace MyDocs.Shared.Markdown;

// Verweise, Textmarken und Felder im Kapiteltext (195, übernommen aus cleverDocs).
//
//   [[kapitel:vorbereitung]]          Verweis auf ein Kapitel dieses Dokuments
//   [[marke:grenzwerte|nummer]]       Verweis auf eine Textmarke, nur mit Kapitelnummer
//   [[dokument:<id>|Wartungsvertrag]] Verweis auf ein anderes Dokument mit dem Text, der erscheint
//   [[eintrag:<id>|Haftpflicht]]      Verweis auf einen Eintrag
//   {{marke:grenzwerte}}              Textmarke – ein unsichtbares Sprungziel
//   {{Eintrag.policyNumber}}          Platzhalter (201) – im PDF der Wert
//
// Die Vorsilbe sagt, was gemeint ist; wer den Quelltext liest, braucht keine Regel dazu. Was
// ein Verweis anzeigt, löst der VerweisKontext auf – der Text speichert nur das Ziel.

/// <summary>Worauf ein Verweis zeigt.</summary>
public enum VerweisArt
{
    Kapitel,
    Marke,
    Dokument,
    Eintrag
}

/// <summary>Was ein Verweis zeigt: Nummer und Titel, nur die Nummer oder nur den Titel.</summary>
public enum Darstellung
{
    Beides,
    Nummer,
    Titel
}

/// <summary><c>[[kapitel:ziel|nummer]]</c></summary>
public class VerweisInline : LeafInline
{
    public VerweisArt Art { get; init; }
    public string Ziel { get; init; } = string.Empty;
    public Darstellung Darstellung { get; init; }

    /// <summary>Bei Dokumenten und Einträgen: der Text, der erscheint (Titel beim Einfügen).</summary>
    public string? Text { get; init; }

    public static string Vorsilbe(VerweisArt art) => art switch
    {
        VerweisArt.Kapitel => "kapitel",
        VerweisArt.Marke => "marke",
        VerweisArt.Eintrag => "eintrag",
        _ => "dokument"
    };

    /// <summary>Dokumente und Einträge tragen ihren Text mit, Kapitel und Marken nur die Darstellung.</summary>
    public static bool HatText(VerweisArt art) => art is VerweisArt.Dokument or VerweisArt.Eintrag;

    /// <summary>Die Schreibweise im Markdown.</summary>
    public static string Markdown(VerweisArt art, string ziel, Darstellung darstellung, string? text = null) =>
        HatText(art)
            ? $"[[{Vorsilbe(art)}:{ziel}{(string.IsNullOrWhiteSpace(text) ? string.Empty : "|" + text.Replace("]", string.Empty, StringComparison.Ordinal).Replace("|", "/", StringComparison.Ordinal).Trim())}]]"
            : $"[[{Vorsilbe(art)}:{ziel}{darstellung switch
            {
                Darstellung.Nummer => "|nummer",
                Darstellung.Titel => "|titel",
                _ => ""
            }}]]";

    public override string ToString() => Markdown(Art, Ziel, Darstellung, Text);
}

/// <summary><c>{{Eintrag.policyNumber}}</c>: ein Platzhalter (201).</summary>
public class FeldInline : LeafInline
{
    public string Name { get; init; } = string.Empty;

    public override string ToString() => $"{{{{{Name}}}}}";
}

/// <summary><c>{{marke:grenzwerte}}</c> – ein Sprungziel an dieser Stelle.</summary>
public class MarkeInline : LeafInline
{
    public string Name { get; init; } = string.Empty;

    public override string ToString() => $"{{{{marke:{Name}}}}}";
}

/// <summary>
/// Erkennt <c>[[…]]</c>. Steht vor dem Verweis- und dem Fußnotenleser, die beide ebenfalls bei
/// „[“ ansetzen. Was nicht genau dieser Form folgt, lässt er ihnen.
/// </summary>
public class VerweisParser : InlineParser
{
    public VerweisParser()
    {
        OpeningCharacters = ['['];
    }

    public override bool Match(InlineProcessor processor, ref StringSlice slice)
    {
        if (slice.PeekChar(1) != '[')
        {
            return false;
        }

        if (Lesen(slice, "[[", "]]") is not var (inhalt, ende))
        {
            return false;
        }

        var doppelpunkt = inhalt.IndexOf(':');
        if (doppelpunkt <= 0)
        {
            return false;
        }

        VerweisArt? art = inhalt[..doppelpunkt] switch
        {
            "kapitel" => VerweisArt.Kapitel,
            "marke" => VerweisArt.Marke,
            "dokument" => VerweisArt.Dokument,
            "eintrag" => VerweisArt.Eintrag,
            _ => null
        };

        if (art is null)
        {
            return false;
        }

        var rest = inhalt[(doppelpunkt + 1)..];
        var darstellung = Darstellung.Beides;
        var strich = rest.IndexOf('|');
        string? text = null;

        if (strich >= 0 && VerweisInline.HatText(art.Value))
        {
            text = rest[(strich + 1)..].Trim();
            rest = rest[..strich];
        }
        else if (strich >= 0)
        {
            Darstellung? d = rest[(strich + 1)..].Trim() switch
            {
                "nummer" => Darstellung.Nummer,
                "titel" => Darstellung.Titel,
                _ => null
            };

            if (d is null)
            {
                return false;
            }

            darstellung = d.Value;
            rest = rest[..strich];
        }

        var ziel = rest.Trim();
        if (ziel.Length == 0)
        {
            return false;
        }

        processor.Inline = Setzen(processor, slice.Start, ende,
            new VerweisInline { Art = art.Value, Ziel = ziel, Darstellung = darstellung, Text = string.IsNullOrEmpty(text) ? null : text });

        slice.Start = ende + 1;
        return true;
    }

    /// <summary>
    /// Der Inhalt zwischen <paramref name="auf"/> und <paramref name="zu"/> auf derselben Zeile,
    /// und wo der Schluss endet – oder nichts, wenn es so nicht dasteht.
    /// </summary>
    internal static (string Inhalt, int Ende)? Lesen(StringSlice slice, string auf, string zu)
    {
        var text = slice.Text;
        var innen = slice.Start + auf.Length;
        if (innen > slice.End)
        {
            return null;
        }

        var schluss = text.IndexOf(zu, innen, slice.End - innen + 1, StringComparison.Ordinal);
        if (schluss < 0)
        {
            return null;
        }

        var inhalt = text[innen..schluss];
        if (inhalt.Contains('\n') || inhalt.Contains(auf[0]) || inhalt.Contains(zu[0]))
        {
            return null;
        }

        return (inhalt, schluss + zu.Length - 1);
    }

    internal static T Setzen<T>(InlineProcessor processor, int anfang, int ende, T inline) where T : Inline
    {
        inline.Span = new SourceSpan(processor.GetSourcePosition(anfang, out var zeile, out var spalte),
            processor.GetSourcePosition(ende));
        inline.Line = zeile;
        inline.Column = spalte;
        return inline;
    }
}

/// <summary>Erkennt <c>{{feld:…}}</c> und <c>{{marke:…}}</c>.</summary>
public class KlammerParser : InlineParser
{
    public KlammerParser()
    {
        OpeningCharacters = ['{'];
    }

    public override bool Match(InlineProcessor processor, ref StringSlice slice)
    {
        if (slice.PeekChar(1) != '{' || VerweisParser.Lesen(slice, "{{", "}}") is not var (inhalt, ende))
        {
            return false;
        }

        Inline? inline = inhalt switch
        {
            _ when inhalt.StartsWith("feld:", StringComparison.Ordinal) && inhalt.Length > 5 =>
                new FeldInline { Name = inhalt[5..].Trim() },
            _ when inhalt.StartsWith("marke:", StringComparison.Ordinal) && inhalt.Length > 6 =>
                new MarkeInline { Name = inhalt[6..].Trim() },
            _ when Felder.IstName(inhalt.Trim()) => new FeldInline { Name = inhalt.Trim() },
            _ => null
        };

        if (inline is null)
        {
            return false;
        }

        processor.Inline = VerweisParser.Setzen(processor, slice.Start, ende, inline);
        slice.Start = ende + 1;
        return true;
    }
}

/// <summary>Ein Feld: wie es heißt, wozu es gehört und was es bedeutet.</summary>
public sealed record FeldBeschreibung(string Name, string Gruppe, string Bedeutung);

/// <summary>Die Platzhalter, die ein Kapiteltext enthalten darf (201); dazu <c>Eintrag.&lt;Feldschlüssel&gt;</c>.</summary>
public static partial class Felder
{
    public const string Seitenzahl = "Seitenzahl";
    public const string Seitenanzahl = "Seitenanzahl";

    public static IReadOnlyList<FeldBeschreibung> Alle { get; } =
    [
        new("Titel", "Dokument", "Der Titel des Dokuments."),
        new("Untertitel", "Dokument", "Der Untertitel."),
        new("Datum", "Dokument", "Das Datum der Fassung."),
        new("Autor", "Dokument", "Wer die Fassung gespeichert hat."),
        new("Fassung", "Dokument", "Die Nummer der Fassung."),
        new("Dokumentnummer", "Dokument", "Die Nummer des Dokuments, etwa D-000123."),
        new("Betreff", "Brief", "Der Betreff."),
        new("Absender.Name", "Brief", "Name des Absenders."),
        new("Absender.Adresse", "Brief", "Anschrift des Absenders."),
        new("Empfänger.Name", "Brief", "Name des Empfängers."),
        new("Empfänger.Adresse", "Brief", "Anschrift des Empfängers."),
        new("Eintrag.Titel", "Eintrag", "Titel des ersten Eintrags, etwa der Versicherung."),
        new(Seitenzahl, "Ausgabe", "Die Nummer der Seite im PDF."),
        new(Seitenanzahl, "Ausgabe", "Wie viele Seiten das PDF hat."),
    ];

    /// <summary>Der heutige Name eines Felds; Kapiteltexte aus cleverDocs schreiben <c>feld:</c> davor.</summary>
    public static string Heutiger(string name) => name.StartsWith("feld:", StringComparison.Ordinal) ? name[5..] : name;

    public static bool Gibt(string name) =>
        Alle.Any(f => f.Name == Heutiger(name)) || MyDocs.Shared.Templates.PlaceholderNames.IsKnown(Heutiger(name));

    [System.Text.RegularExpressions.GeneratedRegex(@"^[\p{L}][\p{L}\p{N}_]*(\.[\p{L}\p{N}_]+)?$")]
    private static partial System.Text.RegularExpressions.Regex NamePattern();

    /// <summary>Sieht aus wie ein Platzhalter (<c>Titel</c>, <c>Eintrag.policyNumber</c>), auch wenn es ihn nicht gibt.</summary>
    public static bool IstName(string text) => NamePattern().IsMatch(text) && text != "Inhalt";
}

/// <summary>Wohin ein Verweis führt und was er anzeigt.</summary>
/// <param name="Sprungziel">Der Name des Sprungziels im PDF, oder <c>null</c> für ein anderes Dokument.</param>
/// <param name="Adresse">Eine Adresse in der Anwendung – nur bei Dokumenten.</param>
public sealed record VerweisZiel(string Text, string? Sprungziel, string? Adresse);

/// <summary>
/// Löst Verweise und Felder auf: welches Kapitel welche Nummer hat, in welchem Kapitel eine
/// Textmarke steht, wie ein Dokument heißt, was ein Feld zeigt.
/// <para>
/// Er gehört zu einer Fassung und einem Augenblick – im PDF zur Freigabe, in der Vorschau zum
/// Aufruf. Der Text selbst speichert nur das Ziel.
/// </para>
/// </summary>
public sealed class VerweisKontext
{
    /// <summary>Ein Kapitel: Kennung, abgeleitete Nummer, Titel.</summary>
    public sealed record Kapitel(string Kennung, string Nummer, string Titel, int Ebene);

    /// <summary>Ein anderes Dokument.</summary>
    public sealed record Dokument(Guid Id, string Nummer, string Titel, string Art = "");

    public IReadOnlyList<Kapitel> Gliederung { get; init; } = [];

    /// <summary>Textmarke → das Kapitel, in dem sie steht. Mehrfach vergebene Namen fehlen hier.</summary>
    public IReadOnlyDictionary<string, Kapitel> Marken { get; init; } = new Dictionary<string, Kapitel>();

    /// <summary>Namen von Textmarken, die in der Fassung mehr als einmal stehen.</summary>
    public IReadOnlySet<string> DoppelteMarken { get; init; } = new HashSet<string>();

    public IReadOnlyDictionary<string, Dokument> Dokumente { get; init; } = new Dictionary<string, Dokument>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Nummern von Dokumenten, die es gibt, die der Betrachter aber nicht sehen darf. Ein Verweis
    /// darauf zeigt nur die Nummer, die ohnehin im Text steht – nie den Titel. So bricht die Kopie
    /// eines Lesers nicht ab, und der Verfasser bekommt keine falsche Beanstandung.
    /// </summary>
    public IReadOnlySet<string> Verborgen { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Der Vermerk hinter der Nummer eines verborgenen Dokuments – „nicht einsehbar“ für einen
    /// Betrachter, „nicht öffentlich“ dort, wo ein öffentliches Dokument nach draußen geht.
    /// </summary>
    public string VerborgenVermerk { get; init; } = NichtEinsehbar;

    public const string NichtEinsehbar = "nicht einsehbar";

    public const string NichtOeffentlich = "nicht öffentlich";

    /// <summary>Was an Stelle eines Verweises auf ein verborgenes Dokument steht.</summary>
    public string VerborgenText(string nummer) => $"{nummer} ({VerborgenVermerk})";

    public IReadOnlyDictionary<string, string> Felder { get; init; } = new Dictionary<string, string>();

    public static readonly VerweisKontext Leer = new();

    public static string SprungzielKapitel(string kennung) => "kapitel:" + kennung;

    public static string SprungzielMarke(string name) => "marke:" + name;

    /// <summary>Wohin der Verweis führt – oder <c>null</c>, wenn es das Ziel nicht gibt.</summary>
    public VerweisZiel? Aufloesen(VerweisInline verweis)
    {
        switch (verweis.Art)
        {
            case VerweisArt.Kapitel when Gliederung.FirstOrDefault(k => k.Kennung == verweis.Ziel) is { } kapitel:
                return new VerweisZiel(KapitelText(kapitel, verweis.Darstellung), SprungzielKapitel(kapitel.Kennung), null);

            case VerweisArt.Marke when Marken.TryGetValue(verweis.Ziel, out var kapitel):
                return new VerweisZiel(KapitelText(kapitel, verweis.Darstellung), SprungzielMarke(verweis.Ziel), null);

            // Dokumente und Einträge: der mitgeschriebene Text (195); Rechte prüft die App beim Öffnen.
            case VerweisArt.Dokument:
                return new VerweisZiel(verweis.Text ?? (Dokumente.TryGetValue(verweis.Ziel, out var dokument) ? dokument.Titel : verweis.Ziel), null, null);

            case VerweisArt.Eintrag:
                return new VerweisZiel(verweis.Text ?? verweis.Ziel, null, $"object/{verweis.Ziel}");

            default:
                return null;
        }
    }

    private static string KapitelText(Kapitel kapitel, Darstellung darstellung) => darstellung switch
    {
        Darstellung.Nummer => $"Kapitel {kapitel.Nummer}",
        Darstellung.Titel => kapitel.Titel,
        _ => $"Kapitel {kapitel.Nummer} „{kapitel.Titel}“"
    };

    /// <summary>Was ein Feld zeigt – oder <c>null</c>, wenn es das Feld nicht gibt.</summary>
    public string? Wert(string feld) =>
        Felder.TryGetValue(MyDocs.Shared.Markdown.Felder.Heutiger(feld), out var wert) ? wert
        : feld is MyDocs.Shared.Markdown.Felder.Seitenzahl or MyDocs.Shared.Markdown.Felder.Seitenanzahl ? "#"
        : MyDocs.Shared.Markdown.Felder.Gibt(feld) ? "–"
        : null;

    /// <summary>
    /// Baut den Kontext aus den Kapiteln einer Fassung. Dokumente und Felder kommen von außen –
    /// sie brauchen die Datenbank.
    /// </summary>
    /// <param name="kapitel">Titel, Kennung, Ebene und Text, in der Reihenfolge der Fassung.</param>
    public static VerweisKontext Aus(IEnumerable<DocumentSectionView> kapitel,
        IReadOnlyDictionary<string, Dokument>? dokumente = null, IReadOnlyDictionary<string, string>? felder = null,
        IReadOnlySet<string>? verborgen = null, string verborgenVermerk = NichtEinsehbar)
    {
        var liste = kapitel.ToList();
        var nummern = SectionOutline.Numbers(liste.Select(k => k.Ebene).ToList());
        var gliederung = liste.Select((k, i) => new Kapitel(k.Kennung, nummern[i], k.Titel, k.Ebene)).ToList();

        var marken = new Dictionary<string, Kapitel>(StringComparer.Ordinal);
        var doppelt = new HashSet<string>(StringComparer.Ordinal);

        for (var i = 0; i < liste.Count; i++)
        {
            foreach (var name in MarkdownService.Marken(liste[i].Text))
            {
                if (!marken.TryAdd(name, gliederung[i]))
                {
                    doppelt.Add(name);
                }
            }
        }

        foreach (var name in doppelt)
        {
            marken.Remove(name);
        }

        return new VerweisKontext
        {
            Gliederung = gliederung,
            Marken = marken,
            DoppelteMarken = doppelt,
            Dokumente = dokumente ?? new Dictionary<string, Dokument>(StringComparer.OrdinalIgnoreCase),
            Felder = felder ?? new Dictionary<string, string>(),
            Verborgen = verborgen ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            VerborgenVermerk = verborgenVermerk
        };
    }
}

/// <summary>Was der Kontext von einem Kapitel braucht – unabhängig davon, ob es gespeichert ist.</summary>
public sealed record DocumentSectionView(string Titel, string Kennung, int Ebene, string Text);

// ---- Ausgabe als HTML -------------------------------------------------------------------------

/// <summary>
/// Verweise in der Vorschau: der aufgelöste Text, Dokumente als Verweis in die Anwendung. Ein
/// Sprung innerhalb der Seite fehlt bewusst – „#…“ löste in Blazor gegen die Basisadresse auf.
/// Für den Editor: ein Element mit Ziel und Darstellung, das er wieder zurückgeben kann.
/// </summary>
public class VerweisHtmlRenderer(bool fuerEditor = false) : HtmlObjectRenderer<VerweisInline>
{
    public const string ZielSchluessel = "cleverDocs.VerweisZiel";

    protected override void Write(HtmlRenderer renderer, VerweisInline obj)
    {
        var ziel = obj.GetData(ZielSchluessel) as VerweisZiel;

        if (!renderer.EnableHtmlForInline)
        {
            renderer.WriteEscape(ziel?.Text ?? obj.Ziel);
            return;
        }

        if (fuerEditor)
        {
            renderer.Write("<span data-verweis=\"").WriteEscape($"{VerweisInline.Vorsilbe(obj.Art)}:{obj.Ziel}")
                .Write("\" data-darstellung=\"").Write(obj.Darstellung.ToString().ToLowerInvariant()).Write("\">")
                .WriteEscape(ziel?.Text ?? obj.ToString()).Write("</span>");
            return;
        }

        if (ziel is null)
        {
            renderer.Write("<span class=\"verweis verweis-fehlt\">").WriteEscape(obj.ToString()).Write("</span>");
        }
        else if (ziel.Adresse is { } adresse)
        {
            renderer.Write("<a class=\"verweis\" href=\"").WriteEscapeUrl(adresse).Write("\">")
                .WriteEscape(ziel.Text).Write("</a>");
        }
        else
        {
            renderer.Write("<span class=\"verweis\">").WriteEscape(ziel.Text).Write("</span>");
        }
    }
}

public class FeldHtmlRenderer(bool fuerEditor = false) : HtmlObjectRenderer<FeldInline>
{
    public const string WertSchluessel = "cleverDocs.FeldWert";

    protected override void Write(HtmlRenderer renderer, FeldInline obj)
    {
        var wert = obj.GetData(WertSchluessel) as string;

        if (!renderer.EnableHtmlForInline)
        {
            renderer.WriteEscape(wert ?? obj.Name);
            return;
        }

        if (fuerEditor)
        {
            renderer.Write("<span data-feld=\"").WriteEscape(obj.Name).Write("\">")
                .WriteEscape(wert ?? obj.Name).Write("</span>");
            return;
        }

        renderer.Write(wert is null ? "<span class=\"feld verweis-fehlt\">" : "<span class=\"feld\">")
            .WriteEscape(wert ?? obj.ToString()).Write("</span>");
    }
}

public class MarkeHtmlRenderer(bool fuerEditor = false) : HtmlObjectRenderer<MarkeInline>
{
    protected override void Write(HtmlRenderer renderer, MarkeInline obj)
    {
        if (!renderer.EnableHtmlForInline)
        {
            return;
        }

        // In der Vorschau unsichtbar, nur beim Darüberfahren erkennbar; im Editor sichtbar,
        // damit man sie greifen und löschen kann.
        renderer.Write(fuerEditor ? "<span data-marke=\"" : "<span class=\"marke\" title=\"Textmarke ")
            .WriteEscape(obj.Name).Write("\"></span>");
    }
}

/// <summary>Die Zahl als Text für Datumsangaben in Feldern.</summary>
internal static class FeldFormat
{
    public static readonly CultureInfo Deutsch = CultureInfo.GetCultureInfo("de-DE");

    public static string Tag(DateTime zeitpunkt) => zeitpunkt.ToString("dd.MM.yyyy", Deutsch);

    public static string Tag(DateOnly? tag) => tag is { } t ? t.ToString("dd.MM.yyyy", Deutsch) : "–";
}

/// <summary>Was der Verweis-Dialog auswählen lässt.</summary>
public enum VerweisModus
{
    Kapitel,
    Marke,
    Dokument,
    Feld,
    MarkeSetzen
}
