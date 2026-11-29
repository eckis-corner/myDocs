using System.Text;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Markdown;
using MyDocs.Shared.Templates;

namespace MyDocs.Server.Infrastructure.Templates;

/// <summary>Mitgelieferte Kapitelvorlagen (190): Gerüst mit Mustertext, den man überschreibt.</summary>
public static class BuiltInChapters
{
    public static IEnumerable<BuiltInTemplate> All =>
    [
        new("chapter-documentation", TemplateKinds.Chapter, "md", "Dokumentation.md", 1, () => Md("Dokumentation", new ChapterFrontDto(),
        [
            new("ueberblick", "Überblick", 1, "Worum es geht und für wen diese Dokumentation gedacht ist: für alle im Haushalt und für Handwerker, die zum ersten Mal kommen."),
            new("beteiligte", "Beteiligte", 1, "| Rolle | Name | Erreichbar |\n|---|---|---|\n| Ansprechpartner im Haushalt |  |  |\n| Handwerker / Firma |  |  |"),
            new("bestand", "Bestand", 1, "Was es gibt, wo es steht und seit wann: Geräte, Anlagen, Leitungen, Zähler."),
            new("bedienung", "Bedienung", 1, "1. Erster Schritt\n2. Zweiter Schritt\n3. Was zu tun ist, wenn etwas nicht klappt"),
            new("wartung", "Wartung und Termine", 1, "| Was | Wann | Wer |\n|---|---|---|\n|  |  |  |"),
            new("notfall", "Notfall", 1, "| Fall | Nummer |\n|---|---|\n|  |  |"),
            new("offene-punkte", "Offene Punkte", 1, "- "),
        ]))
        { DocumentKind = "other", LayoutKey = Pdf.RenditionService.StandardLayoutKey },
        new("chapter-protocol", TemplateKinds.Chapter, "md", "Protokoll.md", 1, () => Md("Protokoll",
            new ChapterFrontDto { Settings = new PdfSettingsDto { Cover = false, TocDepth = 0, ChapterOnNewPage = false, ChangeLog = false } },
        [
            new("rahmen", "Rahmen", 1, "**Datum:** {{Datum}}  \n**Ort:**  \n**Protokoll:** {{Autor}}"),
            new("teilnehmende", "Teilnehmende", 1, "- "),
            new("tagesordnung", "Tagesordnung", 1, "1. \n2. \n3. "),
            new("besprechung", "Besprechung", 1, "Was besprochen wurde, je Punkt der Tagesordnung."),
            new("beschluesse", "Beschlüsse und Aufgaben", 1, "| Nr. | Beschluss / Aufgabe | Wer | Bis |\n|---|---|---|---|\n| 1 |  |  |  |"),
            new("naechster-termin", "Nächster Termin", 1, string.Empty),
        ]))
        { DocumentKind = "other", LayoutKey = Pdf.RenditionService.StandardLayoutKey },
    ];

    internal static byte[] Md(string title, ChapterFrontDto front, IReadOnlyList<ChapterDto> chapters) => Encoding.UTF8.GetBytes(ChapterMarkdown.Write(title, front, chapters));
}
