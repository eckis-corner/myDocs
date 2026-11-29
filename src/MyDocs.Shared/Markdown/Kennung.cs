// Übernommen aus cleverDocs (QuACX) für die Kapiteldokumente von myDocs (194); Bezeichner wie dort.
#pragma warning disable CA1710, CA1859, CA1861, CA1305, CA1307, CA1309, CA1310, CA1822, CA1062, CA1002, CA2227, CA1716, CA1720, CA1711, CA1724, CA1034, CA1024, CA1805, CA1805, CA1850, CA1847, CA1866, CA1865, IDE0057
using System.Text;

namespace MyDocs.Shared.Markdown;

/// <summary>
/// Kennungen für Kapitel und Textmarken: kleingeschrieben, Buchstaben, Ziffern und Bindestrich,
/// etwa <c>vorbereitung-der-anlage</c>. Sie stehen im Markdown als Ziel eines Verweises und
/// sollen dort lesbar sein – deshalb aus dem Titel gebildet und nicht zufällig.
/// </summary>
public static class Kennung
{
    public const int MaxLaenge = 60;

    /// <summary>Ob <paramref name="text"/> als Kennung taugt.</summary>
    public static bool IstGueltig(string? text) =>
        !string.IsNullOrEmpty(text) && text.Length <= MaxLaenge
        && text.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-')
        && text[0] != '-' && text[^1] != '-';

    /// <summary>Macht aus einem Titel eine Kennung: „Prüfung & Freigabe“ → <c>pruefung-freigabe</c>.</summary>
    public static string AusTitel(string? titel)
    {
        var aus = new StringBuilder();
        var strich = false;

        foreach (var zeichen in (titel ?? string.Empty).ToLowerInvariant())
        {
            var ersatz = zeichen switch
            {
                'ä' => "ae", 'ö' => "oe", 'ü' => "ue", 'ß' => "ss",
                >= 'a' and <= 'z' or >= '0' and <= '9' => zeichen.ToString(),
                _ => null
            };

            if (ersatz is null)
            {
                strich = aus.Length > 0;
                continue;
            }

            if (strich)
            {
                aus.Append('-');
                strich = false;
            }

            aus.Append(ersatz);
        }

        var kennung = aus.Length == 0 ? "kapitel" : aus.ToString();
        return kennung.Length <= MaxLaenge - 4 ? kennung : kennung[..(MaxLaenge - 4)].TrimEnd('-');
    }

    /// <summary>
    /// Eine Kennung aus dem Titel, die unter <paramref name="vergeben"/> noch frei ist – sonst
    /// mit angehängter Zahl: <c>ablauf</c>, <c>ablauf-2</c>, <c>ablauf-3</c>.
    /// </summary>
    public static string Frei(string? titel, ICollection<string> vergeben)
    {
        var basis = AusTitel(titel);
        var kennung = basis;

        for (var i = 2; vergeben.Contains(kennung); i++)
        {
            kennung = $"{basis}-{i}";
        }

        return kennung;
    }
}
