# myDocs – Umsetzungsplan

Stand: 29.11.2026. Nach jedem Meilenstein wird angehalten und abgenommen. Die Nummern verweisen auf das [Entscheidungsprotokoll](entscheidungen.md).

## M0 – my-common herauslösen (51–55, 69–73)

**M0.1 Katalog ✅ (27.11.2026, lokal):** `MyCommon.Catalog` mit Schema, Katalog, Feldprüfungen und `catalog-texts.json`; myLife auf Branch `m0-my-common` umgestellt, 283 von 284 Tests grün, 1 übersprungen, wie vorher. Ressourcen von myLife unverändert.

**M0.2 Oberfläche ✅ (27.11.2026, lokal):** `MyCommon.Ui` mit Theme, Schrift, `CatalogText` und `CatalogFields` (74, 75); myLife nutzt es, 283 von 284 Tests grün, 1 übersprungen, wie vorher. Offen für die Abnahme: Release myLife 1.2 nach dem Merge von `m0-my-common`.


- Repo `eckis-corner/my-common`, AGPL-3.0, CI veröffentlicht die Pakete nach GitHub Packages
- `MyCommon.Catalog`: Schema, `ObjectCatalog`, Auswahllisten, Feldprüfungen, Ressourcen. Neu: `MyLifeRelevant`, Lebenszyklus-Muster, `ReviewRule`
- `MyCommon.Ui`: Theme mit Akzentfarbe je App, AppLogo, LanguageMenu, UserMenu, Grundlayout, ObjectForm und ObjectDatasheet **entkoppelt von der myLife-Krypto**
- myLife auf die Pakete umstellen, bedingte `ProjectReference` für die lokale Entwicklung
- Logo und Akzentfarbe für myDocs

**Abnahme:** Alle Tests von myLife sind grün, und myLife 1.2 verhält sich wie 1.1.

## M1 – Grundgerüst myDocs

**M1.1 Leeres Grundgerüst ✅ (27.11.2026, lokal):** Solution mit Shared, ApiClient, UI, Web, Server und Tests; Layout wie myLife in Petrol, Logo, Sprachen de/en, PostgreSQL mit erster Migration, `/health`, `/api/info`, Sicherheits-Header, Docker, CI, VS Code. 13 Tests grün.

**M1.2 Einrichtung und Anmeldung ✅ (27.11.2026, lokal):** Einrichtungsassistent mit Code, Administrator, TOTP und Wiederherstellungscodes; Anmeldung mit Passwort und Einmal-Code, Abmelden, Benutzermenü; CSRF-Header, Sperre, Rate-Limit; Test, dass jeder API-Endpunkt eine Anmeldung verlangt (80–84). 26 Tests grün, Ablauf lokal gegen PostgreSQL durchgespielt.

**M1.3 Benutzer, Personen, Haushalt ✅ (27.11.2026, lokal):** Benutzerverwaltung mit Aktivierungslink, Rollen Mitglied, Gast und Administrator, Sperren und Zurücksetzen, Seite „Haushalt“ mit Personen (85–90). 37 Tests grün, Migration gegen den Stand aus M1.2 durchgespielt.

**M1.4 Objekte ✅ (27.11.2026, lokal):** Bereiche in der Navigation, Liste je Bereich mit Filter, Objektseite mit Datenblatt und Formular (CatalogFields aus MyCommon.Ui), Ablageorte, Haushalt oder privat, Zuständigkeit, Freigaben, Konflikterkennung, Historie, Papierkorb (91–96). 49 Tests grün.

**M1.5 Dokumente ✅ (27.11.2026, lokal):** Hochladen an Objekten, verschlüsselte Ablage mit Hauptschlüssel, Duplikaterkennung, Versionen, Vorschau für PDF und Bilder, Download, Angaben, Zuordnung zu mehreren Objekten, Papierkorb (97–101). 61 Tests grün, 40 MB lokal hoch- und heruntergeladen.

**M1.6 Suche ✅ (27.11.2026, lokal):** Volltext mit Wortstämmen, Teilwörter, Tippfehler, Auswahlwerte in beiden Sprachen, Dokumentnamen, Rechte in der Abfrage, Suchfeld und Seite „Suche“ (102–104). 69 Tests grün.

**M1.7a Protokoll, Admin-Einsicht, Papierkorb ✅ (27.11.2026, lokal):** Audit-Log mit Seiten für jede Person und den Administrator, Admin-Einsicht nur zum Lesen mit Band und Protokoll für den Eigentümer, tägliches Leeren des Papierkorbs (105–109). 79 Tests grün.

