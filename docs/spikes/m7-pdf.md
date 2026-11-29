# Spike M7.0: PDF aus Markdown mit einer Word-Vorlage

Stand: 29.11.2026. Frage aus [Entscheidung 197](../entscheidungen.md): Liefert eine **Word-Vorlage zur Laufzeit** Design und Branding für das PDF, oder muss das Design wie in cleverDocs fest im Code stehen?

**Ergebnis: Der Weg ist bestätigt.** Kapitel per OpenXML in eine beliebige .dotx schreiben, dann mit LibreOffice im Worker in PDF umwandeln. Das funktioniert dynamisch und ohne Anpassung an die Vorlage, auch mit einer echten, in Word gebauten Markenvorlage. Der Rückfall auf QuestPDF ist nicht nötig. Eine Bedingung gibt es: Das Inhaltsverzeichnis füllt sich nur über UNO, also braucht der Worker `python3-uno`.

Code: [`tools/spikes/m7-pdf`](../../tools/spikes/m7-pdf) (Wegwerf-Prototyp, nicht in der Solution). `run.sh <ordner> [QuACX.dotx]` baut alle Fälle und wandelt sie im Worker-Container um.

## Prüfmaterial

| Vorlage | Herkunft | Besonderheit |
| --- | --- | --- |
| QuACX.dotx | echt, mit Word gebaut, deutsch | IDs `berschrift1` …, Logos in Kopfzeilen, eigene erste Seite, Felder `PAGE`, `NUMPAGES`, `SAVEDATE`, `FILENAME`, Nummerierung der Überschriften über eine Liste, Titillium Web **nicht** eingebettet, kein `{{Inhalt}}` |
| myDocs Standard (en) | im Spike aus XML | IDs `Heading1` …, Deckblatt mit Platzhaltern vor `{{Inhalt}}`, `{{Titel}}` in der Kopfzeile absichtlich auf zwei Läufe verteilt, gebänderter Tabellenstil |
| Brief DIN 5008 | im Spike aus XML | Form B: Anschriftfeld und Informationsblock als Rahmen (`framePr`), Falz- und Lochmarken in der Kopfzeile der ersten Seite |

Inhalt: eine Haus-Dokumentation mit drei Gliederungsebenen, Tabellen mit Ausrichtung, verschachtelten Listen, Bild mit Beschriftung, Fußnoten, Zitat, Code, Textmarker, Tasten, Links auf Kapitel, Dokumente und URLs sowie einem leeren Kapitel; dazu ein Kündigungsbrief im Brief-Modus. Umgewandelt im Image `mydocs-worker:dev` (Ubuntu 24.04, LibreOffice 24.2.7) mit den Grenzen aus `docker-compose.yml`: nur lesbares Dateisystem, tmpfs 768 MB, 1,5 GB Speicher, kein Netz.

## Ergebnis je Prüfpunkt

| Prüfpunkt (M7.0) | Ergebnis |
| --- | --- |
| Formatvorlagen über die internen Namen | ✅ `heading 1`, `toc 1`, `caption`, `Grid Table 4 Accent 5` … werden in der deutschen und der englischen Vorlage gefunden. Was fehlt, ergänzt myDocs; bei QuACX waren das `caption`, `footnote text`, `footnote reference` und der Code-Stil. |
| Deckblatt vor `{{Inhalt}}`, Kopf- und Fußzeilen | ✅ Die Kopf- und Fußzeilen der Vorlage bleiben, ebenso die eigene erste Seite, Logos, Punkteband und Randvermerk. Platzhalter werden auch über mehrere Läufe ersetzt. Ohne `{{Inhalt}}` setzt myDocs ein einfaches Deckblatt mit den Formatvorlagen `Title`/`Subtitle` der Vorlage. |
| Inhaltsverzeichnis mit Seitenzahlen ohne Oberfläche | ✅ **nur über UNO** (`DocumentIndexes.update()`). `soffice --convert-to pdf` und `w:updateFields` lassen den Platzhaltertext stehen. Die Seitenzahlen stimmen mit Word überein. |
| Seitenumbruch je Kapitel, Tabellen, Fußnoten, Bilder | ✅ Fußnoten stehen auf der richtigen Seite, Tabellenköpfe wiederholen sich, die Bandierung kommt aus der Formatvorlage. Kapitelnummern kommen aus der Vorlage, wenn „Überschrift 1“ dort mit einer Liste verbunden ist (QuACX), sonst von myDocs. |
| Eingebettete Schriften | ✅ Die nach ECMA-376 verschleierte Titillium Web nutzt LibreOffice in allen Schnitten. **Ohne Einbettung weicht es still auf DejaVu Sans aus**, das Layout verschiebt sich sichtbar. Calibri, Arial und Courier New werden maßgleich durch Carlito, Liberation Sans und Liberation Mono ersetzt. |
| Brief DIN 5008 mit Anschriftfeld | ✅ Gemessen im PDF: Anschriftfeld 20 mm links, Rücksendeangabe 57,8 mm (Zusatzzone 45–62,7), Anschrift ab 64,2 mm, Informationsblock 125/50 mm, Betreff 102,4 mm, Text 25 mm links. Falzmarken 105 und 210 mm, Lochmarke 148,5 mm. |
| Zeit und Speicher | ✅ 10 Seiten: 3–5 s, Spitze 240–270 MB; 91 Seiten: rund 2,5 s, Spitze 184–369 MB. Davon entfallen 1,1–1,9 s auf den Start von LibreOffice. Gemessen auf Apple Silicon (arm64); die DS1520+ ist je Kern grob vier- bis fünfmal langsamer, also etwa 10–25 s. Den echten Wert liefert die Abnahme auf der Synology. |
| Vergleich mit Word | ✅ Word öffnet alle drei DOCX ohne Reparatur; Seitenzahl, Umbrüche und Verzeichnis sind gleich. Unterschiede gibt es nur in der Vorlage: LibreOffice setzt bei QuACX die erste Tabellenspalte fett, obwohl `tblLook` das abschaltet, und die Fußzeile etwas größer. Der OpenXML-Validator (Office 2019) meldet 0 Fehler. |

