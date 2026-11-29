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
        // Briefe (M7.4): Brief-Modus mit dem Layout „Brief DIN 5008“; Absender, Empfänger und Betreff fragt „Neues Dokument“ ab.
        new("chapter-termination", TemplateKinds.Chapter, "md", "Kündigung.md", 1, () => Md("Kündigung",
            new ChapterFrontDto
            {
                Settings = new PdfSettingsDto { LetterMode = true },
                Letter = new LetterDto { Subject = "Kündigung: {{Eintrag.Titel}}" },
            },
        [
            new("anschreiben", "Anschreiben", 1, "Sehr geehrte Damen und Herren,\n\nhiermit kündige ich den Vertrag „{{Eintrag.Titel}}“ fristgerecht zum nächstmöglichen Termin.\n\n"
                + "Bitte bestätigen Sie mir die Kündigung und das Ende des Vertrags schriftlich. Eine erteilte Einzugsermächtigung widerrufe ich zum Vertragsende.\n\n"
                + "Mit freundlichen Grüßen\n\n\\\n\\\n{{Absender.Name}}"),
        ]))
        { DocumentKind = "cancellation", LayoutKey = Pdf.RenditionService.LetterLayoutKey },
        new("chapter-power-of-attorney", TemplateKinds.Chapter, "md", "Vollmacht.md", 1, () => Md("Vollmacht",
            new ChapterFrontDto { Settings = new PdfSettingsDto { Cover = false, TocDepth = 0, ChangeLog = false, Numbering = false, ChapterOnNewPage = false, RelatedDocuments = false } },
        [
            new("vollmacht", "Vollmacht", 1, "Ich, **{{Absender.Name}}**, wohnhaft {{Absender.Adresse}},\n\nbevollmächtige hiermit\n\n"
                + "**{{Empfänger.Name}}**, wohnhaft {{Empfänger.Adresse}},\n\nmich in der folgenden Angelegenheit zu vertreten: **{{Eintrag.Titel}}**.\n\n"
                + "Die Vollmacht umfasst alle Erklärungen und Handlungen, die dafür nötig sind. Sie gilt bis auf Widerruf."),
            new("unterschriften", "Unterschriften", 1, "Ort, Datum: ______________________________\n\n\n"
                + "Unterschrift Vollmachtgeber: ______________________________\n\n\n"
                + "Unterschrift Bevollmächtigte(r): ______________________________"),
        ]))
        { DocumentKind = "other", LayoutKey = Pdf.RenditionService.StandardLayoutKey },
    ];

    internal static byte[] Md(string title, ChapterFrontDto front, IReadOnlyList<ChapterDto> chapters) => Encoding.UTF8.GetBytes(ChapterMarkdown.Write(title, front, chapters));
}