**M1.7b Sicherung und Betrieb ✅ (27.11.2026, lokal):** tägliche verschlüsselte Sicherung, `restore` und `master-key restore` auf der Kommandozeile, Hauptschlüssel als 24 Wörter zum Drucken, Installationsanleitung und Abnahme-Checkliste (110–113). 88 Tests grün, Sichern und Zurückspielen lokal durchgespielt.

**M1.2b Passkeys ✅ (27.11.2026, lokal):** Passkey statt Code nach dem Passwort, Seite „Sicherheit“ (114, 115). 95 Tests grün, vollständige WebAuthn-Zeremonie über einen Authenticator in Software.

**M1 fertig (27.11.2026).** Offen bis zur Abnahme: die Checkliste [betrieb/abnahme.md](betrieb/abnahme.md) auf der Synology. Nicht Teil von M1 und auf später verschoben: Einstellungsseite für den Administrator (Dateigröße, Sicherungszeit; bis dahin Umgebungsvariablen, 78, 110), Pager auch oben an den Tabellen, PNG-Icons für Smartphone und Favicon (✅ 02.12.2026).



1. Solution `MyDocs.slnx` mit den Projekten aus [architektur.md](architektur.md), Abschnitt 3; Docker Compose mit `app` und `db`; CI mit Image nach `ghcr.io/eckis-corner/mydocs`
2. Einrichtungsassistent mit Einrichtungscode, erster Admin, 2FA (TOTP und Passkey)
3. Admin legt Benutzer an, Personen-Stammdaten, Haushalt, Rollen Mitglied und Gast
4. Objekte aus dem Katalog: anlegen, bearbeiten, Besitz, Zuständigkeit, private Freigaben, Admin-Einsicht, Historie, Papierkorb
5. Dokumente: Upload, verschlüsselte Blobs adressiert über ihren Inhalts-Hash, Versionen, Zuordnung n:m, Download, Vorschau von PDF und Bildern
6. Suche über Titel und Felder (PostgreSQL), Rechte in der Abfrage
7. Audit-Log, Admin-Einsicht (96), Papierkorb nach 30 Tagen leeren, Sicherheits-Header, Sicherung und `restore`, Hauptschlüssel als Ausdruck
8. Installationsanleitung für Synology und Nginx Proxy Manager

**Abnahme:** Die App läuft unter `https://mydocs.eckis-corner.de`, eine Rücksicherung ist getestet, und auf dem Volume liegt nachweislich nur Chiffrat.

## M2 – Arbeiten am Bestand (8–16, 47, 50, 65)

**M2.1 Lebenszyklus, Vorgänge, Kommentare ✅ (27.11.2026, lokal):** drei Muster mit Folgevorgängen, Archiv, Vorgänge mit Status und Ergebnis, Seite „Vorgänge“, Kommentare (116–120). 107 Tests grün.

**M2.2 Wiedervorlage ✅ (27.11.2026, lokal):** Prüfregeln je Typ und je Eintrag, Fristen aus Hauptfälligkeit und Kündigungsfrist, Ablauf von Ausweisen und Karten, Eskalation in drei Stufen mit „überfällig“, Ergebnis als Pflicht, Zurückstellen mit Obergrenze (121–125). 126 Tests grün.

**M2.3 Startseite ✅ (27.11.2026, lokal):** fünf Blöcke mit „Meins“/„Haushalt“: fällig, Fristen, Zahlungen je Monat, Posteingang, Zustand des Bestands (126–128). 130 Tests grün.

**M2.4 Benachrichtigungen und Einstellungen ✅ (27.11.2026, lokal):** Seite „Einstellungen“ für SMTP, ntfy, Adresse, Dateigröße und Sicherung; Mail-Outbox; Seite „Benachrichtigungen“ je Person; tägliche Zusammenfassung, sofortige Meldung bei Stufe 3, Aktivierungslink per Mail (129–135). 138 Tests grün. **Damit ist M2 fertig.**

1. Lebenszyklus mit drei Mustern und Folgevorgängen
2. Vorgänge (alle Arten, manuell und automatisch), Kommentare
3. Prüfregeln aus dem Katalog und je Objekt, `ReviewService`, Eskalation, „überfällig“
4. Prüfung mit Ergebnis als Pflicht, Zurückstellen mit Obergrenze
5. Dashboard mit fünf Blöcken, „Meins“ / „Haushalt“
6. SMTP und ntfy, tägliche Zusammenfassung

**Abnahme:** Eigene Abnahme auf der Synology. **Ab hier echte Daten (67).**

## M3 – Posteingang und Worker (19–26, 49)