## Was das für M7.3 heißt

1. **Worker:** `python3-uno` ins Image (+15 MB). Neuer Schritt „DOCX → PDF“ mit `update()` aller Verzeichnisse und Felder, zweimal, vor dem Export. Der heutige Schritt `--convert-to` bleibt für Office-Vorschauen.
2. **Word-Felder einfrieren:** `FILENAME` zeigt sonst den Namen der Arbeitsdatei („quacx.docx“). Beim Bauen ersetzt myDocs `FILENAME`, `TITLE`, `AUTHOR` und `SAVEDATE` durch Titel, Autor und Datum der Fassung.
3. **Seitenumbruch ausdrücklich setzen:** Hat „Überschrift 1“ in der Vorlage selbst `pageBreakBefore` (QuACX), wirkt „Kapitel auf neuer Seite = aus“ nur mit `pageBreakBefore val=false` am Absatz.
4. **Deckblatt oder Briefkopf:** Der Teil vor `{{Inhalt}}` ist nur dann ein Deckblatt (das sich abschalten lässt), wenn er mit einem Seiten- oder Abschnittsumbruch endet. Sonst ist er Briefkopf oder Anschriftfeld und bleibt immer. Im Spike hatte der Brief-Modus das Anschriftfeld zuerst gelöscht.
5. **Rahmen:** LibreOffice verankert einen Rahmen aus `framePr` am folgenden Absatz. Steht er zuletzt in einer Kopfzeile, wird er zur Linie im Text. Die Prüfung beim Hochladen soll das melden.
6. **Spaltenbreiten:** Die Mindestbreite muss das längste Wort der Spalte fassen; im Spike brachen „Fassung“ und Datumswerte um.
7. **Prüfung beim Hochladen (203):** Probe-PDF erzeugen und die Schriften mit `pdffonts` gegen die der Vorlage halten. Weicht eine ab, wird gewarnt („Titillium Web nicht eingebettet, ersetzt durch DejaVu Sans“).
8. Inhaltsverzeichnis in der Vorlage: Tabstopps der Formatvorlagen `toc 1–3` bestimmen den Abstand zwischen Nummer und Titel. Bei QuACX fehlt er in Ebene 3 („2.2.1Sommerbetrieb“); das ist Sache der Vorlage und kommt in die Hinweise der Prüfung.
9. LibreOffice startet je Auftrag neu (1–2 s). Ein dauerhaft laufendes `soffice` im Worker wäre schneller, ist bei einer Datei zur Zeit aber nicht nötig.

## Nicht geprüft

- Zeiten auf der DS1520+ (amd64) und der Bau des Images für amd64.
- Vorlagen aus LibreOffice (.ott) und Inhaltssteuerelemente.
- Sehr große Bilder und Tabellen über mehrere Seiten mit verbundenen Zellen (Markdown kennt keine verbundenen Zellen).
- Die Rechte an Microsoft-Vorlagen aus dem Word-Cache; sie wurden nicht verwendet.
