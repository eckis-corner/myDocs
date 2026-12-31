using System.Globalization;
using MyDocs.Shared;

namespace MyDocs.UI.Help;

/// <summary>Eine Schreibweise im Kapiteltext: wie sie heißt, wie man sie tippt und was man dazu wissen muss.</summary>
/// <param name="Rendered">Falsch, wenn die Hilfe das Ergebnis nicht zeigen kann, etwa bei Bildern des Dokuments.</param>
public sealed record MarkdownSample(string Name, string Markdown, string? Hint = null, bool Rendered = true);

/// <summary>Eine Gruppe von Schreibweisen.</summary>
public sealed record MarkdownSampleGroup(string Title, MarkdownSample[] Samples);

/// <summary>
/// Alles, was ein Kapiteltext kann (313), in beiden Sprachen gleich gegliedert. Das Ergebnis daneben erzeugt derselbe
/// <c>MarkdownService</c> wie die Vorschau; ein Test prüft, dass jedes Beispiel zugelassen ist. Wer dem Editor eine
/// Schreibweise beibringt, ergänzt sie hier.
/// </summary>
public static class MarkdownSamples
{
    public static MarkdownSampleGroup[] Current => For(CultureInfo.CurrentUICulture.Name);

    public static MarkdownSampleGroup[] For(string? culture) => SupportedCultures.Resolve(culture) == "en" ? English : German;

    private static readonly MarkdownSampleGroup[] German =
    [
        new("Text", [
            new("Fett", "**wichtig**", "Tasten: Strg+B"),
            new("Kursiv", "*betont*", "Tasten: Strg+I"),
            new("Fett und kursiv", "***beides***"),
            new("Durchgestrichen", "~~gilt nicht mehr~~"),
            new("Textmarker", "==hervorgehoben=="),
            new("Code im Text", "Die Datei `config.yml` öffnen."),
            new("Taste", "++Strg+C++ kopiert."),
            new("Absatz", "Erster Absatz.\n\nZweiter Absatz.", "Eine leere Zeile trennt Absätze."),
            new("Neue Zeile ohne neuen Absatz", "Musterstraße 1\\\n12345 Musterstadt", "Ein \\ am Zeilenende; im Editor Umschalt+Eingabe."),
            new("Sonderzeichen wörtlich", "\\*kein Kursiv\\*", "Ein \\ davor nimmt dem Zeichen seine Bedeutung."),
        ]),
        new("Listen und Blöcke", [
            new("Aufzählung", "- Reisepass\n- Geburtsurkunde\n  - Original\n  - Kopie", "Zwei Leerzeichen rücken eine Ebene ein."),
            new("Nummerierte Liste", "1. Antrag ausfüllen\n2. Unterschreiben\n3. Abschicken"),
            new("Zitat", "> So steht es im Vertrag."),
            new("Codeblock", "```\ndocker compose up -d\n```", "Drei Backticks davor und danach. Leerzeichen und Umbrüche bleiben, wie sie sind."),
        ]),
        new("Tabellen", [
            new("Tabelle", "| Posten | Betrag |\n|---|---|\n| Miete | 800 € |\n| Strom | 95 € |", "Die erste Zeile ist der Kopf, darunter die Trennzeile."),
            new("Spalten ausrichten", "| links | Mitte | rechts |\n|:---|:---:|---:|\n| a | b | 1,00 |", "Der Doppelpunkt in der Trennzeile bestimmt die Seite."),
            new("Neue Zeile in einer Zelle", "| Anschrift |\n|---|\n| Musterstraße 1<br>12345 Musterstadt |"),
        ]),
        new("Links, Bilder und Fußnoten", [
            new("Link", "[Zur Webseite](https://example.org)", "Erlaubt sind http, https und mailto."),
            new("Adresse als Link", "<https://example.org>"),
            new("Bild", "![Zählerstand im Keller](anlage:…?breite=50)", "Am einfachsten mit **Bild einfügen**; myDocs trägt die Adresse ein. Breite 25, 50 oder 100 Prozent. Die Beschriftung wird zur Unterschrift „Abbildung 1: …“.", Rendered: false),
            new("Fußnote", "Die Frist beträgt drei Monate.[^1]\n\n[^1]: § 5 der Bedingungen.", "Der Text der Fußnote steht am Ende des Kapitels, im PDF unten auf der Seite."),
        ]),
        new("Verweise", [
            new("Kapitel mit Nummer und Titel", "Siehe [[kapitel:kuendigung]].", "Die Kennung trägt **Verweis und Platzhalter** ein. Nummer und Titel stimmen auch nach dem Umstellen."),
            new("Kapitel nur mit Nummer oder Titel", "Siehe Kapitel [[kapitel:kuendigung|nummer]], [[kapitel:kuendigung|titel]]."),
            new("Textmarke setzen", "{{marke:frist}}Die Frist endet am Monatsende.", "Der Name besteht aus Kleinbuchstaben, Ziffern und Bindestrich. Im Text ist die Marke unsichtbar."),
            new("Auf eine Textmarke verweisen", "Siehe [[marke:frist]].", "Zeigt das Kapitel, in dem die Marke steht; auch hier gehen |nummer und |titel."),
            new("Anderes Dokument", "Siehe [[dokument:D-000123|Hausrat-Police]].", "Das Dokument steht dann im PDF auch unter „Mitgeltende Dokumente“."),
            new("Eintrag", "Gehört zu [[eintrag:00000000-0000-0000-0000-000000000000|Hausratversicherung]].", "Am einfachsten über **Verweis und Platzhalter** wählen."),
        ]),
        new("Platzhalter", [
            new("Angaben zum Dokument", "{{Titel}} · {{Untertitel}} · {{Datum}} · {{Autor}} · {{Fassung}} · {{Dokumentnummer}}", "Im PDF steht dort der aktuelle Wert."),
            new("Angaben zum Eintrag", "{{Eintrag.Titel}} · {{Eintrag.policyNumber}}", "Nach **Eintrag.** folgt der Name eines Felds; die Auswahl im Editor nennt die passenden."),
            new("Angaben zum Brief", "{{Absender.Name}} · {{Absender.Adresse}} · {{Empfänger.Name}} · {{Empfänger.Adresse}} · {{Betreff}}"),
            new("Seitenzahl", "Seite {{Seitenzahl}} von {{Seitenanzahl}}"),
        ]),
    ];