**M3.1 Worker ✅ (28.11.2026):** Container `mydocs-worker` ohne Schlüssel im internen Netz, Aufträge je Inhalt, OCR zu PDF/A, Office-Vorschau, Vorschaubilder, Wiederholung und Status in den Einstellungen (136–140). Mit den echten Werkzeugen geprüft (Office, Bild, Scan-PDF), auch in der CI.

**M3.2 Volltext über den Dokumenttext ✅ (28.11.2026):** erkannter Text mit eigenem Index, Wortstämme und Teilwörter, Fundstelle in den Treffern (141). 158 Tests grün, dazu 3 gegen den echten Worker.

**M3.3 Posteingang ✅ (28.11.2026):** privater und gemeinsamer Posteingang, Zuordnen mit Dokumentart, Datum, Einträgen und Vorgang, Weitergeben, Verwerfen, fällig nach 7 Tagen, Startseite und Suche (142–145). 170 Tests grün.

**M3.4 Kamera ✅ (28.11.2026):** Seiten fotografieren oder wählen, sortieren, drehen, grob zuschneiden; der Server baut das PDF, der Worker richtet gerade und erkennt den Text (146). Das PDF der App ist gegen Poppler und OCRmyPDF geprüft. 174 Tests grün.

**M3.5 Scan-Ordner ✅ (28.11.2026):** Freigabe als `/scan`, Haushalt im Ordner, privat im Unterordner mit der E-Mail-Adresse, Übernahme nach Ende des Schreibens, danach gelöscht (147). 177 Tests grün.

**M3.6 Mail-Eingang ✅ (28.11.2026):** eigenes IMAP-Postfach, Absender nur Mitglieder mit bestandener SPF/DKIM/DMARC-Prüfung, Anhänge aus der Positivliste, Makros markiert, Mailtext als Dokument, keine doppelten Mails (148–151). 192 Tests grün, dazu 4 gegen den echten Worker. **Damit ist M3 fertig.** Nicht geprüft: ein echter IMAP-Server (in den Tests eine Attrappe).

1. Container `mydocs-worker`, Auftragstabelle, OCRmyPDF zu PDF/A, LibreOffice-Vorschau, Vorschaubilder
2. Volltextsuche über den Dokumenttext (`german`, `pg_trgm`)
3. Posteingang mit Zuordnung, Dokumentart und Datum
4. Kamera-Upload (Seiten sammeln, sortieren, zuschneiden)
5. Scan-Ordner auf der Synology
6. IMAP mit Absenderprüfung, Positivliste, Markierung von Makros

**Abnahme:** Ein Brief, der per Kamera, Scanner und Mail hereinkommt, ist jedes Mal durchsuchbar und zugeordnet.

## M4 – Desktop-Client (17, 36–38, 41)

**M4.1 Anmeldung und Host ✅ (28.11.2026):** Systembrowser mit PKCE und Loopback, Gerätetokens mit Refresh im Schlüsselspeicher, Seiten „Geräte“ und „Gerät anmelden“, Photino-Host mit `MyDocs.UI` (152–155). 212 Tests grün; der Client startet auf macOS und zeigt die Oberfläche, der ganze Ablauf mit Browser ist nur in den Tests geprüft.

**M4.2 Check-out und Check-in ✅ (28.11.2026):** Sperre mit 24 Stunden, Upload bei jedem Speichern, offline vormerken, Konfliktdokument statt Überschreiben, Seite „In Bearbeitung“ (156–158). 217 Tests grün, die Logik mit echten Dateien und File-Watcher gegen den Server.

**M4.3 Eingangsordner, Ablage, Benachrichtigungen ✅ (28.11.2026):** Eingangsordner je Rechner, Ablagefläche für Drag & Drop in Browser und Client, Benachrichtigungen des Systems, Rückfrage beim Schließen statt Tray (159, 160). 224 Tests grün.

**M4.4 Builds ✅ (28.11.2026):** Pakete für Windows, macOS (arm64, x64) und Linux in der CI, Release bei Tags, Anleitung `docs/betrieb/desktop.md` (161). Das macOS-Bundle ist lokal gestartet. **Damit ist M4 fertig.** Nicht geprüft: der Client unter Windows und Linux, die Bedienung im Fenster (Anmeldung über den Browser, Bearbeiten mit Office), Benachrichtigungen und Ordnerdialog.

1. `MyDocs.Desktop` mit Photino.Blazor und `MyDocs.UI`
2. Anmeldung mit PKCE und Loopback, Gerätetoken im Schlüsselspeicher, Geräteverwaltung in der Web-App
3. Check-out/Check-in mit File-Watcher, Sperren, Konfliktversion, offline weiterarbeiten
4. Eingangsordner, Drag & Drop, Tray, Benachrichtigungen
5. Builds für Windows, macOS und Linux in der CI

