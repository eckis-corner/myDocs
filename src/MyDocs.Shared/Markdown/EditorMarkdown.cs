// Übernommen aus cleverDocs (QuACX) für die Kapiteldokumente von myDocs (194); Bezeichner wie dort.
#pragma warning disable CA1710, CA1859, CA1861, CA1305, CA1307, CA1309, CA1310, CA1822, CA1062, CA1002, CA2227, CA1716, CA1720, CA1711, CA1724, CA1034, CA1024, CA1805, CA1805, CA1850, CA1847, CA1866, CA1865, IDE0057
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace MyDocs.Shared.Markdown;

/// <summary>
/// Schreibt aus der Dokumentstruktur des Kapitel-Editors (ProseMirror-JSON) das Markdown.
/// <para>
/// Der Editor kennt nur die Elemente, die es hier gibt; was trotzdem ankommt, ist ein Fehler im
/// Schema und lässt das Speichern scheitern, statt still zu verschwinden.
/// </para>
/// <para>
/// Das Ergebnis läuft anschließend durch den <see cref="MarkdownNormalizer"/>. Hier muss es also
/// nur richtig sein, nicht schön.
/// </para>
/// </summary>
public static class EditorMarkdown
{
    /// <summary>Etwas im JSON, das der Editor nicht liefern dürfte.</summary>
    public class UnbekanntesElement(string typ)
        : Exception($"Der Editor hat ein unbekanntes Element geliefert („{typ}“). Bitte im Markdown-Modus speichern.");

    public static string AusJson(string json)
    {
        using var dokument = JsonDocument.Parse(json);
        var schreiber = new Schreiber();

        var text = schreiber.Bloecke(Inhalt(dokument.RootElement), "\n\n");

        if (schreiber.Fussnoten.Count > 0)
        {
            var noten = schreiber.Fussnoten.Select((t, i) =>
                $"[^{(i + 1).ToString(CultureInfo.InvariantCulture)}]: {t.Replace('\n', ' ').Trim()}");
            text = text.Length == 0 ? string.Join("\n\n", noten) : text + "\n\n" + string.Join("\n\n", noten);
        }

        return MarkdownNormalizer.Normalize(text);
    }

    private static IEnumerable<JsonElement> Inhalt(JsonElement knoten) =>
        knoten.TryGetProperty("content", out var inhalt) && inhalt.ValueKind == JsonValueKind.Array
            ? inhalt.EnumerateArray()
            : [];

    private static string Typ(JsonElement knoten) =>
        knoten.TryGetProperty("type", out var typ) ? typ.GetString() ?? string.Empty : string.Empty;

    private static JsonElement? Attribut(JsonElement knoten, string name) =>
        knoten.TryGetProperty("attrs", out var attrs) && attrs.ValueKind == JsonValueKind.Object
        && attrs.TryGetProperty(name, out var wert) && wert.ValueKind != JsonValueKind.Null
            ? wert
            : null;

    private static string? Text(JsonElement knoten, string name) =>
        Attribut(knoten, name) is { } wert ? wert.ToString() : null;

    private static int Zahl(JsonElement knoten, string name, int vorgabe) =>
        Attribut(knoten, name) is { } wert && wert.ValueKind == JsonValueKind.Number && wert.TryGetInt32(out var z)
            ? z
            : int.TryParse(Text(knoten, name), out var t) ? t : vorgabe;

    private sealed class Schreiber
    {
        /// <summary>Die Texte der Fußnoten in der Reihenfolge ihrer Marken.</summary>
        public List<string> Fussnoten { get; } = [];

        public string Bloecke(IEnumerable<JsonElement> bloecke, string trenner) =>
            string.Join(trenner, bloecke.Select(Block).Where(b => b.Length > 0));

        private string Block(JsonElement knoten) => Typ(knoten) switch
        {
            "paragraph" => Inlines(knoten, inTabelle: false).Trim(),
            "bulletList" => Liste(knoten, geordnet: false),
            "orderedList" => Liste(knoten, geordnet: true),
            "blockquote" => Vorsetzen(Bloecke(Inhalt(knoten), "\n\n"), "> ", "> ", ">"),
            "codeBlock" => Codeblock(knoten),
            "table" => Tabelle(knoten),
            "abbildung" => Abbildung(knoten),
            var typ => throw new UnbekanntesElement(typ)
        };

