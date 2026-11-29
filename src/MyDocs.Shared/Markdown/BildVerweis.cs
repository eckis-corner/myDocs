// Übernommen aus cleverDocs (QuACX) für die Kapiteldokumente von myDocs (194); Bezeichner wie dort.
#pragma warning disable CA1710, CA1859, CA1861, CA1305, CA1307, CA1309, CA1310, CA1822, CA1062, CA1002, CA2227, CA1716, CA1720, CA1711, CA1724, CA1034, CA1024, CA1805, CA1805, CA1850, CA1847, CA1866, CA1865, IDE0057
using System.Globalization;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace MyDocs.Shared.Markdown;

/// <summary>
/// Ein Bild im Kapiteltext: <c>![Beschriftung](anlage:{FileId}?breite=50)</c>.
/// <para>
/// <b>Verwiesen wird auf die Datei, nicht auf die Anlage.</b> Beim Anlegen einer neuen Fassung
/// werden die Anlagen mit neuer Kennung kopiert, die Datei aber bleibt dieselbe – so passen die
/// Verweise in den kopierten Kapiteln weiter, ohne dass jemand den Text anfassen muss. Und weil
/// eine abgelegte Datei unter ihrem SHA-256 liegt und sich nicht austauschen lässt, deckt der
/// Fingerabdruck des Textes auch das Bild ab.
/// </para>
/// <para>
/// Die Breite steht in der Adresse und nicht als <c>{width=50%}</c> dahinter: Die Schreibweise
/// mit geschweiften Klammern bräuchte Markdigs GenericAttributes, und die ließen beliebige
/// HTML-Attribute – <c>onclick</c> eingeschlossen – in die Vorschau.
/// </para>
/// </summary>
public readonly record struct BildVerweis(Guid FileId, int Breite)
{
    public const string Schema = "anlage:";

    /// <summary>Die wählbaren Breiten in Prozent des Satzspiegels.</summary>
    public static readonly int[] Breiten = [25, 50, 100];

    public const int VolleBreite = 100;

    /// <summary>Die Adresse, wie sie im Markdown steht. Volle Breite lässt den Zusatz weg.</summary>
    public string Adresse => Breite == VolleBreite
        ? $"{Schema}{FileId}"
        : $"{Schema}{FileId}?breite={Breite.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>
    /// Liest eine Bildadresse. Alles, was nicht genau dieser Form folgt – fremde Server,
    /// relative Pfade, eine Breite außer der Reihe –, ist kein Bildverweis.
    /// </summary>
    public static bool TryParse(string? url, out BildVerweis verweis)
    {
        verweis = default;

        if (url is null || !url.StartsWith(Schema, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var rest = url[Schema.Length..];
        var breite = VolleBreite;
        var frage = rest.IndexOf('?');

        if (frage >= 0)
        {
            var zusatz = rest[(frage + 1)..];
            rest = rest[..frage];

            if (!zusatz.StartsWith("breite=", StringComparison.OrdinalIgnoreCase)
                || !int.TryParse(zusatz["breite=".Length..], NumberStyles.None, CultureInfo.InvariantCulture, out breite)
                || !Breiten.Contains(breite))
            {
                return false;
            }
        }

        if (!Guid.TryParse(rest, out var fileId))
        {
            return false;
        }

        verweis = new BildVerweis(fileId, breite);
        return true;
    }

    /// <summary>
    /// Das Bild, wenn der Absatz eine Abbildung ist: genau ein Bild und sonst nichts. Ein Bild
    /// mitten im Satz ist keine Abbildung – es hätte weder Platz für die Unterschrift noch eine
    /// Breite, auf die sich „50 %“ beziehen könnte.
    /// </summary>
    public static LinkInline? Abbildung(ParagraphBlock absatz)
    {
        if (absatz.Inline is null || absatz.Parent is TableCell)
        {
            return null;
        }

        LinkInline? bild = null;

        foreach (var inline in absatz.Inline)
        {
            switch (inline)
            {
                case LinkInline { IsImage: true } link when bild is null:
                    bild = link;
                    break;

                case LiteralInline literal when literal.Content.IsEmptyOrWhitespace():
                case LineBreakInline:
                    break;

                default:
                    return null;
            }
        }

        return bild;
    }

    /// <summary>
    /// Das Markdown für ein Bild: <c>![Beschriftung](anlage:…)</c>. Eckige Klammern und
    /// Rückstriche in der Beschriftung werden maskiert – sonst endete sie vorzeitig.
    /// </summary>
    public string Markdown(string beschriftung)
    {
        var text = (beschriftung ?? string.Empty).Trim()
            .Replace("\\", "\\\\")
            .Replace("[", "\\[")
            .Replace("]", "\\]")
            .Replace("\r", " ")
            .Replace("\n", " ");

        return $"![{text}]({Adresse})";
    }

    /// <summary>Die Beschriftung eines Bildes – der Alternativtext, ohne Auszeichnung.</summary>
    public static string Beschriftung(LinkInline bild) =>
        string.Concat(bild.Descendants<LiteralInline>().Select(l => l.Content.ToString())).Trim();
}