**Abnahme:** Eine Excel-Liste lässt sich auf allen drei Systemen öffnen, ändern und speichern, und jede Speicherung ist eine Version.

## M5 – Brücke zu myLife (56–64)

**M5.1 Brücke in myDocs ✅ (28.11.2026):** lesendes Token je Konto, Umfang je Person mit „In myLife führen“ und „Nach myLife übernehmen“, Export im [Brückenformat](brueckenformat.md) mit Fingerabdruck, CORS nur für myLife, Quittung und Vorgang „myLife abgleichen“ nach 30 Tagen, Seite **myLife** (162–166). 230 Tests grün.

**M5.2 Abgleich in myLife ✅ (28.11.2026, Branch `m5-mydocs-bridge` in myLife):** Seite „Abgleich mit myDocs“ mit Verbinden über den Link aus myDocs, Vergleich, Übernahme verschlüsselt im Browser, Schreibschutz für Felder aus myDocs, Dokumente als feste Kopie, „Stand ungeprüft seit …“, Hinweis auf der Übersicht, CSP `connect-src` (167–171). In myLife 289 von 290 Tests grün, 1 übersprungen wie vorher; geprüft gegen eine Attrappe von myDocs, der myLife-Server sieht nur Chiffrat.

**M5.3 Wiederherstellung ✅ (28.11.2026):** Eintrag „myDocs-Wiederherstellung“ in myLife auf Knopfdruck (172). **Damit ist M5 fertig.** Nicht geprüft: beide Apps zusammen im echten Browser (CORS und CSP nur in Tests und nach Spezifikation), der Merge und das Release von myLife.

1. myDocs: lesendes Token, Export-Endpunkte, CORS, Vorgang „myLife abgleichen“
2. myLife: Seite „Abgleich mit myDocs“, Verknüpfung über `myDocsId`, Schreibschutz für Felder aus myDocs, Dokumente als feste Kopie, Anzeige „Stand ungeprüft seit …“
3. Objekt „myDocs-Wiederherstellung“ in myLife

**Abnahme:** Eine Änderung an einer Versicherung in myDocs steht nach dem Abgleich verschlüsselt in myLife, und der myLife-Server sieht nur Chiffrat.

## M6 – Komfort (20, 28, 62)

**M6.1 Zahlungen ✅ (28.11.2026):** Seite mit Meins/Haushalt, Gruppen nach Bereich, Konto oder Person, Summen, „nach den Kündigungen“ und Filter „gekündigt zum …“ (173).

**M6.2 Aufbewahrung ✅ (28.11.2026):** Fristen je Dokumentart mit Bezugspunkt, von Hand je Dokument, Vorgang und Seite „Aufräumen“, nie automatisch löschen (174).

**M6.3 Zuordnungsvorschläge ✅ (28.11.2026):** Nummern, IBAN und Kennzeichen aus dem erkannten Text schlagen im Posteingang Einträge vor (175). **Damit ist M6 fertig.** 235 Tests grün, dazu 4 gegen den echten Worker in der CI. Nicht geprüft: Vorschläge mit echtem OCR-Text eines Scans.

**Zusatztypen ✅ (29.11.2026):** Bereich 15 „Anschaffungen & Rechnungen“ mit Anschaffung (je Gegenstand, Garantie und Gewährleistung, Erinnerung 4 Wochen vorher) und Rechnung / Beleg, Bereich 16 „Gesundheit“ mit Arzt / Behandlung und Arztrechnung (Einreichung und Erstattung); neue Dokumentarten Garantieschein, Bedienungsanleitung, Befund; Kaufbelege bleiben, solange man den Gegenstand hat (176–179). Nie nach myLife; myLife bleibt unverändert. Braucht my-common 0.3.0. 242 Tests grün, 4 übersprungen (Worker, nur in der CI); my-common 25, myLife 286 grün.

**Steuern ✅ (29.11.2026):** Steuerjahr und Steuerkategorie am Dokument, Seite „Steuern“ mit allen steuerlich relevanten Dokumenten eines Jahres aus allen Bereichen, Typ „Steuerjahr“ mit Lebenszyklus und Fristen, Filter in der Suche (180–183). Braucht MyCommon 0.4.0. Dazu Vorschläge „steuerlich relevant?“ aus Art und Text in Liste, Posteingang und auf der Seite „Steuern“ (207) und der ZIP-Export eines Jahres für die Steuerberatung (208).