        private static string Abbildung(JsonElement knoten)
        {
            if (!Guid.TryParse(Text(knoten, "datei"), out var datei))
            {
                throw new UnbekanntesElement("Abbildung ohne Datei");
            }

            var breite = Zahl(knoten, "breite", BildVerweis.VolleBreite);
            if (!BildVerweis.Breiten.Contains(breite))
            {
                breite = BildVerweis.VolleBreite;
            }

            return new BildVerweis(datei, breite).Markdown(Text(knoten, "beschriftung") ?? string.Empty);
        }

        private static string Vorsetzen(string text, string erste, string weitere, string leer = "")
        {
            var zeilen = text.Split('\n');
            return string.Join('\n', zeilen.Select((z, i) =>
                z.Length == 0 ? (i == 0 ? erste.TrimEnd() : leer) : (i == 0 ? erste : weitere) + z));
        }

        private string Liste(JsonElement knoten, bool geordnet)
        {
            var nummer = geordnet ? Zahl(knoten, "start", 1) : 1;
            var eintraege = Inhalt(knoten).ToList();

            // Eng, solange kein Eintrag mehr als einen Absatz hat – eine Unterliste zählt nicht.
            // Ausnahme: Eine nummerierte Unterliste, die nicht bei 1 beginnt, darf nach CommonMark
            // keinen Absatz unterbrechen und braucht die Leerzeile davor.
            var locker = eintraege.Any(e =>
                Inhalt(e).Count(b => Typ(b) is not ("bulletList" or "orderedList")) > 1
                || Inhalt(e).Any(b => Typ(b) == "orderedList" && Zahl(b, "start", 1) != 1));
            var trenner = locker ? "\n\n" : "\n";

            return string.Join(trenner, eintraege.Select(e =>
            {
                var marke = geordnet ? $"{(nummer++).ToString(CultureInfo.InvariantCulture)}. " : "- ";
                var inhalt = Bloecke(Inhalt(e), trenner);
                return Vorsetzen(inhalt, marke, new string(' ', marke.Length));
            }));
        }

        private static string Codeblock(JsonElement knoten)
        {
            var text = string.Concat(Inhalt(knoten).Select(t => t.TryGetProperty("text", out var x) ? x.GetString() : ""));
            var zaun = new string('`', Math.Max(3, MarkdownNormalizer.LaengsteFolge(text, '`') + 1));
            var sprache = Text(knoten, "language")?.Trim() ?? string.Empty;

            return $"{zaun}{sprache}\n{text.TrimEnd('\n')}\n{zaun}";
        }

        private string Tabelle(JsonElement knoten)
        {
            var zeilen = Inhalt(knoten).Select(z => Inhalt(z).ToList()).ToList();
            if (zeilen.Count == 0)
            {
                return string.Empty;
            }

            var spalten = zeilen.Max(z => z.Sum(c => Math.Max(1, Zahl(c, "colspan", 1))));

            string Zeile(List<JsonElement> zellen)
            {
                var texte = new List<string>();
                foreach (var zelle in zellen)
                {
                    // Mehrere Absätze in einer Zelle – Enter statt Umschalt+Enter – werden zu
                    // Zeilen: Absätze kennt eine Zelle im Markdown nicht, Umbrüche schon.
                    // Leere am Anfang und Ende sind kein gewollter Umbruch, leere dazwischen schon.
                    var absaetze = Inhalt(zelle).Select(a => Inlines(a, inTabelle: true).Trim())
                        .SkipWhile(a => a.Length == 0).Reverse().SkipWhile(a => a.Length == 0).Reverse();
                    texte.Add(string.Join(ZellenUmbruchInline.Markdown, absaetze));

                    // Verbundene Zellen kennt Markdown nicht – der Rest der Breite bleibt leer.
                    for (var i = 1; i < Zahl(zelle, "colspan", 1); i++)
                    {
                        texte.Add(string.Empty);
                    }
                }

                while (texte.Count < spalten)
                {
                    texte.Add(string.Empty);
                }

                return "| " + string.Join(" | ", texte) + " |";
            }

            // Die Ausrichtung gilt je Spalte; maßgeblich ist die Kopfzeile.
            var trennzeile = new StringBuilder("|");
            var kopf = zeilen[0];
            for (var i = 0; i < spalten; i++)
            {
                var align = i < kopf.Count ? Text(kopf[i], "align") : null;
                trennzeile.Append(align switch
                {
                    "left" => ":---|",
                    "center" => ":---:|",
                    "right" => "---:|",
                    _ => "---|"
                });
            }

            return string.Join('\n', new[] { Zeile(zeilen[0]), trennzeile.ToString() }
                .Concat(zeilen.Skip(1).Select(Zeile)));
        }