    private static readonly MarkdownSampleGroup[] English =
    [
        new("Text", [
            new("Bold", "**important**", "Keys: Ctrl+B"),
            new("Italic", "*emphasised*", "Keys: Ctrl+I"),
            new("Bold and italic", "***both***"),
            new("Strikethrough", "~~no longer valid~~"),
            new("Highlight", "==highlighted=="),
            new("Code in text", "Open the file `config.yml`."),
            new("Key", "++Ctrl+C++ copies."),
            new("Paragraph", "First paragraph.\n\nSecond paragraph.", "An empty line separates paragraphs."),
            new("New line without a new paragraph", "1 Sample Street\\\nSampletown", "A \\ at the end of the line; in the editor Shift+Enter."),
            new("Special characters as they are", "\\*not italic\\*", "A \\ in front takes away the character's meaning."),
        ]),
        new("Lists and blocks", [
            new("Bullet list", "- Passport\n- Birth certificate\n  - Original\n  - Copy", "Two spaces indent by one level."),
            new("Numbered list", "1. Fill in the form\n2. Sign it\n3. Send it"),
            new("Quote", "> This is what the contract says."),
            new("Code block", "```\ndocker compose up -d\n```", "Three backticks before and after. Spaces and line breaks stay as they are."),
        ]),
        new("Tables", [
            new("Table", "| Item | Amount |\n|---|---|\n| Rent | €800 |\n| Power | €95 |", "The first row is the header, followed by the separator row."),
            new("Aligning columns", "| left | centre | right |\n|:---|:---:|---:|\n| a | b | 1.00 |", "The colon in the separator row decides the side."),
            new("New line in a cell", "| Address |\n|---|\n| 1 Sample Street<br>Sampletown |"),
        ]),
        new("Links, images and footnotes", [
            new("Link", "[To the website](https://example.org)", "http, https and mailto are allowed."),
            new("Address as a link", "<https://example.org>"),
            new("Image", "![Meter reading in the basement](anlage:…?breite=50)", "Easiest with **Insert image**; myDocs fills in the address. Width 25, 50 or 100 per cent. The caption becomes \"Abbildung 1: …\" below the image.", Rendered: false),
            new("Footnote", "The notice period is three months.[^1]\n\n[^1]: Section 5 of the terms.", "The text of the footnote goes at the end of the chapter; in the PDF it is at the bottom of the page."),
        ]),
        new("References", [
            new("Chapter with number and title", "See [[kapitel:kuendigung]].", "**Reference and placeholder** fills in the key. Number and title stay right even after reordering."),
            new("Chapter with only number or title", "See chapter [[kapitel:kuendigung|nummer]], [[kapitel:kuendigung|titel]]."),
            new("Setting a bookmark", "{{marke:frist}}The period ends at the end of the month.", "The name consists of lower-case letters, digits and hyphens. The bookmark is invisible in the text."),
            new("Referring to a bookmark", "See [[marke:frist]].", "Shows the chapter that holds the bookmark; |nummer and |titel work here too."),
            new("Another document", "See [[dokument:D-000123|Home contents policy]].", "The document then also appears under the related documents in the PDF."),
            new("Entry", "Belongs to [[eintrag:00000000-0000-0000-0000-000000000000|Home contents insurance]].", "Easiest to choose with **Reference and placeholder**."),
        ]),
        new("Placeholders", [
            new("Details of the document", "{{Titel}} · {{Untertitel}} · {{Datum}} · {{Autor}} · {{Fassung}} · {{Dokumentnummer}}", "The PDF shows the current value there."),
            new("Details of the entry", "{{Eintrag.Titel}} · {{Eintrag.policyNumber}}", "After **Eintrag.** comes the name of a field; the selection in the editor lists the right ones."),
            new("Details of the letter", "{{Absender.Name}} · {{Absender.Adresse}} · {{Empfänger.Name}} · {{Empfänger.Adresse}} · {{Betreff}}"),
            new("Page number", "Page {{Seitenzahl}} of {{Seitenanzahl}}"),
        ]),
    ];
}