1. Übersicht „Zahlungen“ mit Haushaltssicht und Filter „gekündigt zum …“
2. Aufbewahrungsfristen je Dokumentart, Vorgang „Aufräumen“
3. Zuordnungsvorschläge aus der OCR

## M7 – Vorlagen, Editor und PDF aus Markdown (184–206)

Geplant und freigegeben am 29.11.2026. Vorbild ist cleverDocs. Jeder Schritt wird einzeln abgenommen.

**M7.0 Spike PDF-Weg ✅ (29.11.2026, lokal):** Weg bestätigt, kein Rückfall auf QuestPDF. Getestet mit der echten Word-Vorlage QuACX.dotx (deutsch), einer englischen Vorlage und einem Brief nach DIN 5008. Das Inhaltsverzeichnis füllt sich nur über UNO (`python3-uno` im Worker). Eingebettete Schriften funktionieren; ohne Einbettung weicht LibreOffice still auf eine andere Schrift aus. Die Seiten stimmen mit Word überein. 91 Seiten brauchen rund 2,5 s bei höchstens 370 MB (arm64). Folgen: 219–223, Bericht [spikes/m7-pdf.md](spikes/m7-pdf.md). Nicht geprüft: Zeiten auf der DS1520+.

Ursprünglicher Auftrag (197, 203): Wegwerf-Prototyp ohne UI. Er schreibt Kapitel per OpenXML in eine deutsche und eine englische .dotx und lässt den Worker mit LibreOffice das PDF machen. Zu belegen:
- Formatvorlagen über die internen Namen
- Deckblatt vor `{{Inhalt}}`, Kopf- und Fußzeilen
- Inhaltsverzeichnis mit Seitenzahlen, ohne Oberfläche aktualisiert
- Seitenumbruch je Kapitel, Tabellen, Fußnoten, Bilder
- eingebettete Schriften
- Briefbogen DIN 5008 mit Anschriftfeld
- Zeit und Speicher im Rahmen des Workers (1,5 GB, 5 Minuten)

Vergleich mit dem PDF aus Word. **Ergebnis:** Weg bestätigt, oder Rückfall auf QuestPDF.

**M7.1 Formate, Dateivorlagen, Neu anlegen ✅ (29.11.2026):** Formatkatalog mit Karte „Formate“ in den Einstellungen (Sichtbarkeit, eigene Formate), Seite **Vorlagen** mit Datei-, Kapitel- und Layoutvorlagen (Haushalt und privat, Versionen, Ausblenden, Makros abgelehnt), mitgelieferte leere Dateien für docx, xlsx, pptx, odt, ods, odp, md und txt, Dialog **Neues Dokument** am Eintrag und im Posteingang, Platzhalter in docx, odt, md und txt beim Anlegen (auch über zerteilte Läufe und im Betreff), Anschrift an Personen, Empfänger aus Kontakten mit Vorschlag über die Verweisfelder des Eintrags, im Desktop sofort Check-out. 312 Tests, 308 grün, 4 übersprungen (Worker, nur in der CI).

Ursprünglicher Auftrag M7.1 (184–190, 201 für Dateien, 202):
- Formatkatalog mit der Seite „Formate“ und Haushalts- und private Vorlagen mit Versionen und Makroprüfung
- mitgelieferte leere Dateien
- Dialog **Neues Dokument** am Eintrag und global (Posteingang)
- Platzhalter in docx und odt beim Anlegen
- Anschrift an Personen und Empfänger aus Kontakten
- im Desktop sofort Check-out

**M7.2 Kapiteldokumente und Editor ✅ (29.11.2026):** Kapitel als Arbeitsstand mit verzögertem Speichern, **Fassung speichern** mit Änderungsnotiz als .md mit YAML-Vorspann (Änderungsverzeichnis aus allen Versionen), Verwerfen und ältere Fassung zurückholen; Editor-Sperre wie der Check-out (Art „Editor“); Tiptap-Editor aus cleverDocs (Bündel unverändert, Quellen unter `tools/editor`) mit Verlustprüfung und Markdown-Modus, Gliederung mit Verschieben und Ein-/Ausrücken samt Unterkapiteln, Bilder als Anlagen des Dokuments, Fußnoten, Links auf Kapitel, Textmarken, Dokumente und Einträge, Platzhalter; Kapitelvorlagen „Dokumentation“ und „Protokoll“; Texteditor für .txt; Suche über die letzte Fassung. Auf schmalen Bildschirmen nur lesen. Im echten Chrome durchgespielt (Playwright). 321 Tests, 317 grün, 4 übersprungen.