        // ---- Inline ------------------------------------------------------------------------

        /// <summary>Die Rangfolge der Auszeichnungen von außen nach innen.</summary>
        private static readonly string[] Rang = ["link", "bold", "italic", "strike", "highlight", "code", "taste"];

        private sealed record Stueck(string Text, string[] Marken, string? Verweis, JsonElement? Knoten);

        private string Inlines(JsonElement absatz, bool inTabelle)
        {
            var stuecke = new List<Stueck>();

            foreach (var knoten in Inhalt(absatz))
            {
                switch (Typ(knoten))
                {
                    case "text":
                        var (marken, verweis) = Marken(knoten);
                        var text = knoten.GetProperty("text").GetString() ?? string.Empty;
                        Aufteilen(stuecke, text, marken, verweis);
                        break;

                    case "hardBreak":
                    case "fussnote":
                        stuecke.Add(new Stueck(string.Empty, [], null, knoten));
                        break;

                    // Verweise, Felder und Marken können mitten in einer Auszeichnung stehen.
                    case "verweis":
                    case "feld":
                    case "marke":
                        var (eigene, eigenerVerweis) = Marken(knoten);
                        stuecke.Add(new Stueck(string.Empty, eigene, eigenerVerweis, knoten));
                        break;

                    case var typ:
                        throw new UnbekanntesElement(typ);
                }
            }

            // Leerraum, den Aufteilen aus fett oder kursiv herausgenommen hat, gehört wieder hinein,
            // wenn die Auszeichnung auf beiden Seiten weiterläuft – sonst zerfiele
            // „**fett *kursiv* weiter**“ in drei Stücke.
            for (var i = 1; i < stuecke.Count - 1; i++)
            {
                if (stuecke[i].Knoten is null && string.IsNullOrWhiteSpace(stuecke[i].Text))
                {
                    var beide = new[] { "bold", "italic", "strike", "highlight" }
                        .Where(m => stuecke[i - 1].Marken.Contains(m) && stuecke[i + 1].Marken.Contains(m)
                                    && !stuecke[i].Marken.Contains(m));
                    var marken = stuecke[i].Marken.Concat(beide).OrderBy(m => Array.IndexOf(Rang, m)).ToArray();
                    stuecke[i] = stuecke[i] with { Marken = marken };
                }
            }

            var aus = new StringBuilder();
            var offen = new List<(string Marke, string? Verweis)>();

            void Schliessen(int ab)
            {
                for (var i = offen.Count - 1; i >= ab; i--)
                {
                    aus.Append(offen[i].Marke switch
                    {
                        "link" => $"]({MarkdownNormalizer.Adresse(offen[i].Verweis, null)})",
                        "bold" => "**",
                        "italic" => "*",
                        "strike" => "~~",
                        "highlight" => "==",
                        _ => string.Empty
                    });
                    offen.RemoveAt(i);
                }
            }

            foreach (var stueck in stuecke)
            {
                // Was nicht mehr gilt, schließen – und alles, was innerhalb davon geöffnet wurde.
                var gleich = 0;
                while (gleich < offen.Count && stueck.Marken.Contains(offen[gleich].Marke)
                       && (offen[gleich].Marke != "link" || offen[gleich].Verweis == stueck.Verweis))
                {
                    gleich++;
                }

                Schliessen(gleich);

                // Ein Umbruch und eine Fußnote schließen alle Auszeichnungen.
                if (stueck.Knoten is { } umbruch && Typ(umbruch) is "hardBreak" or "fussnote")
                {
                    Schliessen(0);
                    aus.Append(Typ(umbruch) == "hardBreak" ? inTabelle ? ZellenUmbruchInline.Markdown : "\\\n" : Fussnote(umbruch));
                    continue;
                }

                foreach (var marke in stueck.Marken.Where(m => m is "link" or "bold" or "italic" or "strike" or "highlight")
                             .Where(m => offen.All(o => o.Marke != m)))
                {
                    aus.Append(marke switch { "link" => "[", "bold" => "**", "strike" => "~~", "highlight" => "==", _ => "*" });
                    offen.Add((marke, stueck.Verweis));
                }

                var inVerweis = offen.Any(o => o.Marke == "link");

                if (stueck.Knoten is { } k)
                {
                    aus.Append(Typ(k) switch
                    {
                        "verweis" => Verweis(k),
                        "feld" => $"{{{{{Text(k, "name")}}}}}",
                        _ => $"{{{{marke:{Text(k, "name")}}}}}"
                    });
                }
                else if (stueck.Marken.Contains("code"))
                {
                    aus.Append(MarkdownNormalizer.Code(stueck.Text));
                }
                else if (stueck.Marken.Contains("taste") && stueck.Text.Trim() is { Length: > 0 } tasten
                         && !tasten.Contains("++"))
                {
                    aus.Append("++").Append(tasten).Append("++");
                }
                else
                {
                    var amAnfang = aus.Length == 0 || aus[^1] == '\n';
                    aus.Append(MarkdownNormalizer.Text(stueck.Text, inTabelle, amAnfang, inVerweis, amEnde: false));
                }
            }

            Schliessen(0);
            return aus.ToString();
        }