Ursprünglicher Auftrag M7.2 (191–195, 205):
- Kapitel als Arbeitsstand, Fassung als .md mit Vorspann, Wiederherstellen
- Sperre im Editor
- Tiptap-Editor aus cleverDocs mit Verlustprüfung, Bilder als Anlagen
- Links und Textmarken, Kapitelvorlagen
- Texteditor für .txt
- Suche über die letzte Fassung

**M7.3 PDF mit Layoutvorlage ✅ (29.11.2026):** DOCX aus Fassung und Layoutvorlage in der App (Formatvorlagen über interne Namen, Deckblatt oder Briefkopf vor `{{Inhalt}}`, Einstellungen ausdrücklich am Absatz, Word-Felder eingefroren), Worker-Schritt DOCX → PDF über UNO mit `python3-uno` und Schritt „Schriften im PDF“; PDF als Ableitung der Fassung, die sich Layoutvorlage und Version merkt, „PDF mit aktueller Vorlage neu erzeugen“, „Als PDF“ und „Als Word herunterladen“, „PDF als eigenes Dokument ablegen“, Vorschau des Arbeitsstands mit Wasserzeichen „Entwurf“; Einstellungen global (Karte „PDF“) → Layoutvorlage → Dokument (Dialog im Editor); Deckblatt und Änderungsverzeichnis aus allen Versionen; Prüfung beim Hochladen einer Layoutvorlage mit Probe-PDF, Schriftvergleich, fehlenden Formatvorlagen, `{{Inhalt}}` und Rahmen; mitgelieferte Layouts „myDocs Standard“ und „Brief DIN 5008“; myLife bekommt das PDF. Mit dem echten Worker-Image durchgespielt (Verzeichnis gefüllt, Wasserzeichen sichtbar). 328 Tests, 324 grün, 4 übersprungen. Nachgezogen: Die eigene Seite darf Vorschau, Entwurfs- und Probe-PDF im Rahmen zeigen (sonst blieb der Dialog leer); das Entwurfs-PDF kommt über eine eigene Adresse statt als Blob, damit es auch Safari zeigt.

Ursprünglicher Auftrag M7.3 (197–200, 203, 206):
- DOCX aus Fassung und Layoutvorlage in der App, neuer Worker-Schritt DOCX → PDF mit aktualisiertem Verzeichnis
- Ableitung je Fassung und Vorlagenversion, „Als PDF“ und „Als Word herunterladen“, PDF als eigenes Dokument
- Einstellungen global → Layout → Dokument
- Deckblatt und Änderungsverzeichnis
- Prüfung beim Hochladen von Layoutvorlagen mit Probe-PDF
- mitgelieferte Layouts „myDocs Standard“ und „Brief DIN 5008“
- myLife bekommt das PDF

**M7.4 Briefe ✅ (29.11.2026):** Brief-Modus ohne Deckblatt, Verzeichnis, Nummern und Kapitelüberschriften (Briefe haben keine), Absender, Empfänger und Betreff im Vorspann der Fassung (Briefangaben im Dialog „PDF-Einstellungen“), Platzhalter aus dem Eintrag auch im Betreff; Kapitelvorlagen „Kündigung (Brief)“ mit dem Layout „Brief DIN 5008“ und „Vollmacht“; „Neues Dokument“ fragt Absender und Empfänger ab, sobald eine Vorlage sie braucht. Mit dem echten Worker geprüft (Anschriftfeld, Betreff mit Versicherungsnummer). 329 Tests, 325 grün, 4 übersprungen.

Ursprünglicher Auftrag M7.4 (199 Brief-Modus, 201, 202):
- Brief-Modus
- Platzhalter für Absender, Empfänger, Betreff und Eintragsfelder in Kapiteldokumenten
- Kapitelvorlagen „Kündigung“ und „Vollmacht“

**M7.5 Markdown-Eingang und Mitgeltende ✅ (29.11.2026):** Jede .md aus allen Kanälen (auch als Mail-Anhang) ist ein Kapiteldokument mit dem Original als Version 1 und PDF über die Standard-Layoutvorlage; fremder Vorspann, tiefe Überschriften, relative und externe Bilder sowie HTML fallen mit Hinweis im Editor weg, eingebettete Bilder (`data:`) werden Anlagen; erst „Fassung speichern“ schreibt das eigene Format. Kapitel „Mitgeltende Dokumente“ aus den Dokument-Links, Titel und Datum beim Speichern der Fassung festgehalten. 332 Tests, 328 grün, 4 übersprungen. **Damit ist M7 fertig.** Nicht geprüft: Zeiten auf der DS1520+ und der Kapitel-Editor auf Windows und Linux im Desktop-Client.

Ursprünglicher Auftrag M7.5 (196, 204):
- jede .md aus allen Kanälen als Kapiteldokument mit Original als Version 1 und Hinweisen zu Verlusten
- Kapitel „Mitgeltende Dokumente“

**Abnahme:**
1. Am Eintrag einer Haftpflicht entsteht aus der Vorlage „Kündigung“ ein Word-Brief mit Empfänger und Policennummer und öffnet sich im Desktop in Word.
2. Ein Kapiteldokument „Dokumentation“ entsteht im Browser.
3. Eine hochgeladene .md wird zum Kapiteldokument.
4. Beide Kapiteldokumente ergeben ein PDF im Design einer selbst hochgeladenen .dotx, mit Verzeichnis, Seitenumbruch je Kapitel und Mitgeltenden am Ende.
5. Nach einem neuen Logo in der Vorlage ändert sich erst die nächste Fassung.

**Abnahme vorbereitet (29.11.2026):** Checkliste in [abnahme.md](betrieb/abnahme.md), Teil 21; Testdateien (Word-Vorlage „Kündigung“, Layoutvorlage in zwei Versionen mit verschiedenem Logo, fremde .md) erzeugt `tools/abnahme/m7-testdaten.py`. Die Dateien sind mit DocxBuilder und dem echten Worker geprüft: Platzhalter im Brief alle gefüllt, Formatvorlagen über die internen Namen gefunden, Deckblatt, Verzeichnis, Kopf- und Fußzeile mit Logo stimmen.

**Gefunden bei der Vorbereitung und behoben (29.11.2026):** Stand der Text einer Fußnote wie üblich am Ende einer fremden .md, landete er im letzten Kapitel und fiel dort ohne Hinweis weg; im Kapitel mit dem Verweis blieb `[^name]` als Text stehen. Jetzt wandert ein Fußnotentext, auf den sein Kapitel nicht verweist, in jedes Kapitel, das ihn braucht und keinen eigenen hat. Fußnoten, die schon in ihrem Kapitel stehen, bleiben unverändert.

**Tutorial, Anleitung und Menü ✅ (30.11.2026):** Seiten **Tutorial** und **Anleitung** wie in myLife, Inhalte für alle Funktionen von M1 bis M7 auf Deutsch und Englisch; Seitenleiste mit Verwaltung, Tutorial, Anleitung und Konto unten, kurzes Konto-Menü oben (224–226). Abnahme-Checkliste Teil 23.

**Hilfefenster ✅ (15.12.2026):** Die Hilfe fährt wie in cleverProducts von rechts herein und folgt Seite, Reiter und Dialog; das Tutorial ist darin als **Erste Schritte** zum Abhaken aufgegangen (265). Abnahme-Checkliste Teil 23.

**Beendete Verträge ausblenden ✅ (18.12.2026, 281):** Der Bereich „Verträge & Abos“ blendet beendete Verträge aus; **Beendete einblenden** holt sie zurück.

**Firmen ✅ (18.12.2026, 284–288):** Neue Art **Firma** unter „Kontakte & Firmen“; Versicherer, Bank, Anbieter, Kartenherausgeber, Kreditgeber und die Firma beim Kontakt wählen aus der Firmenliste (passende Branche zuerst) oder legen gleich eine an. Versicherungsmakler als Kontakt oder Firma. Beim Update werden aus den bisherigen Namen einmal Firmen angelegt. Auch in myLife; MyCommon mit neuem Feldtyp.

**Kontakte & Firmen ✅ (19.12.2026, 289, 290):** Der Bereich heißt so statt „Wichtige Kontakte“, auch in myLife. Kontakte, auf die Einträge verweisen, gehen mit nach myLife, und Dokumente mitgenommener Einträge lassen sich abholen.

**Versicherungen ✅ (18.12.2026, 282, 283):** Auswahl „Art“ alphabetisch, Spalten **Art** und **Versicherer** statt „Angaben“.

**Anleitung abgeglichen ✅ (18.12.2026, 280):** Tutorial und Anleitung stimmen wieder mit der App überein; neuer Teil **Grundlagen** mit Menü und Kopfleiste, Hilfe und einer Übersicht aller Bereiche.

**Menü „Einstellungen“ ✅ (18.12.2026, 279):** „Verwaltung“ heißt im Menü, auf der Seite und in allen Hilfetexten jetzt **Einstellungen**.