        private static string Verweis(JsonElement knoten)
        {
            var ziel = Text(knoten, "ziel") ?? string.Empty;
            var art = Text(knoten, "art") switch
            {
                "kapitel" => VerweisArt.Kapitel,
                "marke" => VerweisArt.Marke,
                "dokument" => VerweisArt.Dokument,
                "eintrag" => VerweisArt.Eintrag,
                var a => throw new UnbekanntesElement($"Verweis „{a}“")
            };
            var darstellung = Text(knoten, "darstellung") switch
            {
                "nummer" => Darstellung.Nummer,
                "titel" => Darstellung.Titel,
                _ => Darstellung.Beides
            };

            // Dokumente und Einträge behalten den Text, der im Editor steht; bei Kapiteln ist er berechnet.
            return VerweisInline.Markdown(art, ziel, darstellung, VerweisInline.HatText(art) ? Text(knoten, "text") : null);
        }

        private string Fussnote(JsonElement knoten)
        {
            Fussnoten.Add(Text(knoten, "text") ?? string.Empty);
            return $"[^{Fussnoten.Count.ToString(CultureInfo.InvariantCulture)}]";
        }

        private static (string[] Marken, string? Verweis) Marken(JsonElement knoten)
        {
            if (!knoten.TryGetProperty("marks", out var marken) || marken.ValueKind != JsonValueKind.Array)
            {
                return ([], null);
            }

            string? verweis = null;
            var liste = new List<string>();

            foreach (var marke in marken.EnumerateArray())
            {
                var typ = Typ(marke);
                if (!Rang.Contains(typ))
                {
                    throw new UnbekanntesElement(typ);
                }

                liste.Add(typ);
                if (typ == "link")
                {
                    verweis = Text(marke, "href");
                }
            }

            return (liste.OrderBy(m => Array.IndexOf(Rang, m)).ToArray(), verweis);
        }

        /// <summary>
        /// Leerraum am Rand von fett oder kursiv gehört nach außen: „** fett**“ wäre kein Fett.
        /// </summary>
        private static void Aufteilen(List<Stueck> stuecke, string text, string[] marken, string? verweis)
        {
            if (!marken.Any(m => m is "bold" or "italic" or "strike" or "highlight") || marken.Any(m => m is "code" or "taste"))
            {
                stuecke.Add(new Stueck(text, marken, verweis, null));
                return;
            }

            var kern = text.Trim();
            var aussen = marken.Where(m => m is not ("bold" or "italic" or "strike" or "highlight")).ToArray();
            var vorne = text[..(text.Length - text.TrimStart().Length)];
            var hinten = text[text.TrimEnd().Length..];

            if (kern.Length == 0)
            {
                stuecke.Add(new Stueck(text, aussen, verweis, null));
                return;
            }

            if (vorne.Length > 0) stuecke.Add(new Stueck(vorne, aussen, verweis, null));
            stuecke.Add(new Stueck(kern, marken, verweis, null));
            if (hinten.Length > 0) stuecke.Add(new Stueck(hinten, aussen, verweis, null));
        }
    }
}