**Tutorial zum Abhaken ✅ (18.12.2026, 275–278):** Aus den Ersten Schritten wird wieder das **Tutorial**: 13 Kapitel mit 56 Aufgaben zum Durcharbeiten, mit **Hier hin** zur passenden Seite, Haken von Hand oder von selbst aus dem Protokoll, „Brauche ich nicht“ und „Von vorn beginnen“. Der Fortschritt liegt am Konto; die Zahl offener Kapitel steht am Doktorhut.

**Redesign ✅ (19.12.2026, 291–296):** Menü und Hilfefenster lassen sich in der Breite ziehen; die Hilfe hat drei Bereiche: zehn Erste Schritte, Anleitungen und eine Hilfe je Fenster, die mitwechselt. Listen sind höher, gebändert und einheitlich überschrieben, Knöpfe zum Anlegen heißen „Neu“, und Zeilen je Seite bleiben am Konto erhalten, auch „Alle“.

**Anleitung im Hilfefenster ✅ (17.12.2026):** Wie in cleverDocs steht die Anleitung rechts neben der Arbeit; ein geöffnetes Thema bleibt beim Seitenwechsel stehen. Erste Schritte ohne Abhaken, Menügruppe **Hilfe** (Entscheidungen 270 bis 273).

**Freigabe und Editor ✅ (31.12.2026, lokal):** Status Entwurf und Freigegeben für Markdown, Text und Office, Speichern überschreibt den Entwurf, neue Fassung nur aus Freigegebenem, Historie, Stempel „ENTWURF“ im PDF; Editor über die volle Fensterhöhe mit Markdown-Hilfe (Entscheidungen 310 bis 313).

## Als Nächstes

1. ~~Abnahme auf der DS1520+~~ **erledigt (30.11.2026):** myDocs läuft auf der Synology.
2. Ausbau aus dem [Entscheidungsprotokoll](entscheidungen.md#offen):
   - **Dokumentnummer ✅ (30.11.2026, 234, 235):** D-000123 für alle Dokumente, in Liste, Suche, Mitgeltenden, Platzhalter und Links.
   - **Korrespondenz und Schule / Ausbildung ✅ (30.11.2026, 236, 237):** je Angelegenheit in Bereich 6, je Person und Station in Bereich 0; MyCommon 0.5.0.
   - **Meldungen an Administratoren ✅ (30.11.2026, 238–240):** Sicherung, Mailversand, Mail-Eingang und Verarbeitung per Mail, Push und Hinweisband.
   - **Desktop-Client mit Installer und automatischer Aktualisierung ✅ (30.11.2026, 241–243):** Velopack, folgt der Version des Servers; Signatur erst mit Zertifikaten.
   - **Technik und Netzwerk ✅ (01.12.2026, 249):** Bereich 17 mit Technikgerät und Netzwerk; MyCommon 0.6.0.
3. Danach die Liste „Später“.
   - **Dokumentarten verwalten ✅ (02.12.2026, 253):** Verwaltung → Dokumentarten mit Name, Frist und aktiv für alle Arten, eigene Arten, Zurücksetzen; neue Fristen gelten rückwirkend mit Hinweis, wie viele Dokumente fällig werden.
   - **Steuerkategorie aus Posteingangsregeln ✅ (02.12.2026, 255):** Eine Regel kann eine Steuerkategorie vorgeben; sie wird im Posteingang zum Steuervorschlag mit Vorrang vor den Stichwörtern.
   - **Platzhalter und Datum aus dem Text ✅ (02.12.2026, 256):** {JJJJ}, {JJ}, {MM}, {TT} und {VORJAHR} (257) im Titel einer Regel; Datumsangaben aus dem Text zur Auswahl als Dokumentdatum.
   - **PNG-Icons ✅ (02.12.2026):** favicon.ico, Apple-Touch-Icon und Manifest-Icons in 192 und 512 (auch maskierbar für Android), erzeugt von `tools/make-web-icons.sh`.
   - **WebDAV für Office ✅ (01.12.2026, 252):** im Browser „In Word/Excel/PowerPoint bearbeiten“ und LibreOffice über eine Adresse mit Schlüssel je Dokument und Person, Sperre wie beim Check-out, jede Speicherung eine Version.
   - **Offline lesen im Desktop-Client ✅ (01.12.2026, 251):** markierte Einträge mit Datenblatt und aktueller Dokumentversion, verschlüsselt auf dem Rechner, stündlicher Abgleich, eigene Offline-Seite.
   - **Ausdünnen alter Versionen ✅ (01.12.2026, 250):** gestaffelt (30 Tage alles, bis 365 Tage je Tag, danach je Monat), vom Administrator einzuschalten, mit Vorschau.

## Später

- Einzelne Objekte clientseitig verschlüsseln (2)
- ClamAV, wenn RAM verfügbar ist (49)
