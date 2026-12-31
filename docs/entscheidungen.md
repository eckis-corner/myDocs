# Entscheidungsprotokoll myDocs

Fortlaufend nummeriert. Jede Rückfrage behält ihre Nummer, die Antwort steht dahinter. Nummern werden nie neu vergeben.

## Runde 1 (27.11.2026)

### Abgrenzung und Grundlagen

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 1 | Rolle der Apps | **myDocs ist der Alltag, myLife der Notfall.** myDocs führt Objekte und Dokumente und steuert die Bearbeitung. myLife erhält daraus, was im Ernstfall gebraucht wird. |
| 2 | Sicherheitsmodell | **Vertrauenswürdiger Server, Verschlüsselung at rest.** Kein Zero-Knowledge. Der Server darf Inhalte lesen, damit OCR, Volltextsuche, Vorschau und Versionierung möglich sind. Später optional: einzelne Objekte zusätzlich clientseitig verschlüsselt. |
| 3 | Was nicht hineingehört | Wie bei myLife: keine Passwörter, PINs, TANs, vollständigen Kartennummern oder Seed-Phrasen. Prüfungen bei der Eingabe aus `MyCommon.Catalog`. |
| 4 | Nutzer | Eine Instanz pro Familie. **Haushalt als gemeinsamer Bestand** plus **private Objekte je Person**. Jede Person hat ein eigenes Login. **Nur der Administrator legt Benutzer an**, keine Registrierung, keine Einladungen durch Nutzer. |
| 5 | Personen ohne Konto | Kinder und andere Beteiligte können als **Personen-Stammdaten ohne Login** geführt werden (z. B. versicherte Person). |

### Objekte

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 6 | Objekttypen | **Gemeinsame Bibliothek** `MyCommon.Catalog` (NuGet), aus `MyLife.Shared` herausgelöst. Ein myDocs-Objekt vom Typ `insurance` ist ein myLife-Objekt vom Typ `insurance`. Regel aus myLife gilt weiter: Schlüssel und Auswahlwerte nur ergänzen, nie umbenennen. |
| 7 | Zusatztypen | Typen nur für myDocs tragen `MyLifeRelevant = false` und werden nie übertragen. Arbeitsstand: Rechnung/Beleg, Garantie/Gewährleistung, Steuerjahr, Korrespondenz, Gesundheitsunterlagen, Schule/Ausbildung. **Felder offen.** |
| 8 | Status | **Zwei Achsen:** Lebenszyklus am Objekt (Zustände je Typ aus dem Katalog) und Bearbeitung über **Vorgänge**. Keine frei konfigurierbaren Workflows. |
| 9 | Lebenszyklus-Muster | Drei Muster, jeder Typ wählt eines: **Vertrag** (in Abschluss → aktiv → gekündigt → beendet → archiviert), **Gültigkeit** (gültig → läuft ab → abgelaufen → ersetzt → archiviert), **Bestand** (vorhanden → abgegeben → archiviert). „läuft ab“ und „abgelaufen“ setzt das System aus dem Ablaufdatum. |
| 10 | Folgevorgänge | Fest im Katalog, z. B. gekündigt → „Kündigungsbestätigung ablegen“ (14 Tage); beendet → „Letzte Abrechnung prüfen“, „Lastschrift prüfen“; abgelaufen → „Ersatz anlegen“; ersetzt → Wiedervorlage geht auf den Nachfolger über. |
| 11 | Vorgang | Titel, Art (Prüfung, Frist, Aufgabe, Posteingang, Aufräumen, myLife-Abgleich), Objekte (0..n), zuständige Person, Fälligkeit, Priorität (normal/wichtig), Status (offen, in Arbeit, wartet auf Dritte, erledigt, verworfen), Ergebnis, Notiz, Dokumente. Manuelle Vorgänge erlaubt. **„wartet auf Dritte“ verlangt ein Wiedervorlagedatum.** |
| 12 | Zuständigkeit | Jedes Objekt hat eine zuständige Person, bei Haushaltsobjekten Pflicht. |

### Wiedervorlage

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 13 | Herkunft des Datums | **Aus Regeln berechnet**, von Hand überschreibbar: Prüfintervall je Typ, Fristfelder (letzter Kündigungstermin aus Hauptfälligkeit und Kündigungsfrist), Ablaufdatum. Regeln als `ReviewRule` im Katalog, je Objekt eigene Regeln möglich. **Intervalle je Typ offen.** |
| 14 | Eskalation | Dashboard oben; Mail/ntfy am Fälligkeitstag, nach 7 und nach 14 Tagen an weitere Haushaltsmitglieder; danach Markierung **„überfällig“**, die mit nach myLife wandert („Stand ungeprüft seit …“). |
| 15 | Abschluss | Eine Prüfung schließt nur mit **Ergebnis**: unverändert, geändert, gekündigt, ersetzt durch …, plus optionale Notiz. Die nächste Wiedervorlage berechnet das System. |
| 16 | Zurückstellen | Nur mit neuem Datum (höchstens 30 Tage) und Begründung, sichtbar in der Historie. |

### Dokumente

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 17 | Office bearbeiten | **Check-out/Check-in über den Desktop-Client**: herunterladen, mit der Standard-App öffnen, Änderungen beobachten, als neue Version hochladen, Sperre für andere. WebDAV ist Ausbaustufe, Collabora/OnlyOffice vorerst nicht. |
| 18 | Mobil | Office-Dokumente **nur ansehen** (PDF-Vorschau vom Server). |
| 19 | Eingangskanäle | Upload und Drag & Drop, Eingangsordner am Desktop, Scan-Ordner auf der Synology, IMAP-Postfach, **Kamera-Upload (wird zu PDF)**. |
| 20 | Posteingang | Alles aus Kanälen außer dem direkten Upload am Objekt landet im Posteingang: zuordnen (1..n Objekte), Dokumentart, Dokumentdatum, optional Vorgang erzeugen. Liegt ein Eintrag länger als X Tage, wird er fällig. Später: Zuordnungsvorschläge aus OCR (Policen-, Kunden-, Vertragsnummern, IBAN gegen Objektfelder). |
| 21 | Zuordnung | Dokument ↔ Objekt **n:m**. Dokumente ohne Objekt über den Typ „Korrespondenz“. |
| 22 | Speicherung | Dateisystem, **adressiert über SHA-256** (Duplikaterkennung). **AES-256-GCM mit Schlüssel je Datei**, verpackt mit dem Server-Hauptschlüssel außerhalb der Datenbank. Metadaten in PostgreSQL. |
| 23 | Kamera | Browser sammelt, sortiert und schneidet grob zu. Entzerren, OCR und PDF-Erzeugung macht der Server, einheitlich für alle Kanäle. |
| 24 | Verarbeitung | Eigener Container **`mydocs-worker`** mit LibreOffice headless, OCRmyPDF und Tesseract (de, en). Warteschlange, eine Aufgabe gleichzeitig: Typ erkennen → Office zu PDF-Vorschau → OCR zu PDF/A → Text indizieren → Vorschaubild → Zuordnungsvorschläge. **Original bleibt immer erhalten.** |
| 25 | Suche | **PostgreSQL-Volltextsuche** (`german`) plus `pg_trgm`. Über Objektfelder, Dokumenttext, Notizen und Vorgänge. Filter: Bereich, Typ, Person, Status, Zeitraum, Archiv. |
| 26 | Suche und Rechte | Rechte werden **in der Abfrage** geprüft. Fremde private Treffer tauchen nie auf, auch nicht als Anzahl. |
| 27 | Versionen | Objekte: Änderungshistorie je Feld (alt → neu, wer, wann). Dokumente: alle Versionen unveränderlich mit Hash. Später optional eine Regel zum Ausdünnen. |
| 28 | Aufbewahrung | Je **Dokumentart** eine vorgeschlagene Dauer und ein Bezugspunkt (Dokumentdatum, Ende des Objekts, Steuerjahr). Nach Ablauf entsteht ein **Vorgang „Aufräumen“**. **Nie automatisch löschen.** Werte je Dokumentart offen. |
| 29 | Archiv | Archivierte Objekte verschwinden aus Listen und Wiedervorlagen, bleiben über die Suche (Filter „Archiv“) erreichbar und gehen beim Abgleich als *beendet* an myLife. |
| 30 | Löschen | Papierkorb 30 Tage. Endgültig mit allen Versionen, OCR-Text, Vorschau und Index. Ein Blob wird nur entfernt, wenn kein anderes Dokument denselben Hash nutzt. Audit-Eintrag bleibt ohne Inhalt. |

### Rechte

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 31 | Administrator | **Sieht alles**, auch private Objekte anderer. Aber nur im bewussten Modus **„Admin-Einsicht“**: Im normalen Dashboard und in der Suche tauchen fremde private Objekte nicht auf. Jeder Zugriff wird protokolliert und **dem Eigentümer in seinem Audit-Log angezeigt**. Hinweis beim ersten privaten Objekt und auf der Datenschutzseite. |
| 32 | Rollen im Haushalt | *Mitglied* (lesen und schreiben) und *Gast* (nur lesen). Keine Rechte je Bereich. |
| 33 | Private Objekte teilen | Je Objekt an bestimmte Personen, Recht *lesen* oder *bearbeiten*. Dokumente erben die Freigabe. |
| 34 | Besitzwechsel | Privat ↔ Haushalt möglich, in der Historie protokolliert. Haushalt → privat nur bei eigenen Objekten. |
| 35 | Audit-Log | Ansehen, Ändern, Herunterladen, Freigeben. Jede Person sieht die Einträge zu ihren Objekten. |

### Technik

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 36 | Desktop | **Voll-Client** mit **Photino.Blazor** (Windows, macOS, Linux). Check-out, File-Watcher, Eingangsordner und Tray laufen im Client-Prozess. |
| 37 | UI-Struktur | Die gesamte Oberfläche liegt in einer Razor Class Library `MyDocs.UI` und arbeitet **nur über die REST-API** (`MyDocs.ApiClient`), im Browser wie im Desktop. |
| 38 | Offline | **Nur online.** Ausgecheckte Dateien lassen sich offline weiter bearbeiten und werden später eingecheckt. Offline-Lesen ist Ausbaustufe. |
| 39 | Web-Render-Modus | **Interactive WebAssembly**, wie myLife. |
| 40 | Anmeldung Browser | ASP.NET Core Identity, Cookie (`HttpOnly`, `Secure`, `SameSite=Strict`), TOTP oder Passkey. |
| 41 | Anmeldung Desktop | Einmalig über den Systembrowser (Authorization Code mit PKCE, Loopback-Umleitung), dann **Gerätetoken** mit Refresh im Schlüsselspeicher des Betriebssystems (Credential Manager, Keychain, libsecret). Geräte sind in der Web-App widerrufbar. Kein eigener Identity-Server. |
| 42 | Datenbank | **Eigener PostgreSQL-17-Container**, getrennt von myLife. |
| 43 | Container | `mydocs-app` (512 MB), `mydocs-worker` (1–1,5 GB), `mydocs-db` (512 MB). Mit myLife zusammen ca. 3 GB auf der DS1520+ mit 8 GB RAM. Worker läuft dauerhaft. |
| 44 | Erreichbarkeit | `https://mydocs.eckis-corner.de` über den vorhandenen Nginx Proxy Manager, gleich wie myLife. Pflicht: 2FA, Rate-Limiting, Sperre nach Fehlversuchen, CSP. |
| 45 | Sicherung | Muster von myLife: tägliche Generationen (DB-Schnappschuss, Data-Protection-Schlüssel, Dateien), verschlüsselt mit `MYDOCS_BACKUP_KEY`, Ablage `/data/backup`, Abholung durch das Synology-Backup, Befehl `restore`. |
| 46 | Server-Hauptschlüssel | Gehört in die Sicherung **und auf Papier** (24 Wörter). Wird in myLife als Objekt „myDocs-Wiederherstellung“ mit Ablageort geführt. |
| 47 | Benachrichtigung | Mail (SMTP) und optional ntfy, im Desktop zusätzlich Benachrichtigungen des Systems. Je Person eine **tägliche Zusammenfassung** zur wählbaren Uhrzeit, sofort nur Eskalationsstufe 3. **SMTP getrennt von myLife.** |
| 48 | Sprache | Deutsch und Englisch über `.resx` (Grundbestand aus `MyCommon`). OCR und Suche vorrangig Deutsch, Englisch als zweite Tesseract-Sprache. |
| 49 | Mail-Eingang | Nur von hinterlegten Absenderadressen der Haushaltsmitglieder, geprüft über SPF/DKIM (`Authentication-Results`). Landet privat im Posteingang des Absenders. Anhänge nur aus einer Positivliste (PDF, Bilder, Office). Office-Makros werden markiert, nicht entfernt. Mailtext auf Wunsch als PDF. **Kein ClamAV** vorerst (RAM). |
| 50 | Kommentare | Einfacher Verlauf je Vorgang und je Objekt, ohne @-Erwähnungen. |

### Gemeinsamer Code mit myLife

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 51 | Pakete | **`MyCommon.Catalog`** (Schema, Katalog, Auswahllisten, Feldprüfungen, Ressourcen) und **`MyCommon.Ui`** (Theme, Logo-Komponente, Sprach- und Benutzermenü, Grundlayout, ObjectForm und ObjectDatasheet aus dem Schema, entkoppelt von der myLife-Krypto). |
| 52 | Repository | **`eckis-corner/my-common`**, Pakete über GitHub Packages. Lokal per bedingter `ProjectReference` in `Directory.Build.props`, wenn `../my-common` existiert. |
| 53 | Reihenfolge | **Zuerst wird myLife umgebaut** (Pakete herauslösen, Tests grün, Release myLife 1.2). |
| 54 | Lizenz | **AGPL-3.0** für myDocs und my-common. |
| 55 | Marke | Gemeinsames Theme, **eigenes Logo und eigene Akzentfarbe** je App. |

### Brücke zu myLife

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 56 | Richtung | **myLife zieht.** Im entsperrten myLife-Browser holt die Seite „Abgleich mit myDocs“ über ein **lesendes Token** die markierten Objekte im Klartext über TLS, zeigt die Unterschiede, verschlüsselt und speichert nach Bestätigung. Die Kryptografie bleibt allein in myLife. Nötig: `connect-src` in der CSP von myLife, CORS in myDocs. |
| 57 | Umfang | Markierung je Objekt „In myLife führen“, vorbelegt bei `MyLifeRelevant = true`. Übertragen werden Katalogfelder, Lebenszyklus und zuletzt geprüft/überfällig. Vorgänge, Historie und Notizen bleiben in myDocs. |
| 58 | Dokumente | Nur ausdrücklich markierte, als **feste Kopie** (keine Versionen), Grenze von myLife: 25 MB. |
| 59 | Konflikte | Einbahnstraße myDocs → myLife. Felder aus myDocs sind in myLife nach der Verknüpfung **schreibgeschützt** („gepflegt in myDocs“). |
| 60 | Anstoß | Der Abgleich passiert, wenn der Nutzer myLife öffnet. myDocs merkt sich den letzten Abgleich je Person. Nach 30 Tagen mit offenen Änderungen entsteht der **Vorgang „myLife abgleichen“**. |
| 61 | Erstbefüllung | **Kein Import aus myLife.** myLife hat noch keine echten Daten. Die Einbahnstraße gilt ohne Ausnahme. |
| 62 | Zahlungen | Die vollständige Übersicht führt myDocs, mit Haushaltssicht und dem Filter „gekündigt zum …“. myLife behält seine Übersicht unverändert. Logik über `PaymentDefinition` im Katalog. |
| 63 | Ablageorte | **myDocs führt die Ablageorte**, sie wandern wie andere Objekte nach myLife. (Korrigiert die Ausnahme aus der ersten Fassung von 59.) |
| 64 | Nur in myLife | Wünsche für die Hinterbliebenen, Briefe, Bestattung, Organspende, Checkliste, Notfallzugang des Passwortmanagers, Vertrauenspersonen und Notfallzugang. |

### Oberfläche und Vorgehen

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 65 | Dashboard | 1. Überfällig und diese Woche fällig; 2. Posteingang; 3. Fristen der nächsten 90 Tage; 4. Zahlungen pro Monat und Veränderung zum Vorjahr; 5. Zustand des Bestands (unvollständig, ungeprüft > 12 Monate, myLife-Abgleich offen). Umschalter „Meins“ / „Haushalt“. |
| 66 | Meilensteine | M0 my-common → M1 Grundgerüst → M2 Arbeiten am Bestand → M3 Posteingang und Worker → M4 Desktop-Client → M5 Brücke zu myLife → M6 Komfort. Desktop vor der Brücke. |
| 67 | Echte Daten | Ab M2, nach eigener Abnahme auf der Synology inklusive Test der Rücksicherung. |
| 68 | Dokumentation | Struktur wie myLife; dieses Protokoll ist die Grundlage. |

## Runde 2 (27.11.2026, Start von M0)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 69 | Paketnamen | **`MyCommon.Catalog`** und **`MyCommon.Ui`** bestätigt (zu 51). |
| 70 | Aufteilung M0 | **M0.1** Katalog, **M0.2** Oberfläche. Formular und Datenblatt hängen in myLife eng an `VaultService` und brauchen eigene Abstraktionen. |
| 71 | Katalogtexte | Quelle ist `catalog-texts.json` in MyCommon.Catalog, abrufbar über `CatalogTexts`. myLife übernimmt die Texte mit `tools/resources.py` in seine eigenen Ressourcen (unverändert, damit `mylife-decrypt` und alle Seiten weiterlaufen). |
| 72 | Prüfung | `FieldValues.ValidateFields` und `IsVisible` arbeiten über `IFieldValues`. Die gemeinsamen Angaben prüft jede App selbst (myLife: `VaultValidation`). |
| 73 | GitHub Packages | NuGet verlangt dort auch bei öffentlichen Paketen eine Anmeldung. Apps nutzen `nuget.config` mit Zuordnung `MyCommon.*`; CI und Docker melden sich über `NuGetPackageSourceCredentials_eckiscorner` an. Das Paket muss den Repos myLife und myDocs in den Paket-Einstellungen Lesezugriff für Actions geben. |
| 74 | Umfang MyCommon.Ui | Farbschema mit Akzentfarbe je App (`EckisTheme`, `AppAccent`), Schrift Titillium Web, `CatalogText` (Texte, Datenblatt-Zeilen der Felder) und `CatalogFields` (Formular der Felder eines Typs, Ablageort-Felder über eine Vorlage der App). Die allgemeinen Texte der Feldtypen (Ja/Nein, Verweise, Fehler) gehören zum Katalog. |
| 75 | Bleibt in den Apps | Logo, Sprach- und Benutzermenü, Layout und das CSS. Sie hängen in myLife an Sitzung, Tresor und Kulturdienst. Sie werden herausgelöst, sobald myDocs in M1 eigene Gegenstücke hat und klar ist, was beide wirklich teilen. Die Akzentfarbe von myDocs wird in M1 festgelegt. |

## Runde 3 (27.11.2026, Start von M1)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 76 | Bereiche | myDocs übernimmt die **Bereiche des Katalogs** für Navigation und Übersicht. Die Zusatztypen (7) bekommen neue Bereiche ab 15 im Katalog. Die Bereiche nur für den Notfall (11 Persönliche Wünsche, 12 Checkliste) zeigt myDocs nicht. |
| 77 | Personen | Eigene Tabelle **Personen** für Haushaltsmitglieder und Kinder, mit oder ohne Login; sie tragen Rechte und Zuständigkeit. Der Katalogtyp **Kontakt** bleibt für Außenstehende. Ob Felder wie Versicherungsnehmer später auf Personen verweisen, klärt M2. (Zu 5.) |
| 78 | Dateigröße | **100 MB** je Datei, vom Administrator änderbar. |
| 79 | Akzentfarbe und Logo | **Petrol #1F9E8F** (dunkle Schrift darauf); als Schriftfarbe im hellen Modus #0F6B60. Logo im Stil von myLife: Quadrat mit zwei Blättern, Zeilen in Petrol, Schriftzug „my“ im Akzent und „Docs“ in der Textfarbe. |

## Runde 4 (27.11.2026, M1.2 Einrichtung und Anmeldung)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 80 | Einrichtung | Wie myLife mit **Einrichtungscode** aus dem Container-Protokoll, neu bei jedem Start, bis ein Administrator mit bestätigtem zweitem Faktor existiert. Drei Schritte: Code und Konto, Authenticator-App (QR-Code im Browser), **10 Wiederherstellungscodes**. Ein abgebrochener Versuch ohne zweiten Faktor wird beim nächsten ersetzt. |
| 81 | Zweiter Faktor | **Pflicht für jedes Konto.** Ein Konto ohne zweiten Faktor kann sich nicht anmelden. TOTP nach RFC 6238 (±30 Sekunden), **jeder Code gilt nur einmal** (eigener Token-Provider statt des Standards von Identity). Statt Code geht ein Wiederherstellungscode, jeder einmal. Passkeys folgen mit M1.2b. |
| 82 | Geheimnisse | TOTP-Schlüssel und Wiederherstellungscodes liegen **mit ASP.NET Data Protection verschlüsselt** in der Datenbank (Schlüssel in `data/keys`). Passwörter hasht Identity (PBKDF2). |
| 83 | Sitzung | Cookie `mydocs.session` (HttpOnly, SameSite=Strict, Secure), 30 Minuten gleitend. Zwischen Passwort und zweitem Faktor das Cookie `mydocs.2fa`, 5 Minuten. Sperre nach 5 Fehlversuchen für 15 Minuten, Rate-Limit 30 Anfragen je Minute und IP an Einrichtung und Anmeldung. Unbekannte Adressen antworten gleich und gleich langsam wie falsche Passwörter. |
| 84 | Datenbank-Namen | snake_case über EFCore.NamingConventions; die Tabellen von Identity heißen `users`, `roles`, `user_tokens` usw. Identity-Schema Version 3 (mit `user_passkeys`). |

## Runde 5 (27.11.2026, M1.3 Benutzer, Personen, Haushalt)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 85 | Reihenfolge | M1.3 vor den Passkeys (M1.2b); für den Anfang reicht TOTP. |
| 86 | Neues Konto | Der Administrator gibt Name, E-Mail-Adresse und Rolle ein. myDocs erzeugt einen **Aktivierungslink** `/activate#<Token>`: 256 Bit, nur als SHA-256 gespeichert, **einmal gültig, 7 Tage**. Das Token steht hinter `#` und landet damit in keinem Server-Protokoll. Bis zum Mailversand gibt der Administrator den Link selbst weiter. Über den Link legt die Person Passwort, Authenticator-App und Wiederherstellungscodes fest. |
| 87 | Rollen | Identity-Rollen `member` und `guest` für den Haushalt (32), dazu `admin` als Zusatzrecht. **Administratoren sind immer Mitglied.** Lesen dürfen alle Angemeldeten, ändern nur Mitglieder (Policy `member`). |
| 88 | Verwaltung | Der Administrator ändert Name, Rolle und Admin-Recht, **sperrt und entsperrt** und **setzt den Zugang zurück** (Passwort, zweiter Faktor und Wiederherstellungscodes entfallen, neuer Aktivierungslink). Das eigene Konto lässt sich weder sperren, zurücksetzen noch herabstufen; der letzte aktive Administrator bleibt immer erhalten. Neue Rechte, Sperre und Zurücksetzen beenden laufende Sitzungen nach spätestens einer Minute (Security Stamp). Löschen von Konten folgt, wenn es Objekte gibt. |
| 89 | Personen | Tabelle `persons` (Name, Geburtsdatum, Notiz, optional Konto). Jedes Konto ist genau eine Person, ihr Name ist der des Kontos. Mitglieder legen Personen ohne Konto an, ändern und entfernen sie (Papierkorb-Kennzeichen). Personen mit Konto lassen sich nicht entfernen. |
| 90 | Aktualisierung | Die Migration `Household` macht bestehende Administratoren zu Mitgliedern und legt für jedes Konto eine Person an. |

## Runde 6 (27.11.2026, M1.4 Objekte)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 91 | Inhalt eines Objekts | Typ aus dem Katalog, Titel, Felder als `jsonb` in kanonischer Form, Ablageorte (Verweis und Name wie myLife), Notizen, Ablaufdatum. Nicht in myDocs: die Typen der Bereiche 11 und 12 und das eigene Datenblatt `profile` (Personen führt myDocs selbst). Verknüpfungen entstehen über die Verweisfelder des Katalogs und werden im Datenblatt in beide Richtungen gezeigt; freie Verknüpfungen und Zusatzfelder kommen bei Bedarf später. |
| 92 | Rechte | Geprüft in jeder Abfrage (26). Haushaltsobjekte sehen alle Angemeldeten, ändern nur Mitglieder. Private Objekte sieht und ändert der Eigentümer, dazu wer eine Freigabe hat (lesen oder bearbeiten). Fremde private Objekte erscheinen nirgends, auch nicht in Listen, Historie oder Papierkorb. Anlegen dürfen nur Mitglieder, privat nur für sich selbst. |
| 93 | Eigentum | Privat → Haushalt durch den Eigentümer. Haushalt → privat nur durch die zuständige Person und nur für sich selbst (zu 34). Wer nur eine Freigabe hat, ändert das Eigentum nicht und löscht nicht. Im Haushalt gibt es keine Freigaben; sie entfallen beim Wechsel. |
| 94 | Gleichzeitige Änderungen | Version über `xmin` von PostgreSQL. Wer auf einem veralteten Stand speichert, bekommt einen Konflikt (409) statt die Änderung des anderen zu überschreiben. |
| 95 | Historie und Papierkorb | Jede Änderung von Titel, Feldern, Notizen, Ablaufdatum, Eigentum und Zuständigkeit landet mit Wer und Wann in `object_history`, ebenso Löschen und Wiederherstellen. Gelöschte Objekte liegen im Papierkorb, bis jemand mit Verwaltungsrecht sie wiederherstellt; das endgültige Leeren nach 30 Tagen kommt mit M1.7. |
| 96 | Admin-Einsicht | Wandert nach **M1.7**, weil jeder Zugriff im Audit-Log des Eigentümers erscheinen soll (31) und das Audit-Log mit M1.7 kommt. Bis dahin sieht auch der Administrator fremde private Objekte nicht. |

## Runde 7 (27.11.2026, M1.5 Dokumente)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 97 | Server-Hauptschlüssel | 32 Byte in `data/keys/master.key` (Rechte 600), angelegt beim ersten Start. Daraus per HKDF ein Schlüssel zum Verpacken der Dateischlüssel und einer für die Dateinamen. Ausdruck als 24 Wörter und Sicherung folgen mit M1.7 (46). |
| 98 | Verschlüsselung | Jede Datei hat einen eigenen Zufallsschlüssel, verpackt mit dem Hauptschlüssel (AES-256-GCM). Inhalt in Blöcken von 1 MiB mit AES-256-GCM, Nonce aus der Blocknummer, letzter Block in der AAD markiert (Format `MDB1`). Klartext liegt nie auf der Platte: Uploads werden beim Lesen verschlüsselt, Downloads beim Senden entschlüsselt. |
| 99 | Dateinamen und Duplikate | Dateiname ist der HMAC-SHA-256 des Klartexts (`files/ab/ab…`). Gleicher Inhalt liegt nur einmal da (Referenzzähler); ohne Hauptschlüssel lässt sich nicht prüfen, ob eine bekannte Datei vorhanden ist (ändert 22: HMAC statt reinem SHA-256). |
| 100 | Dokumente und Rechte | Dokument mit Titel, Datum, Notiz und unveränderlichen Versionen. Zuordnung zu einem oder mehreren Objekten, mindestens einem. Rechte erbt das Dokument von seinen Objekten (33): Wer eines sieht, sieht und lädt herunter; wer eines bearbeiten darf, lädt Versionen hoch, ändert die Angaben, ordnet zu und löscht. Zuordnen nur zu Objekten, die man selbst bearbeiten darf. |
| 101 | Vorschau | Direkt im Browser nur PDF, PNG, JPEG, GIF und WebP. Alles andere, vor allem SVG und HTML, nur als Download mit `application/octet-stream`. Office-Vorschau kommt mit M3 (Worker). Grenze 100 MB je Datei (78) gilt im Browser und auf dem Server. |

## Runde 8 (27.11.2026, M1.6 Suche)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 102 | Suchtext | Der Server berechnet beim Speichern je Objekt und Dokument einen Suchtext: Titel, Art (de und en), alle Feldwerte, Auswahlwerte mit deutscher und englischer Bezeichnung, IBANs auch gruppiert, Zahlen auch mit Komma, Notizen; bei Dokumenten Titel, Notiz und alle Dateinamen. Den Inhalt der Dokumente durchsucht erst die OCR in M3. Fehlende Suchtexte berechnet der Server beim Start nach. |
| 103 | Verfahren | PostgreSQL-Volltext mit Konfiguration `german` (Wortstämme, gespeicherte Spalte `search_vector`, GIN-Index), dazu `ILIKE` für Teilwörter und `word_similarity` aus `pg_trgm` (> 0,5) für Tippfehler, beide über einen GIN-Trigramm-Index. Rangfolge aus `ts_rank` plus Ähnlichkeit, höchstens 50 Treffer. Mindestens zwei Zeichen. |
| 104 | Rechte und Oberfläche | Die Rechte stecken in der Abfrage (26); Dokumente nur über sichtbare, nicht gelöschte Objekte. Suchfeld in der Kopfzeile, Seite „Suche“ mit Treffern und der Zeile, in der der Begriff vorkommt. Ein Dokument-Treffer führt zu seinem Objekt. |

## Runde 9 (27.11.2026, M1.7a Protokoll, Admin-Einsicht, Papierkorb)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 105 | Aufteilung M1.7 | **M1.7a** Protokoll, Admin-Einsicht, Papierkorb; **M1.7b** Sicherung, `restore`, Hauptschlüssel als Ausdruck, Installationsanleitung. |
| 106 | Was protokolliert wird | Anmelden, fehlgeschlagene Anmeldung (Passwort, Code, Sperre), Abmelden, Einrichtung, Aktivierung, alle Aktionen der Benutzerverwaltung; Anlegen, Ändern (mit den geänderten Feldern, ohne Werte), Löschen, Wiederherstellen und Freigeben von Einträgen; Hochladen, neue Version, Öffnen, Löschen und Wiederherstellen von Dokumenten; Leeren des Papierkorbs. **Ansehen** nur, wenn jemand einen fremden privaten Eintrag öffnet (Freigabe oder Admin-Einsicht); jeden Blick auf Haushaltseinträge zu speichern, machte das Protokoll unbrauchbar. Titel werden mitgeschrieben, Inhalte nicht. IP gekürzt (IPv4 ohne letztes Byte, IPv6 auf /48). |
| 107 | Wer was sieht | Jede Person: eigene Aktionen und alles, was andere mit ihren privaten Einträgen und Dokumenten tun, Seite „Protokoll“ im Benutzermenü. Administrator: gesamtes Protokoll unter Verwaltung. |
| 108 | Admin-Einsicht | Umsetzung von 31: Schalter im Benutzermenü mit Rückfrage, deutliches Band „Admin-Einsicht aktiv“, gilt bis zum Neuladen oder Abmelden. Der Client schickt dann `X-MyDocs-Admin-View: 1`; ohne Rolle Administrator ist der Header wirkungslos. In der Admin-Einsicht sieht der Administrator alle Einträge, Dokumente und Suchtreffer, **ändert aber nichts**. Jeder Zugriff auf einen fremden privaten Eintrag, auch in Listen und Suche, erscheint als „Admin-Einsicht“ im Protokoll des Eigentümers. |
| 109 | Papierkorb leeren | Hintergrunddienst einmal täglich: Einträge und Dokumente, die länger als 30 Tage gelöscht sind, sowie Dokumente ohne Eintrag verschwinden endgültig, mit Versionen, Freigaben und Historie. Die verschlüsselte Datei wird erst gelöscht, wenn keine Version mehr auf sie verweist. Die Einträge im Protokoll bleiben. |

## Runde 10 (27.11.2026, M1.7b Sicherung und Betrieb)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 110 | Sicherung | Übernommen von myLife: täglich zur Uhrzeit (Standard 3 Uhr) eine Sicherung `mydocs-<Datum>-<Uhrzeit>.mdbak` in `data/app/backup`, Format `MYDOCSBK` (AES-256-GCM in 1-MiB-Blöcken, Schlüssel per HKDF aus `MYDOCS_BACKUP_KEY` und einem Salz je Sicherung). Inhalt: Datenbank als Schnappschuss (`COPY … FORMAT binary` in REPEATABLE READ), der Ordner `keys` mit Data Protection und Hauptschlüssel, die verschlüsselten Dateien. Generationen 7 Tage, 4 Wochen, 6 Monate. Einstellungen bis zur Einstellungsseite über Umgebungsvariablen. Seite „Sicherung“ mit Status und „Jetzt sichern“. |
| 111 | Rücksicherung | `docker compose run --rm app restore <Datei> --confirm` bei gestoppter App: Schema neu, Migrationen bis zum Stand der Sicherung, Tabellen leeren (Migrationen legen auch Daten an), Daten per `COPY`, Dateien und Schlüssel zurück, danach die übrigen Migrationen. Der Kontext für die Rücksicherung entsteht mit denselben Einstellungen wie in der App (`MyDocsDbContextFactory`). |
| 112 | Hauptschlüssel als Ausdruck | **Verwaltung**, Reiter **Sicherung** (zuvor eine eigene Seite „Sicherung“, 244; `/admin/backup` leitet dorthin weiter): Der Administrator gibt einen frischen Code seiner Authenticator-App ein und sieht den Hauptschlüssel als **24 Wörter** (BIP-39, Wortliste wie myLife) zum Drucken; die Anzeige steht im Protokoll. Zurückschreiben: `master-key restore "<24 Wörter>" --confirm`. |
| 113 | Betrieb | Installationsanleitung `docs/betrieb/installation.md` (Port 8090, `client_max_body_size 110m`, eigener Projektordner neben myLife) und Abnahme-Checkliste `docs/betrieb/abnahme.md`. |

## Runde 11 (27.11.2026, M1.2b Passkeys)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 114 | Passkeys | Mit den Passkeys von ASP.NET Core Identity 10 (kein Fido2NetLib). Ein Passkey **ersetzt nach dem Passwort den Code** der Authenticator-App (wie myLife); passwortloses Anmelden gibt es nicht. Registrieren und Entfernen unter Benutzermenü → Sicherheit; dort steht auch, wie viele Wiederherstellungscodes übrig sind. Der Ursprung wird gegen den `Origin`-Header geprüft, den Browser bei POST mitschicken. |
| 115 | Schritt nach dem Passwort | Identity legt den Zustand der Passkey-Zeremonie im Zwischen-Cookie ab und verliert dabei den Benutzer aus dem Passwort-Schritt. myDocs hält ihn in einem eigenen, signierten Cookie (`mydocs.passkey-step`, Data Protection, 5 Minuten, nur für `/api/auth`) fest; der Passkey muss zu genau diesem Konto gehören. Ein fehlgeschlagener Passkey zählt als Fehlversuch für die Sperre. |

## Runde 12 (27.11.2026, M2.1 Lebenszyklus, Vorgänge, Kommentare)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 116 | Aufteilung M2 | **M2.1** Lebenszyklus, Vorgänge, Kommentare; **M2.2** Prüfregeln, Wiedervorlage, Eskalation; **M2.3** Dashboard; **M2.4** Mail, ntfy, tägliche Zusammenfassung und Einstellungsseite. |
| 117 | Ort der Regeln | Lebenszyklus-Muster, Folgevorgänge und Prüfregeln stehen vorerst in myDocs (`Lifecycle`, `FollowUps`), nicht in `MyCommon.Catalog` (abweichend von 9 und 13). myLife braucht sie erst für den Abgleich in M5; vorher ziehen sie nach my-common um. |
| 118 | Lebenszyklus | Muster je Typ wie in objekttypen.md, Abschnitt 3; Typen ohne Muster (Kontakt, Ablageort, Persönliche Daten, Steuern …) haben keinen Zustand. Neue Einträge starten in *aktiv*, *gültig* bzw. *vorhanden*. Wechsel von Hand nur entlang des Musters, Zurücknehmen eingeschlossen (gekündigt → aktiv, archiviert → beendet). *gekündigt*, *beendet* und *abgegeben* brauchen ein Datum, *ersetzt* einen Nachfolger derselben Art. *läuft ab* und *abgelaufen* setzt nur der Dienst (M2.2). Archivierte Einträge verschwinden aus den Listen (Schalter „Archiv“ in der API), die Suche findet sie. Bestehende Einträge bekommen per Migration ihren Anfangszustand. |
| 119 | Folgevorgänge | gekündigt → „Kündigungsbestätigung ablegen“ (14 Tage); beendet → „Letzte Abrechnung prüfen“ und „Lastschrift prüfen“ (30 Tage); läuft ab → Frist „Verlängern oder ersetzen?“; abgelaufen → „Ersatz anlegen“ (7 Tage); abgegeben → „Zugehörige Verträge prüfen“ mit allen Einträgen, die per Verweisfeld hierher zeigen. Zuständig ist die zuständige Person des Eintrags. Ein noch offener Vorgang derselben Regel am selben Eintrag wird nicht verdoppelt. Titel automatischer Vorgänge erscheinen in der Sprache des Lesers. |
| 120 | Vorgänge und Kommentare | Vorgang mit Art, Titel, Notiz, Zuständigkeit (Person mit Konto), Fälligkeit, Priorität, Status und Einträgen (0..n). Sichtbar ist ein Vorgang nur, wenn **alle** seine Einträge sichtbar sind; ohne Eintrag gehört er dem Haushalt. Ändern darf, wer einen seiner Einträge bearbeiten darf, bzw. Mitglieder. „Wartet auf Dritte“ nur mit Datum in der Zukunft; Prüfung und Frist nur mit Ergebnis erledigt; Erledigtes lässt sich wieder öffnen. Seite „Vorgänge“ mit „Meine“/„Haushalt“, Abschnitt „Vorgänge“ und „Kommentare“ auf der Objektseite. Eigene Kommentare lassen sich löschen. |

## Runde 13 (27.11.2026, M2.2 Wiedervorlage)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 121 | Prüfintervalle | Vorschlag aus objekttypen.md übernommen: Versicherung 12 Monate, Vertrag/Abo 6, Kredit 12, Bankkonto und Depot 12, Urkunde 24; alle anderen Typen ohne regelmäßige Prüfung. Gerechnet ab der letzten Prüfung, sonst ab dem Anlegen. Je Eintrag eigenes Intervall (0 = keine Prüfung) und fester nächster Termin. Knopf „Jetzt prüfen“. |
| 122 | Fristen aus Feldern | Versicherung: Hauptfälligkeit minus Kündigungsfrist, Vorgang 6 Wochen vorher. Vertrag: Ablaufdatum minus Kündigungsfrist, 4 Wochen vorher. Kredit: Ablaufdatum, 6 Monate vorher. Hauptfälligkeit und Kündigungsfrist sind im Katalog Freitext; gelesen werden „01.01.“, „1.1.2027“, „1. Januar“, ISO-Datum und „3 Monate“, „6 Wochen“, „30 Tage“ (auch Englisch). Was sich nicht lesen lässt, ergibt keine Frist. Eine Frist erzeugt je Termin genau einen Vorgang. |
| 123 | Ablauf | Einträge mit dem Muster „Gültigkeit“ wechseln 3 Monate vor dem Ablaufdatum auf *läuft ab*, am Ablaufdatum auf *abgelaufen*, jeweils mit Folgevorgang und Eintrag in der Historie. |
| 124 | Eskalation | Der Dienst läuft alle 15 Minuten und ist idempotent. Stufe 1 am Fälligkeitstag, 2 nach 7 Tagen, 3 nach 14 Tagen; eine Prüfung in Stufe 3 setzt „überfällig seit“ am Eintrag. Die Benachrichtigung zu den Stufen kommt mit M2.4. „Wartet auf Dritte“ kommt am Datum wieder, mit Kommentar. |
| 125 | Abschluss und Zurückstellen | Prüfung und Frist schließen nur mit Ergebnis; das setzt „zuletzt geprüft“, löscht „überfällig“ und (bei Prüfungen) einen festen Termin. Zurückstellen bis höchstens 30 Tage voraus und nur mit Begründung, die als Kommentar am Vorgang steht; die Eskalation beginnt neu, die Zahl der Rückstellungen bleibt sichtbar. |

## Runde 14 (27.11.2026, M2.3 Startseite)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 126 | Blöcke der Startseite | Oben ein Umschalter „Meins“/„Haushalt“, darunter fünf Blöcke: (1) überfällig und bis Sonntag fällig, (2) Fristen der nächsten 90 Tage aus Frist-Vorgängen, Ablaufdaten und dem Vertragsende nach Kündigung, (3) regelmäßige Zahlungen als Summe je Monat und je Bereich, (4) Posteingang, (5) Zustand des Bestands: fehlende Pflicht- und empfohlene Angaben, seit über 12 Monaten nicht geprüft, offene Abgleiche mit myLife. Darunter wie bisher die Bereiche. Listen zeigen höchstens 20 Einträge, die Zahlen gelten für alle. |
| 127 | Meins | „Meins“ heißt: Vorgänge, für die ich zuständig bin, und Einträge, bei denen ich zuständig oder Eigentümer bin. „Haushalt“ zeigt alles, was ich sehen darf; private Einträge anderer zählen nie mit, auch nicht in den Summen. Vorgänge, die auf Dritte warten, erscheinen erst wieder an ihrem Datum. |
| 128 | Zahlungen | Umgerechnet auf den Monat: monatlich ×1, vierteljährlich ÷3, halbjährlich ÷6, jährlich ÷12; nur aktive Einträge. Die Veränderung zum Vorjahr folgt, sobald es eine Historie der Beträge gibt. Posteingang zeigt bis M3 null, der Abgleich mit myLife bis M5. Fällt die Übersicht aus, bleiben die Bereiche nutzbar. |

## Runde 15 (27.11.2026, M2.4 Benachrichtigungen und Einstellungen)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 129 | Einstellungsseite | **Verwaltung → Einstellungen**: Adresse der Instanz, SMTP (eigenes Konto, getrennt von myLife), ntfy, größte Datei, Uhrzeit und Generationen der Sicherung. Gespeichert in `system_settings`, SMTP-Passwort und ntfy-Token mit Data Protection verschlüsselt; sie gehen nie an den Browser. Bis zum ersten Speichern gelten die Umgebungsvariablen. Die Dateigröße lässt sich nur bis zur Grenze aus der Umgebung einstellen, weil diese beim Start die Größe der Anfragen festlegt (Nginx: 110m). Der Sicherungsschlüssel bleibt in der `.env`. Die Knöpfe zum Testen speichern zuerst und senden sofort, damit ein Fehler gleich zu sehen ist. |
| 130 | Mail-Outbox | Wie myLife: Die Mail wird in derselben Transaktion wie ihr Anlass gespeichert und im Hintergrund verschickt. Bei Fehlern wiederholt myDocs mit wachsendem Abstand (1 Minute bis 1 Tag, 10 Versuche, gut zwei Tage) und gibt dann auf, mit Eintrag „Mail nicht zustellbar“ im Protokoll. Die Parameter liegen verschlüsselt und werden nach dem Versand gelöscht. Die Texte stehen in den Sprachdateien der Oberfläche (`Mail_*`), die Sprache gilt je Konto. |
| 131 | Eigene Benachrichtigungen | **Benutzermenü → Benachrichtigungen**: Sprache der Mails, Zusammenfassung an oder aus und ihre Stunde, dazu ein eigenes ntfy-Thema (Knopf „Zufällig“). Voreingestellt ist 7 Uhr, auch für bestehende Konten; neue Konten bekommen Deutsch. |
| 132 | Tägliche Zusammenfassung | Einmal am Tag ab der gewählten Stunde in Ortszeit (`TZ`), geprüft alle 5 Minuten. Inhalt: eigene Vorgänge und, für Mitglieder, Vorgänge ohne Zuständigen, jeweils überfällig oder in den nächsten 7 Tagen fällig; dazu Vorgänge anderer ab Stufe 2, also seit 7 Tagen überfällig (14). Vorgänge, die auf Dritte warten, fehlen. Ist nichts fällig, kommt keine Mail. Mails nennen die Titel von Vorgang und Eintrag, aber keine Feldwerte und keine Dokumente. |
| 133 | Sofort bei Stufe 3 | Erreicht ein Vorgang Stufe 3 (14 Tage überfällig), geht sofort eine Mail und eine Push-Nachricht an alle Mitglieder mit Konto, die ihn sehen dürfen. Bei privaten Einträgen sind das nur der Eigentümer und wer eine Freigabe hat. Gäste bekommen nichts. Je Vorgang nur einmal. |
| 134 | ntfy | Push-Nachrichten enthalten nur Zahlen und einen Link, keine Titel: Wer den Namen eines Themas kennt, kann es lesen. Ein Fehler beim Push landet im Protokoll des Containers und wird nicht wiederholt. |
| 135 | Aktivierung per Mail | Ist SMTP eingerichtet, geht der Aktivierungslink beim Anlegen und beim Zurücksetzen zusätzlich per Mail an das Konto (86); der Administrator sieht ihn weiterhin. Der Link beginnt mit der Adresse der Instanz, ohne sie mit der Adresse der Anfrage. |

## Runde 16 (28.11.2026, M3.1 Worker und M3.2 Volltext)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 136 | Worker ohne Schlüssel | `mydocs-worker` ist **zustandslos**: keine Datenbank, kein Volume, kein Hauptschlüssel. Die App liest den Auftrag aus der Tabelle, entschlüsselt die Datei beim Senden und schickt sie per HTTP an den Worker, der PDF, Text oder Vorschaubild zurückgibt; die App verschlüsselt die Antwort beim Lesen. Ändert 24 und die Architektur (dort holte der Worker selbst aus der Tabelle): So bleibt der Hauptschlüssel allein in der App. Der Worker hängt nur im internen Netz `worker` (`internal: true`) und erreicht das Internet nicht, damit Office-Dateien nichts nachladen. Dateisystem nur lesbar, Arbeitsdateien im tmpfs `/tmp` (768 MB), Speicher 1,5 GB (43). Eine Datei gleichzeitig. Ohne `MyDocs__WorkerUrl` werden Dokumente gespeichert, aber nicht verarbeitet. |
| 137 | Aufträge je Inhalt | Ein Auftrag, ein Text und die Ableitungen gehören zum **Inhalt** (Blob), nicht zur Version: Dieselbe Datei wird nur einmal verarbeitet, ihr Text steht sofort bei jedem weiteren Dokument. Ableitungen sind selbst verschlüsselte Blobs mit Referenzzähler; leert der Papierkorb einen Inhalt, verschwinden Ableitungen, Text und Auftrag mit. Die Migration stellt alle vorhandenen Dokumente in die Warteschlange. |
| 138 | Ablauf | Die Art erkennt die App an den ersten Bytes (PDF, JPEG, PNG, TIFF; Office als Zip/OLE nur mit passender Endung; RTF; Text nur als .txt/.csv/.md), nicht am Typ des Browsers. **PDF:** hat es Text (mindestens 30 Buchstaben je Seite), bleibt es, wie es ist; sonst OCR. **Bild:** img2pdf auf A4, dann OCR; scheitert die Erkennung, bleibt das Bild-PDF ohne Text. **Office und Text:** LibreOffice zu PDF. OCR mit OCRmyPDF: Deutsch und Englisch, Seiten drehen, gerade richten, kleine Bilder auf 300 dpi, Seiten mit Text bleiben unberührt, Ausgabe PDF/A. Danach Text (pdftotext) und Vorschaubild der ersten Seite (480 Pixel). Andere Dateien werden nur gespeichert. **Das Original bleibt immer**, der Download liefert es. |
| 139 | Fehler | Lehnt der Worker einen Schritt ab (Werkzeug mit Fehler, Zeit überschritten: OCR 30, Office 5 Minuten), geht es mit den übrigen Schritten weiter; der Fehler steht am Auftrag, ohne Inhalt der Datei. Ist der Worker nicht erreichbar, kommt der Auftrag nach 1, 10, 60 Minuten, 6 Stunden und 1 Tag wieder und gilt nach 6 Versuchen als fehlgeschlagen. **Verwaltung → Verarbeitung** zeigt, ob der Worker bereit ist, und die Zahl der wartenden, fertigen und fehlgeschlagenen Aufträge, ohne Dateinamen; ein Knopf verarbeitet die fehlgeschlagenen neu. |
| 140 | Vorschau | Neue Endpunkte `preview` und `thumbnail`. Die Vorschau zeigt das PDF aus dem Worker (Office, Scans mit Textebene), sonst das Original, wenn es in den sicheren Typen steht (101). Öffnen der Vorschau steht wie der Download im Protokoll. Vorschaubilder erscheinen in der Liste der Dokumente; sie stehen wie Listen nicht im Protokoll. Solange ein Dokument wartet, steht „Wird verarbeitet …“ daneben. |
| 141 | Volltext über den Inhalt | Der erkannte Text der **aktuellen Version** steht in `documents.content_text` (höchstens 300 000 Zeichen, etwa 100 Seiten) mit eigenem Volltextindex (`german`) und Trigramm-Index. Die Suche findet ihn über Wortstämme und Teilwörter; die Tippfehler-Ähnlichkeit gilt nur für Titel, Angaben und Dateinamen, weil sie jeden langen Text ganz lesen müsste. Er zählt in der Rangfolge halb so viel wie die Angaben. Als Fundstelle zeigt die Suche das erste Vorkommen mit etwas Umgebung. Die Rechte gelten wie bisher in der Abfrage (26). |

## Runde 17 (28.11.2026, M3.3 Posteingang)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 142 | Wem der Posteingang gehört | Jedes Mitglied hat einen **privaten** Posteingang, dazu gibt es einen des **Haushalts**. Den privaten sieht und bearbeitet nur seine Person, den des Haushalts jedes Mitglied; Gäste haben keinen. Die Admin-Einsicht gilt hier nicht, weil noch nichts einem Eintrag gehört. Hochladen ohne Eintrag geht in den eigenen Posteingang (Schalter „In den Posteingang des Haushalts“), Kamera ebenso, Mail in den des Absenders (49), der Scan-Ordner je nach Unterordner (M3.5). Die Suche findet Dokumente im eigenen und im gemeinsamen Posteingang; die Startseite zählt bei „Meins“ den eigenen, bei „Haushalt“ beide. |
| 143 | Fällig | Liegt das älteste Dokument eines Posteingangs länger als **7 Tage** (schließt „X Tage“ aus 20), legt die Wiedervorlage einen Vorgang „Posteingang abarbeiten“ an, einen je Posteingang, zuständig ist seine Person bzw. niemand beim Haushalt. Er eskaliert wie jeder Vorgang und schließt sich selbst, sobald der Posteingang leer ist. Den Vorgang zu einem privaten Posteingang sieht nur seine Person, auch in Zusammenfassung und Eskalation. |
| 144 | Zuordnen | Titel, **Dokumentart** (Rechnung, Schreiben, Vertrag, Police, Bescheid, Abrechnung/Kontoauszug, Kündigung/Bestätigung, Urkunde/Nachweis, Beleg, Gehaltsabrechnung, Sonstiges), Datum und **mindestens ein Eintrag**, den die Person bearbeiten darf; auf Wunsch ein Vorgang dazu (Art „Aufgabe“, zuständig ist, wer zuordnet, verknüpft mit denselben Einträgen). Danach gelten die Rechte der Einträge (100); das Protokoll des Eigentümers zeigt „Dokument zugeordnet“. Die Dokumentart lässt sich auch an jedem Dokument ändern. Der Typ „Korrespondenz“ für Dokumente ohne passenden Eintrag (21) kommt mit den Zusatztypen; bis dahin braucht jedes Dokument einen bestehenden Eintrag. |
| 145 | Weitergeben, verwerfen | Ein privates Dokument gibt seine Person an den Haushalt; eines aus dem Haushalt übernimmt jedes Mitglied für sich. **Verwerfen** legt es in den Papierkorb: 30 Tage unter „Verworfene“ mit „Zurückholen“, dann endgültig gelöscht. Dokumente im Posteingang leert der Papierkorb nicht, obwohl sie keinen Eintrag haben. |

## Runde 18 (28.11.2026, M3.4 Kamera)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 146 | Kamera | Seite **Posteingang → Kamera** (`/inbox/camera`): „Seite fotografieren“ öffnet am Handy die Rückkamera (`capture="environment"`), „Fotos wählen“ nimmt vorhandene Bilder. Jede Seite lässt sich verschieben, in 90-Grad-Schritten drehen und an jedem Rand um bis zu 45 % grob zuschneiden. Der Browser gibt jede Seite als JPEG aus (längere Kante höchstens 3000 Pixel, Qualität 0,85); die Bilder bleiben bis dahin nur im Speicher des Browsers. Der **Server baut daraus das PDF** selbst, ohne die Bilder neu zu kodieren, jede Seite so groß, dass sie in A4 passt; das ist das Original. Gerade richten, Drehen nach Text und OCR macht der Worker wie bei jedem Scan (138). Höchstens 50 Seiten, zusammen höchstens so groß wie eine Datei (78); nur Graustufen- und RGB-JPEG. Das Dokument heißt „Kamera <Datum> <Uhrzeit>“ und landet im eigenen Posteingang oder, per Schalter, in dem des Haushalts. |

## Runde 19 (28.11.2026, M3.5 Scan-Ordner)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 147 | Scan-Ordner | Ein Ordner der Synology wird als `/scan` eingebunden (`MYDOCS_SCAN_DIR`) und alle 30 Sekunden durchgesehen. Dateien **direkt darin** kommen in den Posteingang des **Haushalts**; ein **Unterordner, der wie die E-Mail-Adresse eines Kontos heißt**, geht in dessen privaten Posteingang (Groß- und Kleinschreibung egal). So bekommt jede Person am Scanner ein eigenes Ziel, ohne Einstellung in myDocs. Übernommen wird eine Datei, wenn Größe und Änderungszeit bei zwei Durchläufen gleich sind; danach **wird sie gelöscht**, damit kein Klartext liegen bleibt. Nur PDF und Bilder (JPEG, PNG, TIFF), erkannt am Inhalt, bis zur größten Datei (78); anderes kommt nach `_fehler`. Unbekannte Unterordner, versteckte Dateien und die Ordner der Synology (`@eaDir`, `#recycle`) bleiben unberührt. Lässt sich eine übernommene Datei nicht löschen, steht das im Protokoll des Containers und sie wird nicht ein zweites Mal übernommen. Der Papierkorb der Freigabe muss aus sein. |

## Runde 20 (28.11.2026, M3.6 Mail-Eingang)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 148 | Postfach | Ein **eigenes IMAP-Postfach** für myDocs (Verwaltung → Mail-Eingang), Passwort mit Data Protection verschlüsselt wie bei SMTP. Abruf alle 2 Minuten, höchstens 20 Mails je Durchlauf, Mails über 50 MB werden nicht geladen (Speicher der App). Jede Mail wandert danach in den Ordner **„myDocs-verarbeitet“** oder **„myDocs-abgelehnt“** neben dem Eingangsordner. Ein Hash der Message-ID verhindert, dass eine Mail nach einem Abbruch zweimal übernommen wird. Knopf „Speichern und Postfach testen“. Die Adresse steht unter Benachrichtigungen, damit jede Person weiß, wohin sie weiterleitet. |
| 149 | Absender | Angenommen wird nur ein einziger Absender, der die **Anmeldeadresse** eines aktiven Mitglieds ist oder eine seiner bis zu **5 weiteren Absenderadressen** (Benutzermenü → Benachrichtigungen; jede gehört zu höchstens einem Konto). Gäste und gesperrte Konten nicht. Geprüft wird der **oberste `Authentication-Results`-Header** (ihn setzt der eigene Mailserver beim Empfang) bzw., wenn eine Kennung (authserv-id) eingestellt ist, der oberste mit dieser Kennung; ältere oder untergeschobene Header zählen nicht. Bestanden ist `dmarc=pass` oder `dkim=pass` bzw. `spf=pass` mit einer Domain, die zum Absender passt (gleich oder Subdomain). Eine abgelehnte Mail steht mit Grund als „Mail abgelehnt“ im Protokoll der Person, sonst nur im Protokoll des Administrators. |
| 150 | Anhänge | Jeder Anhang aus der **Positivliste** wird ein eigenes Dokument im **privaten Posteingang** des Absenders: PDF; JPEG, PNG, TIFF, GIF, WebP, HEIC; doc/docx/docm, xls/xlsx/xlsm, ppt/pptx/pptm, odt/ods/odp, rtf, txt, csv. Der Inhalt muss zur Endung passen (ein „PDF“ mit HTML darin fällt heraus). Bilder der Signatur (eingebettet mit Content-ID) zählen nicht. Alles andere und zu Große werden übergangen, nie HTML, SVG oder Programme. Titel aus dem Dateinamen, Herkunft „Absender · Betreff“. |
| 151 | Makros und Mailtext | Office-Dateien mit Makros (Endung auf m, `vbaProject.bin`, VBA-Projekt in alten Formaten, Basic-Bibliothek in ODF) werden **markiert, nicht verändert**: „Enthält Makros“ am Dokument und im Posteingang. Der Worker führt keine Makros aus und hat kein Internet. Ohne brauchbaren Anhang, oder immer, wenn die Person es einschaltet, wird der **Mailtext** ein Dokument: Textdatei mit Von, An, Datum und Betreff, HTML ohne Skripte, Stile und Bilder, damit nichts nachgeladen wird. Die Vorschau als PDF erzeugt der Worker (so ist „Mailtext als PDF“ aus 49 umgesetzt; das Original bleibt Text). |

## Runde 21 (28.11.2026, M4.1 Anmeldung des Desktop-Clients)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 152 | Ablauf der Anmeldung | Umsetzung von 41 nach RFC 8252: Der Client öffnet im Systembrowser `/device/authorize` mit einer Loopback-Adresse (`http://127.0.0.1:<zufälliger Port>/callback`), PKCE (nur S256) und State. Die Person meldet sich dort wie immer an (Passwort und zweiter Faktor) und klickt **Erlauben**; der Code (2 Minuten, einmal gültig, auch nach einem Fehlversuch verbraucht) geht an die Loopback-Adresse und wird gegen Tokens getauscht. Andere Adressen als Loopback mit Port nimmt der Server nicht an. Ein Gerät kann kein weiteres Gerät freigeben. **Ablehnen** schickt `access_denied`, damit der Client nicht weiter wartet. |
| 153 | Tokens | **Zugriffstoken** 15 Minuten, mit Data Protection geschützt, mit Gerät, Konto und Security Stamp darin; jede Anfrage prüft, ob das Gerät noch gilt und das Konto unverändert ist. **Refresh-Token** 90 Tage gleitend, in der Datenbank nur als SHA-256, wechselt bei jeder Erneuerung. Sperre, Zurücksetzen oder neue Rechte ändern den Security Stamp und beenden damit auch alle Geräte. Bearer und Cookie gelten für dieselben Endpunkte; die Anfrage entscheidet am `Authorization`-Header. **Benutzermenü → Geräte** zeigt die eigenen Geräte mit „zuletzt aktiv“ und gekürzter IP; Widerrufen wirkt sofort. „Gerät angemeldet“ und „Gerät widerrufen“ stehen im Protokoll. Abmelden im Client widerruft das eigene Gerät. |
| 154 | Schlüsselspeicher | Das Refresh-Token liegt im Speicher des Systems: Windows Anmeldeinformationsverwaltung (CredWrite), macOS Schlüsselbund (`security`; das Token steht dabei kurz in der eigenen Befehlszeile), Linux Secret Service (`secret-tool`, Token über stdin). Ohne Schlüsselspeicher meldet der Client einen Fehler; eine Datei als Ersatz gibt es nicht. Die Einstellungsdatei enthält nur Adresse und Gerätekennung, das Zugriffstoken lebt nur im Speicher. |
| 155 | Desktop-Host | **Photino.Blazor 4.0.13** (Ausgabe für .NET 9, läuft auf .NET 10; WebView-Paket auf 10 gehoben) hostet `MyDocs.UI` unverändert. Die Logik ohne Oberfläche liegt in `MyDocs.Desktop.Core` und ist gegen den echten Server getestet. Unterschiede in der UI laufen nur über `IDesktopPlatform`: Vorschau und Vorschaubild über das eigene Schema `mydocs://` mit dem Gerätetoken (nur `content`, `preview`, `thumbnail` eines Dokuments), Download öffnet eine schreibgeschützte Kopie mit der Standard-App, die beim nächsten Start gelöscht wird. Ist der Server nicht erreichbar, zeigt der Client „Keine Verbindung“ statt der Anmeldung (38). Nur https oder Loopback als Adresse. |

## Runde 22 (28.11.2026, M4.2 Check-out und Check-in)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 156 | Sperre | **Bearbeiten** im Desktop-Client checkt aus: Sperre am Dokument für die Person, gültig **24 Stunden ab dem letzten Lebenszeichen** (jeder Upload, Heartbeat alle 10 Minuten). Andere sehen „In Bearbeitung von … seit …“ und können weder auschecken noch eine Version hochladen. Aufheben dürfen die Person selbst (auch in der Web-App, etwa wenn der Rechner weg ist) und Administratoren; Auschecken und Einchecken bzw. Aufheben stehen im Protokoll. Ausgecheckt werden nur zugeordnete Dokumente, die man bearbeiten darf. |
| 157 | Im Client | Die Datei liegt in einem eigenen Arbeitsordner des Clients (nur für die Person lesbar) und öffnet sich mit der Standard-App. Ein File-Watcher erkennt jede Speicherung (2 Sekunden entprellt, Vergleich per SHA-256, auch beim Speichern über Hilfsdatei und Umbenennen) und lädt sie als neue Version hoch. Ohne Netz bleibt die Änderung vorgemerkt, übersteht einen Neustart und geht alle 30 Sekunden erneut los (38). **Fertig** lädt die letzte Fassung hoch, hebt die Sperre auf und entfernt die lokale Kopie; geht das nicht, weil noch etwas fehlt, bleibt alles, wie es ist. „Änderungen verwerfen“ hebt nur die Sperre auf. Seite **In Bearbeitung** im Client zeigt den Stand je Datei. |
| 158 | Konflikt | Passt die hochgeladene Fassung nicht zur aktuellen Version (Sperre abgelaufen oder aufgehoben, jemand hat inzwischen hochgeladen), entsteht **keine Überschreibung**: Die Fassung wird ein eigenes Dokument „Titel (Konflikt Name, Datum)“ an denselben Einträgen, mit Hinweis in der Notiz und Sperre für die Person; weitere Speicherungen gehen dorthin. Eine Benachrichtigung des Systems sagt es. Zusammenführen bleibt Handarbeit. |

## Runde 23 (28.11.2026, M4.3 Eingangsordner, Ablage, Benachrichtigungen)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 159 | Eingangsordner | Im Client unter **Posteingang** einen Ordner wählen (Dialog des Systems); er wird alle 10 Sekunden durchgesehen. Fertig geschriebene Dateien (zwei Durchläufe gleich) gehen in den **eigenen** Posteingang (Herkunft „Desktop“) und wandern dann in den Unterordner **„hochgeladen“**, damit nichts verloren geht und nichts doppelt kommt. Ohne Netz bleiben sie liegen; was der Server ablehnt, kommt nach „nicht hochgeladen“. Versteckte Dateien, Office-Sperrdateien (`~$…`) und unfertige Downloads bleiben unberührt. Der Ordner gilt je Rechner. |
| 160 | Ablage und Tray | Statt eines eigenen Fensters für Drag & Drop eine **Ablagefläche** im Posteingang und an jedem Eintrag, die im Browser und im Client gleich funktioniert. **Kein Tray-Symbol** (abweichend von 36): Photino bietet keins, und eine eigene Lösung je System wäre viel Code für wenig Nutzen. Stattdessen: **Benachrichtigungen des Systems** (neue Version hochgeladen, Konflikt, keine Verbindung, Datei im Posteingang) und beim Schließen mit ausgecheckten Dateien eine **Rückfrage**; Änderungen gehen beim nächsten Start hoch. Läuft der Client nicht, beobachtet auch niemand den Eingangsordner. |

## Runde 24 (28.11.2026, M4.4 Builds)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 161 | Pakete | Die CI baut den Client bei jedem Push für **win-x64, osx-arm64, osx-x64, linux-x64**, eigenständig (mit .NET), als Artefakt; ein Tag `v*` legt ein GitHub-Release mit allen Paketen an. macOS bekommt ein `.app`-Bundle, Windows ein ZIP, Linux ein tar.gz. **Nicht signiert** und nicht notarisiert (kein Zertifikat): SmartScreen und Gatekeeper warnen beim ersten Start; die Anleitung steht in `docs/betrieb/desktop.md`. Unter Linux werden WebKitGTK 4.1, GTK 3, libnotify und `secret-tool` vorausgesetzt. Kein Installer und keine automatische Aktualisierung vorerst. |

## Runde 25 (28.11.2026, M5.1 Brücke in myDocs)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 162 | Lesendes Token | Umsetzung von 56: Unter **Benutzermenü → myLife** legt jedes Konto **ein** Token an (`mdl_` und 256 Bit Zufall), in der Datenbank nur als SHA-256, angezeigt genau einmal. Ein neues Token ersetzt das alte, **Verbindung trennen** löscht es. Es gilt nur für die drei Endpunkte unter `/api/mylife` (Stand, Dokumentinhalt, Quittung), nicht für die übrige API, und nur, solange das Konto besteht, nicht gesperrt ist und zu einer Person gehört. Kein Ablaufdatum, weil myLife selten geöffnet wird; die Seite zeigt „zuletzt abgefragt“. Verbinden, Trennen, Quittung und jede Dokumentkopie stehen im Protokoll. |
| 163 | Umfang je Person | Zu 57: In den Tresor einer Person gehen ihre **eigenen privaten Einträge** und die **Haushaltseinträge, für die sie zuständig ist**, jeweils mit **In myLife führen** (Schalter am Eintrag, vorbelegt an, weil der Katalog von myDocs nur myLife-Typen enthält). Dazu kommen die **Ablageorte**, auf die diese Einträge verweisen, auch wenn jemand anderes für sie zuständig ist (63). Freigegebene private Einträge anderer gehen nicht mit. Verweise auf Einträge, die nicht mitgehen, entfallen; der Name eines Ablageorts bleibt im Feld. Notizen, Vorgänge, Kommentare und Historie bleiben in myDocs. |
| 164 | Brückenformat | JSON, Version 1, beschrieben in [brueckenformat.md](brueckenformat.md). Beide Apps haben eigene Klassen dafür, ein gemeinsames Paket gibt es nicht. Je Eintrag: Typ, Titel, Katalogfelder, Ablageorte, Ablaufdatum, Lebenszyklus (Zustand, Datum und `ended` für alles, was in myLife „beendet“ heißt, 29), zuletzt geprüft, überfällig seit, markierte Dokumente. Ein **Fingerabdruck** (SHA-256 über den Inhalt ohne Zeitstempel) sagt, ob sich etwas geändert hat. Erweitert wird nur durch Ergänzen. |
| 165 | Quittung und Vorgang | Nach dem Übernehmen schickt myLife den Fingerabdruck an `POST /api/mylife/synced`. myDocs merkt sich ihn je Konto. Der Wiedervorlage-Dienst vergleicht alle 15 Minuten: Weicht der aktuelle Stand **30 Tage** vom quittierten ab (bei neuen Verbindungen ab dem Verbinden), entsteht je Person **ein** Vorgang „myLife abgleichen“ (60); die passende Quittung schließt ihn, Trennen verwirft ihn. Die Seite **myLife** zeigt, ob etwas offen ist und was übertragen wird. |
| 166 | Browser-Zugriff | **CORS** nur für `/api/mylife`, nur für den Origin aus `MYDOCS_MYLIFE_URL`, nur GET und POST, **ohne Cookies**. In myLife steht der Origin aus `MYLIFE_MYDOCS_URL` zusätzlich in `connect-src`. Ohne beide Einträge gibt es keine Brücke. |

## Runde 26 (28.11.2026, M5.2 Abgleich in myLife)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 167 | Verbindung in myLife | Adresse und Token liegen **mit dem Tresorschlüssel verschlüsselt** in einer eigenen Spalte am Konto (Kontext `mydocs-bridge`), nicht in einem Bereich: Vertrauenspersonen bekommen sie nie, und der myLife-Server sieht nur Chiffrat. Verbinden geht über **In myLife öffnen** in myDocs (Adresse und Token im `#`-Teil des Links, den kein Server sieht und den myLife sofort aus dem Verlauf nimmt) oder durch Einfügen. Vor dem Speichern fragt myLife nach und warnt, wenn die Adresse nicht die freigegebene ist. |
| 168 | Verknüpfung und Schreibschutz | Zu 59: Verknüpft wird über `myDocs` in der verschlüsselten Nutzlast (ID in myDocs, Stand, Lebenszyklus, überfällig seit). **Titel, Katalogfelder, Ablageorte, Ablaufdatum, Status und „zuletzt geprüft“** sind dann schreibgeschützt („gepflegt in myDocs“), auch wenn jemand am Formular vorbei speichert. In myLife bleiben bearbeitbar: Wunsch, Ansprechpartner, Verknüpfungen, Ablageort des Originals, Notizen, Zusatzfelder und Wiedervorlage. **Verknüpfung lösen** macht den Eintrag wieder zu einem eigenen. Überfällige Prüfungen zeigt das Datenblatt als **„Stand ungeprüft seit …“**, auch im Lesemodus der Vertrauenspersonen (14). |
| 169 | Dokumente | Zu 58: Nur Dokumente mit **Nach myLife übernehmen** (Menü am Dokument, höchstens 25 MB, sonst lehnt myDocs die Markierung ab). Übertragen wird die aktuelle Version als **feste Kopie**, verschlüsselt wie jedes Dokument in myLife. Kommt in myDocs eine neue Fassung, ersetzt der Abgleich die Kopie; die alte geht in den Papierkorb von myLife (30 Tage). Gehört ein Dokument zu zwei übertragenen Einträgen, bekommt jeder eine Kopie. |
| 170 | Nicht mehr in myDocs | Kommt ein verknüpfter Eintrag nicht mehr (gelöscht, Schalter aus, Zuständigkeit gewechselt), zeigt der Abgleich ihn als „nicht mehr in myDocs“: Standard **als eigenen Eintrag behalten**, wahlweise **in den Papierkorb**. Ein Eintrag, den jemand in myLife in den Papierkorb gelegt hat, bleibt dort und kommt nicht neu. Einträge mit Typen, die myLife nicht kennt, werden übergangen. |
| 171 | Anstoß | Zu 60: Beim Öffnen der Übersicht prüft myLife einmal je Sitzung im Hintergrund und zeigt „N Änderungen aus myDocs“. Übernommen wird nur auf der Seite **Abgleich mit myDocs** nach Bestätigung, alles auf einmal; bricht etwas ab, gibt es keine Quittung, und der nächste Abgleich zeigt den Rest. |

## Runde 27 (28.11.2026, M5.3 Wiederherstellung)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 172 | myDocs-Wiederherstellung | Zu 46: Die Seite **Abgleich mit myDocs** legt auf Knopfdruck einen Eintrag **„myDocs-Wiederherstellung“** vom Typ **Passwortmanager** an (Bereich 9: der Ort für Notfallzugänge; kein neuer Typ im Katalog nötig): Produkt myDocs, Konto = Adresse, Anleitung zur Rücksicherung. Den **Ablageort der 24 Wörter** (und des Sicherungsschlüssels) trägt man selbst ein; die Wörter gehören nicht hinein (3). Der Eintrag gehört myLife allein und ist nicht mit myDocs verknüpft. |

## Runde 28 (28.11.2026, M6 Komfort)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 173 | Zahlungen | Umsetzung von 62: Seite **Zahlungen** (Navigation und Startseite) mit „Meins“ (zuständig oder Eigentümer) und „Haushalt“ (alles Sichtbare, mit der zuständigen Person), gruppiert nach **Bereich, Konto oder Zuständigkeit**, Summen je Monat und Jahr (je Monat aus der Jahressumme). Es zählen laufende Einträge: nicht im Entwurf, nicht beendet, abgelaufen, ersetzt, abgegeben oder archiviert. **Gekündigte** laufen bis zu ihrem Datum mit; die Kachel „nach den Kündigungen“ und der Filter **„gekündigt zum (bis) …“** zeigen, was wegfällt. Einmalige Zahlungen und solche ohne Rhythmus stehen in der Liste, zählen aber nicht in die Summen. Die Startseite rechnet jetzt genauso (abgelaufene Karten zählen nicht mehr). |
| 174 | Aufbewahrung | Werte zu 28, Vorschläge auf der sicheren Seite und ausdrücklich keine Rechtsberatung: Rechnung 2 Jahre ab Jahresende, Beleg/Quittung 2 Jahre ab Dokumentdatum, Brief 3 Jahre ab Dokumentdatum, Vertrag, Police und Kündigung 3 Jahre nach dem Ende der zugeordneten Einträge (solange einer läuft, keine Frist), Bescheid und Kontoauszug 10 Jahre ab Jahresende, Urkunde/Zeugnis und Gehaltsabrechnung dauerhaft, Sonstiges und Dokumente ohne Art ohne Frist. Ohne Dokumentdatum zählt der Eingang. Je Dokument lässt sich **dauerhaft behalten** oder ein Datum setzen (Menü am Dokument, Seite **Aufräumen**). Ist eine Frist abgelaufen, gibt es je Person (Eigentümer bzw. zuständig für den ersten Eintrag) **einen** Vorgang „Aufräumen“, der sich schließt, wenn nichts mehr fällig ist. **Nie automatisch löschen**: „In den Papierkorb“ ist ein Klick der Person. |
| 175 | Zuordnungsvorschläge | Zu 20 und 24: Nicht im Worker (er hat keinen Zugriff auf die Einträge), sondern beim Anzeigen des Posteingangs auf dem Server aus dem gespeicherten Text. Verglichen werden IBAN, alle Text-Felder auf „…Nummer“ (Police, Kunde, Vertrag, Versicherte, Steuer, Personal …), Kennzeichen, Domain und Benutzername, ohne Leerzeichen, Satzzeichen und Groß-/Kleinschreibung, ab 6 Zeichen; IBAN zählt mehr. Bis zu drei Vorschläge aus den Einträgen, die die Person sieht und die noch laufen; ein Klick übernimmt den Eintrag in die Zuordnung, gespeichert wird nur von Hand. |

## Runde 29 (29.11.2026, Zusatztypen Anschaffungen und Gesundheit)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 176 | Ort im Katalog | Zu 7 und 76: Die Zusatztypen stehen in `MyCommon.Catalog`, aber in **eigenen Listen** `ObjectCatalog.MyDocsAreas` und `ObjectCatalog.MyDocsTypes` mit `MyLifeRelevant = false`. `ObjectCatalog.Areas` und `Types` bleiben, wie sie sind: In myLife ist jeder Bereich auch ein Schlüssel der Verschlüsselung, deshalb sieht myLife die neuen Bereiche nie und muss nicht geändert werden. `MyDocsCatalog` führt beide zusammen; in der Navigation stehen die Bereiche 15 und 16 vor den Ablageorten. Einträge dieser Typen haben **„In myLife führen“ aus**, der Schalter fehlt, der Server lehnt ihn ab (`not-for-mylife`), und die Brücke lässt sie auch dann weg, wenn der Schalter in alten Daten an ist. |
| 177 | Anschaffungen & Rechnungen (Bereich 15) | Statt getrennter Typen „Rechnung“ und „Garantie“ (Vorschlag in objekttypen.md) **ein Eintrag je Gegenstand: Anschaffung** mit Art (Haushaltsgerät, Möbel, Elektronik, Werkzeug & Garten, Fahrrad, Sonstiges), Marke/Modell, Seriennummer, Händler, Kaufdatum, Kaufpreis, Gewährleistung bis und Zahlungskonto. Das **Ablaufdatum ist „Garantie bis“**. Muster **Bestand** (vorhanden → abgegeben/verkauft). Frist **4 Wochen vor dem nächsten Ende** von Garantie oder Gewährleistung (Vorgang „Garantie endet bald“). Daneben **Rechnung / Beleg** für alles ohne Gegenstand, etwa Handwerker: Art (Handwerker, haushaltsnahe Dienstleistung, sonstige Dienstleistung, Kauf, Sonstiges), Aussteller, Rechnungsdatum, Betrag, davon Arbeitskosten (§ 35a EStG, nur bei Handwerker und haushaltsnaher Dienstleistung), bezahlt am, Zahlungskonto, steuerlich relevant mit Steuerjahr. Ohne Lebenszyklus. |
| 178 | Gesundheit (Bereich 16) | **Arzt / Behandlung** je Person und Arzt oder Behandlung: Person, Fachrichtung, Arzt/Praxis (Kontakt), Krankenversicherung, Anlass. Befunde, Rezepte und Rechnungen hängen als Dokumente daran. Dazu **Arztrechnung** je Rechnung, wenn Betrag und Erstattung zählen: Person, Arzt/Praxis (Verweis auf Arzt/Behandlung oder Kontakt), Rechnungsdatum, Betrag, bezahlt am, Zahlungskonto, eingereicht bei (Versicherung) und am, erstattet (Betrag) und am, steuerlich relevant mit Steuerjahr. Beide ohne Lebenszyklus. Die Person ist vorerst Text; ein Verweis auf die Personen des Haushalts bleibt offen (77). |
| 179 | Dokumentarten und Aufbewahrung | Zu 174: neue Dokumentarten **Garantieschein** und **Bedienungsanleitung** (bis zum Ende des Eintrags) und **Befund / Arztbrief** (dauerhaft). **Rechnung und Beleg an einer Anschaffung** zählen nicht ab dem Dokumentdatum, sondern ab dem Ende der Anschaffung, mit derselben Dauer: Den Kaufbeleg braucht man für Garantie, Gewährleistung und Hausrat, solange man den Gegenstand hat. |

## Runde 30 (29.11.2026, steuerlich relevante Dokumente)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 180 | Steuerjahr am Dokument | Steuerlich relevant ist ein Dokument, wenn es ein **Steuerjahr** hat (Angaben ändern → „Steuerlich relevant“, Vorschlag: Jahr des Dokumentdatums, sonst Vorjahr). Dazu wahlweise eine **Steuerkategorie** grob nach den Anlagen der Erklärung: Erklärung & Bescheid, Arbeit & Beruf, Renten, Vorsorge & Versicherungen, Krankheitskosten, Handwerker & haushaltsnahe Dienste (§ 35a), Spenden & Beiträge, Kinder & Betreuung, Kapitalerträge, Vermietung, Sonstiges; ohne Kategorie zählt „Sonstiges“. Das Dokument bleibt an seinem Eintrag. Gültig sind Jahre ab 1990 bis zum nächsten Jahr. |
| 181 | Seite „Steuern“ | Eigene Seite in der Navigation: alle steuerlich relevanten Dokumente eines Jahres aus allen Bereichen, nach Kategorie gegliedert, mit Vorschau und Link zum Eintrag, dazu die Einträge des Jahres mit Betrag. Ohne eigenes Steuerjahr gehören auch Dokumente dazu, die an einer **Rechnung / Beleg** oder **Arztrechnung** hängen, die für das Jahr als steuerlich relevant markiert ist (Kategorie Handwerker bzw. Krankheitskosten), und am Eintrag „Steuerjahr“ (Erklärung & Bescheid). Ein eigenes Steuerjahr am Dokument geht vor. Die Felder „steuerlich relevant / Steuerjahr“ an Rechnung und Arztrechnung bleiben deshalb. Rechte wie in der Suche. |
| 182 | Typ „Steuerjahr“ | Zusatztyp nur für myDocs, aber im gemeinsamen **Bereich 13** neben „Steuern“ (MyCommon 0.4.0; myLife sieht ihn nie): Jahr (Pflicht), Steuern (Verweis auf Finanzamt und Steuernummer), Steuerberater, Abgabefrist, abgegeben am, Bescheid vom, Einspruchsfrist bis, Erstattung / Nachzahlung. Lebenszyklus **in Arbeit → abgegeben → beschieden → bestandskräftig → archiviert**; bestandskräftig ist nicht mehr aktiv. Fristen: Abgabefrist mit 6 Wochen Vorlauf, solange „abgegeben am“ leer ist, danach Ende der Einspruchsfrist mit 2 Wochen. Der Eintrag zeigt die Dokumente seines Jahres von selbst, ohne dass man sie verknüpft. |
| 183 | Suche | Filter für Dokumentart, Bereich, Steuerjahr und Steuerkategorie, auch ohne Suchbegriff (dann die neuesten zuerst); Begriff und Filter stehen in der Adresse. Dokumentart, Steuerkategorie und „Steuerjahr 2025“ stehen auf Deutsch und Englisch im Suchtext der Dokumente, Ja/Nein-Felder mit „Ja“ mit ihrer Bezeichnung im Suchtext der Einträge („steuerlich relevant“). Die Migration lässt alle Suchtexte neu berechnen. |

## Runde 31 (29.11.2026, Vorlagen, Editor und PDF aus Markdown)

Geklärt im Frage-Antwort-Dialog; Vorbild ist cleverDocs (QuACX). Dort entsteht das PDF hart codiert mit QuestPDF, die `QuACX.dotx` lädt kein Code. Hier liefert eine Word-Vorlage das Design zur Laufzeit. Umsetzung als M7, beginnend mit einem Spike (siehe [meilensteine.md](meilensteine.md)).

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 184 | Neu anlegen | Dokumente lassen sich in der App **beginnen statt importieren**: in der Dokumentliste eines Eintrags (**Neues Dokument**) und global; global angelegte landen im eigenen Posteingang (100 bleibt: mindestens ein Eintrag oder Posteingang). Ablauf: **Format → Vorlage → Titel** (Dokumentart vorbelegt von der Vorlage) → anlegen. Gleich im Browser und im Desktop (`MyDocs.UI`). Gäste legen nichts an. |
| 185 | Bearbeiten je Format | **Kapiteldokumente** (Markdown) und **Textdateien** im eingebauten Editor, im Browser und im Desktop. **Office-, LibreOffice- und Apple-Formate** per Check-out im Desktop (17); im Browser werden sie angelegt, heruntergeladen und als PDF angesehen. Im Desktop öffnet sich ein neues Office-Dokument nach dem Anlegen sofort per Check-out. Auf schmalen Bildschirmen nur ansehen. Ändert 18: Kapitel- und Textdokumente sind im Browser bearbeitbar. |
| 186 | Formatkatalog | Grundbestand im Code (`MyDocs.Shared`): docx, xlsx, pptx, odt, ods, odp, pages, numbers, key, md, txt. Je Format Endung, MIME-Typ, Gruppe (Microsoft, LibreOffice, Apple, Text), Bearbeitung (Kapitel-Editor, Texteditor, Check-out) und ob der Worker eine Vorschau kann. **Verwaltung → Formate**: je Format „in den Auswahllisten zeigen“ (Microsoft und Text an, LibreOffice und Apple aus) und **eigene Formate** hinzufügen (Endung, Name, MIME-Typ; Bearbeitung nur per Check-out). Eigene Formate werden gespeichert und nur dann verarbeitet, wenn 138 sie erkennt. Bei „Neu“ erscheint ein Format nur mit mindestens einer Vorlage. |
| 187 | Vorlagenarten | **Dateivorlage**: beliebiges Format, wird kopiert, bei docx und odt mit Platzhaltern (201). **Kapitelvorlage**: Kapitelgerüst mit Mustertext; nennt ihre Layoutvorlage und PDF-Einstellungen. **Layoutvorlage**: .dotx oder .docx, liefert Design und Branding für das PDF der Kapiteldokumente. Jede Vorlage hat Name, Beschreibung, Format und optional eine Dokumentart, die sie beim Anlegen setzt („Kündigung“ → `cancellation`). Am Dokument lässt sich die Layoutvorlage wechseln. |
| 188 | Rechte an Vorlagen | Mitglieder pflegen **Haushaltsvorlagen**, jede Person zusätzlich **private**. Gäste nutzen nur. Der Administrator bestimmt die **Standard-Layoutvorlage**. Anlegen, Ändern und Löschen von Vorlagen stehen im Protokoll. |
| 189 | Versionen von Vorlagen | Vorlagen sind verschlüsselte Blobs mit **Versionen** wie Dokumente. Jede Fassung eines Kapiteldokuments merkt sich die Version ihrer Layoutvorlage; ihr PDF bleibt so. Die nächste Fassung nutzt die aktuelle Vorlage; am Dokument gibt es **PDF mit aktueller Vorlage neu erzeugen**. Vorlagen mit Makros (.dotm, .docm, .xlsm …, erkannt am Inhalt wie in 49) werden abgelehnt. |
| 190 | Mitgeliefert | Eingebettet, nicht löschbar, aber ausblendbar und als Muster herunterladbar: eine **leere Datei je Format** (Apple-Formate nur, wenn jemand eine leere Datei hochlädt), Layout **„myDocs Standard“** (Petrol, Deckblatt, Kopf- und Fußzeile, Verzeichnis), Layout **„Brief DIN 5008“** (Anschriftfeld, Bezugszeichen, Platzhalter für Absender und Empfänger) und Kapitelvorlagen **Dokumentation, Protokoll, Kündigung, Vollmacht**. |
| 191 | Kapiteldokument | Wie cleverDocs: **Kapitel als Datensätze** (Titel, Ebene 1–4, Reihenfolge, Kennung, Text in Markdown). Überschriften im Text sind aus; die Gliederung kommt allein aus den Kapiteln, Nummern werden berechnet. Kapitel lassen sich verschieben, ein- und ausrücken. |
| 192 | Arbeitsstand und Fassung | Die Kapitel sind der **Arbeitsstand** in der Datenbank und werden verzögert automatisch gespeichert. **Fassung speichern** (mit Änderungsnotiz) schreibt das ganze Dokument als **eine .md** in eine normale, unveränderliche Version: YAML-Vorspann (Titel, Layoutvorlage mit Version, PDF-Einstellungen, Absender, Empfänger, Mitgeltende), Kapitel als `#`…`####` mit `{#kennung}`, Bilder als `anlage:`-Verweise. Speicherung, Sicherung, Papierkorb und Versionen bleiben, wie sie sind. Eine ältere Version wiederherstellen liest die .md zurück in Kapitel. Ohne Fassung zeigt das Dokument „Ungespeicherte Änderungen seit …“; **Verwerfen** setzt den Arbeitsstand auf die letzte Fassung zurück. |
| 193 | Sperre im Editor | Den Editor öffnen heißt sperren wie beim Check-out (156): 24 Stunden ab dem letzten Lebenszeichen, Heartbeat. Andere lesen nur und sehen „In Bearbeitung von … seit …“. Aufheben dürfen die Person und Administratoren. Gilt auch für den Texteditor (205). Kein Konfliktdokument nötig. |
| 194 | Editor | **Tiptap 3** mit den Erweiterungen aus cleverDocs, übernommen unter AGPL (die Rechte liegen beim Eigentümer; die npm-Pakete stehen unter MIT, Lizenzliste wird mitgeliefert). Gebündelt in `MyDocs.UI/wwwroot`, damit der Build ohne Node auskommt. Markdown ↔ Editor über Markdig, `EditorMarkdown` und `MarkdownNormalizer` mit **Verlustprüfung**: Ein Kapitel, das der Editor nicht verlustfrei darstellen kann, bleibt im Markdown-Modus mit Vorschau. Markdig läuft im WebAssembly-Client. Funktionen wie cleverDocs: Toolbar, Tabellen, Bilder (PNG/JPEG bis 5 MB als Anlagen des Dokuments im Blob-Speicher, Breite 25/50/100 %), Fußnoten, nummerierte Abbildungen, Tasten, Textmarker, Links, Vollbild. |
| 195 | Links | `[[dokument:<id>\|Text]]`, `[[eintrag:<id>\|Text]]`, `[[kapitel:kennung]]`, `[[marke:name]]` und normale URLs. In der App klickbar, mit Rechteprüfung beim Öffnen. Im PDF: Kapitel und Marken als Sprung, Dokumente und Einträge als Titel, URLs mit Adresse. |
| 196 | Mitgeltende Dokumente | Ist die Einstellung an, endet das PDF mit dem Kapitel **„Mitgeltende Dokumente“**: alle im Text verlinkten Dokumente mit **Titel und Datum**, die **Dokumentnummer**, sobald es sie gibt (eigene Anforderung, siehe Offen). Keine PDFs anhängen. Titel und Datum werden beim Speichern der Fassung mit den Rechten der speichernden Person aufgelöst und im Vorspann festgehalten: Wer verlinkt, gibt den Titel an die Leser weiter. |
| 197 | PDF-Weg | **Dynamisch, nicht hart codiert:** Die App baut aus Fassung und Layoutvorlage ein **DOCX** (OpenXML). Formatvorlagen kommen über ihre internen Namen (`heading 1–4`, `Title`, `Subtitle`, `caption`, `footnote text`, Tabellenformat), damit deutsche und englische Vorlagen gleich funktionieren; fehlt eine, nimmt myDocs eine eigene Standarddefinition. Der Inhalt kommt an `{{Inhalt}}`, das Deckblatt ist alles davor, Kopf- und Fußzeilen bleiben aus der Vorlage. Der Worker wandelt mit **LibreOffice** in PDF und aktualisiert dabei Verzeichnis und Felder (neuer Schritt). **Als Word herunterladen** liefert dasselbe DOCX. Der Spike M7.0 muss das belegen; sonst fällt die Entscheidung auf den Weg von cleverDocs (QuestPDF) zurück. |
| 198 | PDF-Ablage | Das PDF ist eine **Ableitung** der Fassung wie die Vorschau (137), abhängig von Inhalt, Version der Layoutvorlage und Einstellungen. Es dient für Vorschau, **Als PDF herunterladen** und myLife. **PDF als eigenes Dokument ablegen** erzeugt ein festes PDF an denselben Einträgen und mit derselben Dokumentart, etwa den abgeschickten Brief; es ändert sich nie. Eine Vorschau des Arbeitsstands wird nur bei Bedarf erzeugt und nicht gespeichert. |
| 199 | PDF-Einstellungen | Sie gelten in der Reihenfolge **global** (Verwaltung) → **Layoutvorlage** → **Dokument** (Dialog „PDF-Einstellungen“, gespeichert im Vorspann); jede Stufe kann „wie übergeordnet“ sagen. Schalter: Kapitel der Ebene 1 auf neuer Seite; Inhaltsverzeichnis mit Tiefe 1–5; Kapitelnummerierung; Deckblatt; Mitgeltende Dokumente am Ende (196); leere Mitgeltende ausblenden; Änderungsverzeichnis; Tabellen gebändert; leere Kapitel ausblenden; Wasserzeichen „Entwurf“ in der Vorschau des Arbeitsstands. **Brief-Modus** (DIN 5008): kein Deckblatt, kein Verzeichnis, keine Nummern; Absender, Empfänger und Betreff aus Platzhaltern; er schaltet die übrigen Schalter ab. |
| 200 | Deckblatt und Änderungsverzeichnis | **Deckblatt** aus der Layoutvorlage (Abschnitt vor `{{Inhalt}}`) mit Titel, Untertitel, Datum, Autor, Fassung und Einträgen. **Änderungsverzeichnis** aus den Fassungen: Nummer, Datum, Person, Änderungsnotiz. Aus cleverDocs **nicht** übernommen: Freigabe-Workflow, Schutzstufe, Normbezug, Gültigkeit, Unterschriften, QR-Prüfadresse. |
| 201 | Platzhalter | `{{Name}}` als **Text** in .dotx, .docx und .odt. myDocs fügt die Textläufe, in die Word einen Platzhalter zerteilt, wieder zusammen. Vorrat: `{{Titel}}`, `{{Untertitel}}`, `{{Datum}}`, `{{Autor}}`, `{{Fassung}}`, `{{Inhalt}}`, `{{Betreff}}`, `{{Absender.Name}}`, `{{Absender.Adresse}}`, `{{Empfänger.Name}}`, `{{Empfänger.Adresse}}`, `{{Eintrag.Titel}}` und `{{Eintrag.<Feldschlüssel>}}` aus dem Katalog (Liste mit Beschriftungen in der Hilfe). Unbekannte Platzhalter bleiben stehen; die Prüfung beim Hochladen zeigt sie. **Dateivorlagen** (docx, odt) werden beim Anlegen einmal gefüllt (Dialog für Absender und Empfänger), **Kapiteldokumente** bei jeder Fassung. |
| 202 | Adressen | **Personen bekommen eine Anschrift** (neu, mehrzeilig). Absender ist die anlegende Person (wählbar). Empfänger ist ein **Kontakt**, vorgeschlagen aus den Verweisfeldern des Eintrags (Makler, Vermieter, Hausverwaltung …), sonst jeder sichtbare Kontakt oder frei eingetippt. Bei Kapiteldokumenten stehen beide im Vorspann. |
| 203 | Schriften | Markenschriften werden in die Vorlage **eingebettet** (Word: „Schriftarten in der Datei einbetten“). Beim Hochladen prüft der Worker die Layoutvorlage: Er meldet Schriften, die weder eingebettet noch installiert sind, und erzeugt ein **Probe-PDF**. |
| 204 | Markdown-Eingang | **Jede .md** aus allen Kanälen (Upload, Posteingang, Mail, Eingangs- und Scan-Ordner) wird automatisch ein Kapiteldokument (ändert 138 für .md). **Version 1 bleibt das Original.** Die Kapitel kommen aus den Überschriften (`#`–`####`, tiefere werden Text); eine einzelne H1 wird der Titel. Eingebettete Bilder (`data:`) werden Anlagen. Relative und externe Bilder, HTML und Trennlinien fallen weg, mit Hinweis am Dokument. Ein Vorspann aus myDocs wird gelesen, ein fremder entfernt. Das PDF kommt mit der Standard-Layoutvorlage; erst **Fassung speichern** schreibt Version 2 im normalisierten Format. |
| 205 | Texteditor | **.txt** und Formate mit Bearbeitung „Texteditor“: Textfeld in Monospace im Browser und im Desktop, Sperre wie 193, Speichern ergibt eine neue Version. Die Vorschau bleibt wie bisher (138). |
| 206 | Suche und myLife | Die Suche indiziert die **letzte Fassung** (Text direkt aus der .md), nicht den Arbeitsstand. Zu 169: Von Kapiteldokumenten bekommt myLife das **PDF**, nicht die .md. |

## Runde 32 (29.11.2026, Vorschläge und Export für Steuern)

Zu 180–183.

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 207 | Vorschläge „steuerlich relevant?“ | Aus Titel, Dateinamen und den ersten 20 000 Zeichen des erkannten Texts, ohne Worker und ohne KI: Stichwörter je Kategorie (Lohnsteuerbescheinigung, Rentenbezugsmitteilung, Jahressteuerbescheinigung, Zuwendungsbestätigung, Beitragsbescheinigung, § 35a, Nebenkostenabrechnung, GOÄ/GOZ, Kita-Beitrag, Einkommensteuerbescheid …), das erste entscheidet. Das Jahr aus dem Text („für 2025“, „Kalenderjahr 2025“, „01.01.–31.12.2025“), sonst bei Bescheinigungen aus dem ersten Halbjahr das Vorjahr, bei Bescheiden immer das Vorjahr, sonst das Jahr des Dokuments. Berechnet mit dem Suchtext und am Dokument gespeichert, damit die Seite „Steuern“ nicht alle Texte lesen muss. Angezeigt in der Dokumentliste (übernehmen / „Nicht steuerlich“), im Posteingang (vorausgefüllt; bleibt das Steuerjahr beim Zuordnen leer, gilt er als abgelehnt) und auf der Seite „Steuern“ unter „Vorschläge“. Abgelehnt kommt er nicht wieder. Nur Vorschläge: markiert wird von Hand. |
| 208 | ZIP-Export | Auf der Seite „Steuern“: alle Dokumente des Jahres (ohne Vorschläge) als ZIP, je Kategorie ein nummerierter Ordner, Dateien als „Datum Titel.endung“ (das Original der aktuellen Version), dazu „Übersicht.csv“ (UTF-8 mit BOM, Semikolon) mit Kategorie, Titel, Datum, Art, Eintrag, Datei und den Einträgen des Jahres mit Betrag. Ordner und Übersicht in der Sprache der Oberfläche. Jedes Dokument steht wie ein Download im Protokoll. Die Dateien gehen entschlüsselt direkt in die Antwort, nie auf die Platte. Im Desktop-Client ohne Export (dort öffnen sich Dokumente einzeln). |

## Runde 33 (29.11.2026, Ergebnis Spike M7.0)

Bericht: [spikes/m7-pdf.md](spikes/m7-pdf.md). 197 gilt: Das Design kommt zur Laufzeit aus der Word-Vorlage.

Ursprünglich als 207–211 vergeben, doppelt mit Runde 32; am 29.11.2026 umnummeriert auf 219–223. Ältere Commits nennen noch die alten Nummern.

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 219 | Verzeichnis über UNO | `soffice --convert-to` füllt kein Inhaltsverzeichnis, auch nicht mit `w:updateFields`. Der Worker bekommt **`python3-uno`** (+15 MB) und einen eigenen Schritt **DOCX → PDF**: laden, alle Verzeichnisse und Felder zweimal aktualisieren, als PDF speichern. Der Schritt `--convert-to` bleibt für Office-Vorschauen (138). |
| 220 | Word-Felder einfrieren | Beim Bauen ersetzt myDocs die Felder `FILENAME`, `TITLE`, `AUTHOR` und `SAVEDATE` der Vorlage durch Titel, Autor und Datum der Fassung; sonst stünde dort der Name der Arbeitsdatei. `PAGE` und `NUMPAGES` bleiben Felder. |
| 221 | Deckblatt oder Briefkopf | Zu 200: Der Teil vor `{{Inhalt}}` gilt nur als **Deckblatt**, wenn er mit einem Seiten- oder Abschnittsumbruch endet; nur dann blendet die Einstellung „Deckblatt“ ihn aus. Sonst ist er Briefkopf, Anschriftfeld oder Einleitung und bleibt immer stehen, auch im Brief-Modus. Ohne `{{Inhalt}}` setzt myDocs ein einfaches Deckblatt mit `Title` und `Subtitle` der Vorlage. |
| 222 | Einstellungen gegen die Vorlage | Schalter wirken ausdrücklich am Absatz, damit sie Vorgaben der Vorlage überstimmen: „Kapitel auf neuer Seite = aus“ setzt `pageBreakBefore=false`, „Nummerierung = aus“ setzt `numId=0`. Ist „Überschrift 1“ in der Vorlage mit einer Liste verbunden, nummeriert die Vorlage, sonst myDocs. |
| 223 | Prüfung der Layoutvorlage | Zu 203, konkret: Probe-PDF im Worker; die Schriften im PDF (`pdffonts`) werden mit denen der Vorlage verglichen, Ersatz wird als Warnung gezeigt. Dazu Hinweise auf fehlende Formatvorlagen (myDocs ergänzt sie), unbekannte Platzhalter, ein fehlendes `{{Inhalt}}` und Rahmen am Ende einer Kopfzeile (LibreOffice braucht danach einen Absatz). |

## Runde 34 (29.11.2026, Umsetzung M7.1–M7.5)

Festlegungen, die bei der Umsetzung nötig wurden.

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 212 | Briefe ohne Überschriften | Zu 199: Der Brief-Modus druckt keine Kapiteltitel; Kapitel sind dort nur Abschnitte im Text. |
| 213 | Kennung beim Umbenennen | Ein Kapitel behält seine Kennung, wenn sich der Titel ändert; so bleiben Verweise darauf gültig (195). |
| 214 | Platzhalter ohne Wert | Zu 201: Bekannte Platzhalter ohne Wert (etwa `{{Untertitel}}`) werden im PDF leer, unbekannte bleiben stehen. Kapiteldokumente füllen Platzhalter nur im PDF, die .md behält sie. |
| 215 | Layout der Fassung | Zu 189: „Fassung speichern“ hält die tatsächlich benutzte Layoutvorlage samt Version im Vorspann fest, auch wenn das Dokument die Standardvorlage nutzt. „PDF mit aktueller Vorlage neu erzeugen“ nimmt danach die neueste Version, bis zur nächsten Fassung. |
| 216 | Übernommener Code | Editor (Tiptap-Bündel) und Markdown-Logik aus cleverDocs behalten ihre Bezeichner (`MarkdownErweiterung`, `VerweisKontext` …); Quellen und Lizenzliste des Bündels liegen unter `tools/editor`. Neu ist nur die Syntax aus 195 und 201. |
| 217 | Verarbeitung von .md | Zu 138: .md ist eine eigene Art „Kapitel“: PDF über die Layoutvorlage statt LibreOffice auf den Rohtext, Text für die Suche aus der .md. Die Verarbeitung je Inhalt (137) nimmt das neueste Dokument mit diesem Inhalt für Eintrag und Bilder. |
| 218 | Sperre im Editor | Zu 193: Den Editor schließen oder die Seite verlassen hebt die Sperre auf; der Arbeitsstand bleibt. Die Sperre hat die Art „Editor“; der Check-out bleibt „Check-out“. |

## Runde 35 (30.11.2026, Tutorial, Anleitung und Menü wie myLife)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 224 | Hilfe in der App | Wie in myLife (dort 139) zwei Seiten: **Tutorial** (`/tutorial`, ein durchgehender Weg in zwölf Kapiteln von der Einrichtung über Posteingang, Vorgänge, Schreiben, Desktop-Client und myLife bis zur Verwaltung, mit Verweisen in die Anleitung) und **Anleitung** (`/guide`, zwölf Teile mit aufklappbaren Themen: wer, Schritte, Hinweise, Sprung zur Seite; mit Suche). Die Verwaltung steht jeweils am Ende. Beide sind ohne Anmeldung erreichbar. Seiten, Modelle und das kodierende Markdown (`HelpMarkdown`) sind aus myLife übernommen, nicht nach my-common verschoben (wie 75: Layout bleibt in den Apps). Die Inhalte liegen je Sprache in `src/MyDocs.UI/Help/HelpContent.De.cs` und `.En.cs` statt in `tools/resources.py`. Tests prüfen gleiche Gliederung in beiden Sprachen, erlaubtes Markdown, gültige Verweise und Seiten sowie die Position im Menü. |
| 225 | Menü | Die Seitenleiste folgt myLife (dort 137, 140, 141): Das Hauptmenü scrollt; unten, immer sichtbar, stehen **Verwaltung** (Protokoll und Papierkorb für alle; für Administratoren dazu Einstellungen, Benutzer, Gesamtes Protokoll, Sicherung), darunter **Tutorial** und **Anleitung** und zuletzt **Konto** (Benachrichtigungen, Sicherheit, Geräte, myLife, Abmelden). Das Konto-Menü oben rechts ist kurz: Sicherheit, für Administratoren die Admin-Einsicht (108), Abmelden. Der Papierkorb verlässt das Hauptmenü; Protokoll, Benachrichtigungen, Geräte und myLife verlassen das Konto-Menü oben. Ohne Anmeldung bleibt die Seitenleiste leer. Abmelden geht über einen gemeinsamen Weg (`SignOut`), im Desktop-Client wie bisher mit Widerruf des Geräts. Die Dokumentation schreibt „Konto → …“ statt „Benutzermenü → …“. |
| 226 | Pflege der Hilfe | Wer einen Ablauf oder eine Bezeichnung in der Oberfläche ändert, ändert Tutorial und Anleitung mit, in beiden Sprachen. Bezeichnungen in der Hilfe sind die der Oberfläche (`tools/resources.py`, Katalog in my-common). Platzhalter wie `{{Empfänger.Adresse}}` bleiben auch im Englischen so, wie sie heißen. |

## Runde 36 (30.11.2026, Konto zurücksetzen)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 227 | Zurücksetzen | Zurücksetzen löscht **auch alle Passkeys** (bisher blieben sie in der Web-App erhalten) und beim Befehl auf der Kommandozeile zusätzlich alle Geräte. Für den Fall, dass der einzige Administrator ausgesperrt ist, gibt es `user reset <E-Mail> --confirm` im Container und das Skript `tools/reset-user.sh` mit Rückfrage: Passwort, Authenticator-App, Wiederherstellungscodes und Passkeys weg, Sitzungen und Geräte abgemeldet, Sperre nach Fehlversuchen aufgehoben, Aktivierungslink auf der Konsole (keine Mail). Wer per SSH an die Synology kommt, kann damit jedes Konto übernehmen; das ist dieselbe Grenze wie bei `restore` und steht im Protokoll. In myLife gibt es so etwas nicht: Dort entsteht der Tresorschlüssel aus dem Passwort, wiederherstellen geht nur mit den 24 Wörtern des Recovery-Kits. |
| 228 | Update per Skript | Wie das Zurücksetzen (227) bekommt auch das Update ein Skript für die Synology: `tools/update.sh` sichert vorher mit dem neuen Befehl `backup` (im laufenden Container, wie „Jetzt sichern“, Rückgabe 3 ohne Sicherungsschlüssel), vergleicht `docker-compose.yml` und `.env` mit dem Stand im Repository und übernimmt eine neue `docker-compose.yml` **nur auf Nachfrage** mit Kopie der alten, zieht die Images, startet neu und wartet auf `/health/ready`. Ob das laufende Image `backup` schon kennt, prüft es am Methodennamen in der DLL; ältere Versionen bitten um „Jetzt sichern“ von Hand. Die `.env` ändert das Skript nie. myLife hat kein solches Skript; dort gilt weiter Abschnitt 7 der Installationsanleitung. |

## Runde 37 (30.11.2026, ein Dokument an mehreren Einträgen, verschieben)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 228 | Mehrere Einträge | Zu 21: Die n:m-Zuordnung wird in der Oberfläche bedienbar. Im Menü am Dokument **Einträge zuordnen …** fügt Einträge hinzu oder löst sie (mindestens einer bleibt). Alle Zuordnungen sind **gleichrangig**, es gibt keinen Haupteintrag: Es ist ein Dokument, das an jedem Eintrag erscheint; Versionen, Angaben, Steuerjahr und Aufbewahrung gelten überall. Die Liste zeigt unter dem Dateinamen „Auch bei: …“ mit Links zu den anderen Einträgen. |
| 229 | Protokoll der Zuordnung | Hinzufügen schreibt „Dokument zugeordnet“, Lösen „Dokument vom Eintrag gelöst“, je Eintrag mit dessen Eigentümer (35). Einträge, die der Aufrufer nicht sieht, bleiben unverändert zugeordnet, auch wenn er die Liste neu setzt; vorher lehnte der Server das mit 403 ab. Hinzufügen geht nur zu Einträgen außerhalb des Papierkorbs, lösen auch von einem gelöschten. |
| 230 | Verschieben | **Verschieben …** am Dokument löst es von dem Eintrag, an dem man es gerade sieht, und ordnet es einem anderen zu, über Typen und Bereiche hinweg. Weitere Zuordnungen bleiben; Einträge, zu denen es schon gehört, stehen nicht zur Wahl. Nötig sind Bearbeitungsrechte an Quelle und Ziel. Kein eigener Endpunkt: Verschieben ist eine neue Zuordnung (`PUT /api/documents/{id}/objects`) und steht als Lösen und Zuordnen im Protokoll. |
| 231 | Löschen bei mehreren Einträgen | Gehört das Dokument auch zu anderen (sichtbaren) Einträgen, nennt die Abfrage sie und bietet **Überall löschen** (wie bisher: Papierkorb, bei allen Einträgen weg) und **Nur hier entfernen** (nur lösen, nichts im Papierkorb). „Aufräumen“ nennt die Einträge ebenfalls. Einträge, die der Aufrufer nicht sieht, werden nicht genannt. |

## Runde 38 (30.11.2026, Design wie myLife, Profilbild)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 232 | Profilbild | Wie in myLife (dort „Details“) kann jedes Konto unter **Konto → Details** ein Bild hinterlegen; es steht dann **oben rechts statt des Kontosymbols**, im Browser und im Desktop-Client. Anders als in myLife (Ende-zu-Ende im Tresor) liegt es wie die Dokumente **verschlüsselt im BlobStore** (22), am Konto stehen nur Verweis und Art. Erlaubt sind **JPEG und PNG bis 5 MB**, erkannt am Inhalt, nicht an der Angabe des Browsers (wie Bilder im Editor, 194); WebP nicht, weil der Server es nicht prüfen kann. Ein neues Bild ersetzt das alte, Entfernen löscht es (nach Rückfrage, kein Papierkorb). Jeder sieht nur sein eigenes Bild. Protokoll: „Profilbild geändert“, „Profilbild entfernt“. Name und E-Mail-Adresse stehen auf der Seite nur zur Ansicht; sie ändert weiterhin der Administrator. |
| 233 | Design | Zu 79: Das Design von myLife wird **vollständig** übernommen (rixio, gemeinsames `EckisTheme`, 55, 71), **auch die Akzentfarbe: riXio-Orange #FAA500** statt Petrol (`AppAccent.MyLife`), mit denselben Bernstein-Tönen für Schrift im hellen Modus. Das Logo behält seine Form (zwei Blätter, Schriftzug „my“ im Akzent und „Docs“ in der Textfarbe); die Zeilen auf dem Blatt sind jetzt orange. Ergänzt sind die Stile für das Profilbild (rund, Initialen ohne Bild) und das Bild in der Kopfzeile, wie in myLife. |
| 234 | Layoutvorlage in Orange | Zu 190: Auch die mitgelieferte Layoutvorlage **„myDocs Standard“** nimmt das Orange (Linien und Tabellenkopf #FAA500 mit dunkler Schrift, Titel, Kopfzeile und Links in #8A5800, Tabellenstreifen #FFF5E0). Sie kommt als **Revision 2**: Bestehende Installationen bekommen beim Start eine neue Version der Vorlage. Kapiteldokumente, die an die alte Layoutversion gebunden sind, bleiben in Petrol, bis man **PDF mit aktueller Vorlage neu erzeugen** wählt (189); eigene Layoutvorlagen bleiben unverändert. |

## Runde 39 (30.11.2026, Dokumentnummer)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 234 | Dokumentnummer | Jedes Dokument hat eine feste Nummer **D-000123**: ein Zähler über alle Dokumente und Jahre (Sequenz `document_numbers` in PostgreSQL), sechs Stellen, danach einfach mehr. Vergeben beim Anlegen, gleich über welchen Kanal, auch im Posteingang; nie geändert und nie neu vergeben, auch nicht nach dem Löschen. Bestehende Dokumente bekommen sie bei der Migration **nach dem Anlagedatum**, gelöschte im Papierkorb eingeschlossen. Nach einer Rücksicherung läuft der Zähler hinter der höchsten Nummer der Sicherung weiter; nur die Nummer eines Dokuments, das schon vor der Sicherung endgültig gelöscht war und die höchste hatte, kann dann noch einmal vorkommen. Angezeigt in der Dokumentliste vor dem Dateinamen, im Dialog **Bearbeiten**, im Posteingang, bei den Steuern und in der Suche. Die Suche findet `D-000123`, `d-123` und `D123` direkt, mit den üblichen Rechten. |
| 235 | Nummer in Kapiteldokumenten | Zu 195, 196, 201: Links gehen auch per Nummer, `[[dokument:D-000123\|Text]]`; der Dialog „Verweis einfügen“ schreibt weiter die Kennung. **Mitgeltende Dokumente** haben die Spalte **Nr.** (die Nummer steht im Vorspann der Fassung, Fassungen von davor bleiben ohne Spalte). Ein Link per Nummer auf ein Dokument, das die speichernde Person nicht sieht, erscheint nur mit Nummer und Linktext, nie mit Titel; ein Link auf das Dokument selbst zählt nicht. Neuer Platzhalter `{{Dokumentnummer}}` in Kapitel- und Layoutvorlagen sowie in Word- und LibreOffice-Vorlagen; bei Dateivorlagen wird die Nummer vor dem Anlegen vergeben, damit sie in der Datei steht. |

## Runde 40 (30.11.2026, Korrespondenz und Schule / Ausbildung)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 236 | Korrespondenz | Zu 7, 21 und 144: Zusatztyp **Korrespondenz** (`correspondence`, MyCommon 0.5.0) für Schreiben ohne passenden Eintrag, **ein Eintrag je Angelegenheit**, etwa „Nebenkosten 2025 – Hausverwaltung“. Er steht im gemeinsamen **Bereich 6 „Urkunden & Dokumente“** (wie das Steuerjahr in 13; myLife sieht ihn nie). Felder: Gegenüber (Kontakt), Aktenzeichen / Zeichen der Gegenseite, begonnen am, Bezug (Vertrag, Versicherung, Kredit, Konto, Immobilie, Fahrzeug, Steuern, Arbeit, Rente, Urkunde, Anschaffung oder Rechnung). Das Aktenzeichen heißt `caseNumber` und zählt damit für die Zuordnungsvorschläge im Posteingang (175). Neues Muster **Angelegenheit**: offen → erledigt (mit Datum) → archiviert; erledigt läuft nicht mehr, kommt noch ein Brief, geht sie wieder auf. Die Briefe hängen als Dokumente daran und behalten ihre Aufbewahrung nach Dokumentart (Brief 3 Jahre). |
| 237 | Schule / Ausbildung | Zu 7: Zusatztyp **Schule / Ausbildung** (`education`) **je Person und Station**: Art (Schule, Studium, Berufsausbildung, Weiterbildung / Kurs, Sonstiges, Pflicht), Person (vorerst Text wie bei Arzt / Behandlung, 178), Einrichtung (Kontakt), Beginn, Ende, Abschluss. Im gemeinsamen **Bereich 0 „Über mich“**, ohne Lebenszyklus und ohne Frist. Zeugnisse und Bescheinigungen hängen als Dokumente daran, als „Urkunde / Nachweis“ dauerhaft aufbewahrt. Damit sind die Zusatztypen aus 7 vollständig; „Gesundheitsunterlagen“ sind Arzt / Behandlung (178), „Garantie“ steckt in der Anschaffung (177). |

## Runde 41 (30.11.2026, Meldungen an Administratoren)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 238 | Was gemeldet wird | Bisher fielen Probleme nur auf, wenn jemand auf den Seiten „Sicherung“ und „Einstellungen“ oder im Protokoll nachsah. Jetzt prüft myDocs **alle 5 Minuten** vier Arten: **Sicherung** (letzter Lauf fehlgeschlagen oder seit **2 Tagen** keine neue), **Mailversand** (in den letzten 24 Stunden aufgegebene Mails oder Mails, die seit drei Versuchen hängen, also Fehler beim Einliefern an den SMTP-Server; Rückläufer, die erst später als Mail zurückkommen, sieht myDocs nicht; Meldungen an Administratoren zählen nicht mit, sonst meldete sich ein kaputter Versand über sich selbst), **Mail-Eingang** (Postfach seit **30 Minuten** nicht erreichbar oder Anmeldung abgelehnt; abgelehnte Mails sind kein Problem und bleiben im Protokoll, 149) und **Verarbeitung** (fehlgeschlagene Aufträge, 24). |
| 239 | Wann | Ein neues Problem geht **sofort** an alle aktiven Administratoren mit zweitem Faktor. Dieselbe Art meldet sich erst wieder, wenn sie zwischendurch behoben war, oder **frühestens nach 24 Stunden, wenn Neues dazukam** (weitere Fehlversuche, weitere Mails oder Dateien). Gespeichert in der Tabelle `admin_alerts`, eine Zeile je Art; sie verschwindet beim Beheben. Meldung und Behebung stehen im gesamten Protokoll („Meldung an Administratoren“, „Problem behoben“). |
| 240 | Wege | **Mail** in der Sprache des Administrators mit Link auf den passenden Reiter der **Verwaltung** (Sicherung, E-Mail, Mail-Eingang oder Verarbeitung, 244), **Push** über ntfy an das eigene Thema (nur die Art des Problems, 47) und, solange das Problem besteht, ein rotes **Hinweisband** oben in der App mit **Nachsehen**. Ist der Mailversand gestört, bleiben Push und Hinweisband. Mails nennen die letzte Fehlermeldung, aber keine Inhalte, Dateinamen oder Empfänger; Mailadressen in Fehlermeldungen des Mailservers werden durch „…“ ersetzt. |

## Runde 42 (30.11.2026, Installer und automatische Aktualisierung des Desktop-Clients)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 241 | Installer und Aktualisierung | Statt der Archive aus 161 packt **Velopack 1.2.161** (Bibliothek im Client, `vpk` als lokales dotnet-Tool) je Plattform einen **Installer**: Windows `myDocs-win-x64-Setup.exe` (ohne Administratorrechte nach `%LOCALAPPDATA%\myDocs`, Startmenü, Deinstallation unter Apps), macOS `myDocs-osx-arm64-Setup.pkg` bzw. `-osx-x64-` (App unter „Programme“), Linux eine **AppImage**; dazu je Plattform eine portable Fassung ohne Aktualisierung. Jede Plattform ist ein eigener Velopack-**Kanal** (`win-x64`, `osx-arm64`, `osx-x64`, `linux-x64`). Die CI lädt vor dem Packen das letzte Release des Kanals, damit ein **Delta-Paket** entsteht; ein Tag `v*` legt wie bisher das GitHub-Release an, das jetzt auch die Feeds enthält. Der installierte Client sucht **beim Start (nach 30 Sekunden) und alle 6 Stunden** im öffentlichen Repository, lädt im Hintergrund und zeigt oben **„Version … ist geladen“** mit **Jetzt neu starten** (mit Rückfrage, weil ungespeicherte Änderungen im Editor verloren gehen; ausgecheckte Dateien bleiben). Wer nicht neu startet, bekommt das Update beim nächsten Start. Ein Client aus der Entwicklung oder die portable Fassung suchen nicht. |
| 242 | Version des Servers | Der Client aktualisiert sich **höchstens auf die Version seines Servers** (`/api/info`), nie darüber und nie zurück: Kommt ein Release, bevor die Synology aktualisiert ist, bleibt er beim Stand des Servers. Ohne Verbindung sucht er nicht. Damit das auch mit `latest` (Builds aus `main`) passt, zählen CI-Builds nicht mehr als `0.1.0-ci.N`, sondern als Vorabversion **nach dem letzten Tag** (`tools/ci-version.sh`, etwa `1.0.1-ci.57` nach `v1.0.0`); ein Server aus `main` liegt so immer über dem letzten Release. |
| 243 | Weiterhin nicht | **Keine Signatur** (wie 161): Ohne Apple Developer ID und Windows-Zertifikat warnen SmartScreen und Gatekeeper bei der Installation; Velopack kann später mit `--signAppIdentity`, `--notaryProfile` bzw. `--signParams` signieren, sobald es Zertifikate gibt. **Kein Tray-Symbol** (wie 160). |

## Runde 43 (30.11.2026, Verwaltung mit Reitern)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 244 | Verwaltung als eine Seite | Wie die Verwaltung in myLife: **Verwaltung** ist in der Seitenleiste ein einziger Link auf `/admin`, alle Punkte sind Reiter dieser Seite. Für alle **Protokoll** und **Papierkorb**. Administratoren sehen zuerst **Allgemein**, dann **E-Mail**, **Mail-Eingang**, **ntfy**, **Verarbeitung**, **Formate**, **PDF**, **Sicherung**, **Benutzer**, **Protokoll**, **Papierkorb** und **Gesamtes Protokoll**. Allgemein bis ntfy und Sicherung teilen sich ein **Speichern** unter den Reitern; die übrigen Reiter speichern selbst. `?tab=` öffnet einen Reiter (Anleitung, Hinweisband, Mails). Die alten Adressen `/admin/settings`, `/admin/users`, `/admin/audit`, `/admin/backup`, `/account/audit` und `/trash` leiten in den passenden Reiter. |

## Runde 44 (30.11.2026, Details wie in myLife)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 245 | Name und Vorname | Wie „Details“ in myLife hat jedes Konto **Name** (Pflicht) und **Vorname** (freiwillig), je höchstens 100 Zeichen; der **Anzeigename** ist daraus abgeleitet „Vorname Name“ und bleibt gespeichert, damit Protokoll, Aufgaben, Vorlagen und Personen unverändert funktionieren. Anders als in 232 ändert **jeder seinen Namen selbst** unter **Konto → Details** (Seite wie in myLife: Bild links, Name, Vorname, E-Mail-Adresse und **Speichern** rechts); die Person des Kontos im Haushalt heißt danach genauso. Die **E-Mail-Adresse** bleibt nur zur Ansicht, sie steht seit dem Anlegen fest. Auch **Einrichtung** und der Benutzer-Dialog der **Verwaltung** fragen Name und Vorname getrennt ab. Bestehende Namen teilt die Migration am letzten Leerzeichen (das letzte Wort ist der Name); falsch geteilte Namen korrigiert jeder selbst. Protokoll: „Details geändert“ mit neuem Namen, in den Details der alte. |

## Runde 45 (30.11.2026, Sicherheit wie in myLife)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 246 | Sicherheit | Wie „Sicherheit“ in myLife: links **Passwort ändern** (aktuelles Passwort, neues mit Wiederholung, Stärkeanzeige und Einblenden, mindestens 12 Zeichen wie bei der Einrichtung), rechts die **Passkeys** als Tabelle mit **Bezeichnung**, **Eingerichtet** und **Zuletzt verwendet**; ein neuer Passkey braucht eine Bezeichnung. Darunter, anders als in myLife, die **Wiederherstellungscodes** des zweiten Faktors. Ein neues Passwort ändert den Security Stamp: **andere Browser und die Desktop-Clients sind abgemeldet** (Geräte müssen sich neu anmelden), der eigene Browser bleibt angemeldet. Ein falsches aktuelles Passwort zählt wie ein Fehlversuch bei der Anmeldung (Sperre nach fünf, 15 Minuten) und steht als „Anmeldung fehlgeschlagen“ im Protokoll; der Aufruf unterliegt derselben Begrenzung wie die Anmeldung. „Zuletzt verwendet“ merkt sich myDocs selbst in `passkey_uses`, weil Identity es nicht speichert; vor dieser Version benutzte Passkeys zeigen „–“ bis zur nächsten Anmeldung. Protokoll: „Passwort geändert“. |

## Runde 46 (30.11.2026, Geräte im Stil von myLife)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 247 | Geräte | myLife hat keine Geräte-Seite; **Konto → Geräte** übernimmt deshalb den Aufbau der Seiten aus myLife, wie die Passkeys unter „Sicherheit“ (246): Einleitung, Karte **Angemeldete Desktop-Clients** mit sortierbarer Tabelle (Gerät mit Symbol nach System und Chip **Dieses Gerät**, **Angemeldet am**, **Zuletzt aktiv**, **Letzte Adresse** als eigene Spalte), **Widerrufen** als Symbol mit Tooltip und Rückfrage, Fehler in der Karte. Beim eigenen Gerät sagt die Rückfrage, dass sich der Client sofort abmeldet. Eine zweite Karte **Einen Rechner anmelden** erklärt in zwei Sätzen, wie ein weiterer Rechner dazukommt, und verlinkt die Anleitung „Den Desktop-Client verbinden“. Server und Daten bleiben unverändert. |

## Runde 47 (30.11.2026, Benachrichtigungen wie die Erinnerungen in myLife)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 248 | Benachrichtigungen | **Konto → Benachrichtigungen** übernimmt den Aufbau der **Erinnerungen** aus myLife: Einleitung, je Weg eine Karte mit Überschrift (**Tägliche Zusammenfassung** mit Schalter, Uhrzeit und Sprache der Mails; **Push-Nachrichten (ntfy)** mit Thema und **Zufällig**; für Mitglieder **Mail-Eingang**), **Speichern** rechts, daneben **Speichern und testen**. Wie in myLife „was der Server weiß“ steht darunter ein Hinweis, **wohin die Benachrichtigungen gehen**: Uhrzeit und Adresse der Zusammenfassung, das ntfy-Thema, sonst der Grund, warum nichts kommt (kein Mailversand, Zusammenfassung aus, kein Thema, kein ntfy). Er folgt dem gespeicherten Stand, nicht den Feldern. Fehler beim Laden zeigt die Seite statt sie leer zu lassen. Server und Daten bleiben unverändert. |

## Runde 48 (01.12.2026, Technik und Netzwerk)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 249 | Technik und Netzwerk | Zu 7 und 177: Neuer Bereich **17 „Technik & Netzwerk“** nur für myDocs (MyCommon 0.6.0) für die IT und alles Elektronische im Haushalt. **Technikgerät** (`techDevice`) ist **ein Eintrag je Gerät** mit Technik und Kauf zusammen: Art (Fernseher / Beamer, HiFi / Audio, Smart Speaker, Streaming / Receiver, Spielkonsole, Router / Modem, Switch / Access Point / Repeater, Server / NAS, PC / Mac, Laptop, Tablet, Smartphone, Drucker / Scanner, Smart Home, Kamera, Sonstiges; Pflicht), Marke / Modell, Seriennummer, Standort (Text, kein Ablageort: die Ablageorte bleiben für Unterlagen), Netzwerkanschluss (LAN, WLAN, ohne); nur bei LAN oder WLAN Netzwerk, Gerätename, IP- und MAC-Adresse; Betriebssystem / Firmware, Installationen & Dienste, Eintrag im Passwortmanager, Herstellerkonto (Online-Konto), Gerät für den Notfall (Verweis auf den gemeinsamen Typ **Gerät**, der nach myLife geht); dazu die Kauffelder der Anschaffung, Ablaufdatum = **Garantie bis**. Muster **Bestand** wie die Anschaffung, **Prüfung alle 12 Monate** und die Frist 4 Wochen vor dem nächsten Ende von Garantie oder Gewährleistung; Kaufbelege bleiben, solange das Gerät da ist. Die Anschaffung bleibt für Möbel, Haushaltsgeräte, Werkzeug und Fahrräder. **Netzwerk** (`network`) ist ein Eintrag je Netz: Art (Heimnetz, Gastnetz, IoT / Smart Home, VPN, Sonstiges), Internetanschluss (Vertrag), Router (Technikgerät), WLAN-Name, Eintrag im Passwortmanager, IP-Bereich, Gateway, DHCP-Bereich, DNS-Server, VLAN-ID, Fernzugriff & Portfreigaben; das Diagramm hängt als Dokument daran. Ohne Lebenszyklus, Prüfung alle 12 Monate. Passwörter stehen nie in myDocs, nur der Name des Eintrags im Passwortmanager. |

## Runde 49 (01.12.2026, Ausdünnen alter Versionen)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 250 | Ausdünnen alter Versionen | Zu 27: **Gestaffelt**, einmal täglich im Lauf des Papierkorbs (109), damit nie zwei Dienste zugleich Referenzen auf Dateien zählen. Jünger als **30 Tage** bleibt jede Version, bis **365 Tage** die letzte Version je Tag, danach die letzte je Monat (UTC); beide Fristen unter **Verwaltung → Allgemein** (1–365 bzw. bis 3650 Tage). **Standardmäßig aus**, der Administrator schaltet es ein; eine **Vorschau** zählt mit den Werten im Formular, was jetzt wegfiele. Immer bleiben die **erste** und die **aktuelle** Version und Versionen **mit Änderungsnotiz**. Gar nicht ausgedünnt werden Dokumente mit **dauerhafter Aufbewahrung** (von Hand oder nach Regel, 174), **ausgecheckte** Dokumente (156), Dokumente im Papierkorb und **Markdown-Dokumente** aus dem Editor, deren Fassungen das Änderungsverzeichnis bilden (200). Die Nummern der übrigen Versionen bleiben (Lücken statt Umnummerieren). Die Datei geht erst, wenn keine Version mehr auf sie verweist (99), mit ihren Ableitungen; der Suchtext wird neu berechnet. Je Dokument ein Eintrag „Alte Versionen ausgedünnt“ mit den entfernten Nummern im Protokoll. |

## Runde 50 (01.12.2026, Offline lesen im Desktop-Client)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 251 | Offline lesen | Zu 38: Im Desktop-Client macht ein Symbol am Eintrag ihn **auf diesem Rechner offline verfügbar** (je Gerät, nicht auf dem Server). Vorgehalten werden das **Datenblatt** (Eintrag, Titel und Typ der verknüpften Einträge, Namen der Personen) und die **aktuelle Version** jedes zugeordneten Dokuments, keine älteren Versionen, Vorgänge, Kommentare oder Historie. Alles liegt **verschlüsselt** im Ordner `offline` des Clients: AES-256-GCM in Blöcken von 1 MiB, der Schlüssel im Schlüsselspeicher des Systems wie das Refresh-Token (154). Abgleich beim Markieren, 30 Sekunden nach dem Start und dann **stündlich**, solange der Server erreichbar ist, dazu **Jetzt abgleichen** auf der Seite **Offline verfügbar**; neue Versionen ersetzen die alte Kopie, gelöschte oder nicht mehr sichtbare Einträge fallen mitsamt Markierung heraus. Ohne Server zeigt der Client statt „Keine Verbindung“ die **Offline-Seite**: Liste mit Filter nach Titel, Datenblatt (Verweise nur auf ebenfalls offline vorhandene Einträge) und Dokumente zum Öffnen, schreibgeschützt und kurz entschlüsselt im Ordner `open` wie bisher. Nur lesen. **Abmelden oder Widerruf** löscht Kopien und Schlüssel. Der Server protokolliert das Laden als Öffnen mit „(offline)“. |

## Runde 51 (01.12.2026, WebDAV für Office)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 252 | WebDAV für Office | Zu 17: Im **Browser** zeigen Office-Dateien (doc/docx/docm/dot/dotx/rtf/odt, xls/xlsx/xlsm/csv/ods, ppt/pptx/pptm/odp) **In Word/Excel/PowerPoint bearbeiten**, im Menü dazu **In LibreOffice bearbeiten** und **Adresse zum Bearbeiten kopieren**; im Desktop-Client bleibt der Check-out. Der Knopf holt vom Server eine Adresse `/dav/{schlüssel}/{dateiname}` und öffnet sie über `ms-word:ofe\|u\|…` (bzw. `ms-excel`, `ms-powerpoint`) oder `vnd.libreoffice.command:ofe\|u\|…`. **Keine Anmeldung in Office**, weil Office keinen zweiten Faktor kennt: Der Schlüssel (32 Byte Zufall, in der Datenbank nur als SHA-256, nie im Protokoll der Anfragen) gilt für **ein Dokument und eine Person**, 24 Stunden ab der letzten Anfrage; Aufheben der Sperre beendet ihn, ein neuer Link ersetzt den alten. Bei jeder Anfrage prüft der Server Konto (aktiv, Mitglied) und Rechte am Dokument. Kein Netzlaufwerk, keine App-Passwörter. Der Link sperrt das Dokument wie ein Check-out (156) mit eigener Art `webdav`; eine andere Sperre, auch der Check-out derselben Person, geht vor. **Jede Speicherung ist eine Version** (unverändert oder leer: keine); hat jemand anderes inzwischen eine Version hochgeladen, entsteht ein Konfliktdokument (158), und weitere Speicherungen gehen dorthin. LOCK verlängert, UNLOCK (Office schließt) hebt die Sperre auf; der Link bleibt bis zum Ablauf. WebDAV nur im nötigen Umfang: OPTIONS (auch an `/` und `/dav`), PROPFIND, PROPPATCH (bestätigt, speichert nichts), GET, HEAD, PUT, LOCK, UNLOCK; Hilfsdateien, Anlegen, Löschen, Verschieben und Kopieren lehnt der Server ab. Protokoll: Auschecken und Einchecken mit „WebDAV“, Versionen mit „(WebDAV)“. Voraussetzung ist HTTPS mit gültigem Zertifikat; die Adresse kommt aus „Adresse der Instanz“ in den Einstellungen. |

## Runde 52 (02.12.2026, Dokumentarten verwalten)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 253 | Dokumentarten verwalten | Zu 20, 28, 174 und 179: **Verwaltung → Dokumentarten** (nur Administratoren, gilt für die ganze Installation, neben „Formate“). Für **alle** Arten, auch die eingebauten: **Name**, **Frist** und **aktiv/deaktiviert**. **Name:** ein eigener Name gilt für beide Sprachen; ohne ihn bleibt die eingebaute Übersetzung; der Schlüssel (`invoice`) ändert sich nie; nach einer Umbenennung werden die Suchtexte der Dokumente dieser Art neu berechnet. **Frist:** Bezugspunkt (Dokumentdatum, Jahresende, Ende der Einträge, dauerhaft oder **keine Frist**) und 0–30 Jahre; bei „Ende der Einträge“ heißt 0 „bis zum Ende“. Die Sonderregel für Anschaffung und Technikgerät (179, 249) bleibt im Code und gilt auch für eigene Arten. Eine geänderte Frist gilt **rückwirkend** für alle Dokumente der Art ohne Frist von Hand; vorher zeigt die Verwaltung „X Dokumente werden sofort fällig“ zum Bestätigen. Gelöscht wird nie automatisch. **Deaktiviert:** nicht mehr in den Auswahllisten für neue Zuordnungen (Dokument, Posteingang, Neues Dokument, Vorlage); vorhandene Dokumente behalten die Art, sie wird angezeigt und ihre Frist gilt weiter; im Suchfilter bleibt sie, solange Dokumente sie haben. Der Server weist eine deaktivierte Art beim Zuweisen ab, außer das Dokument oder die Vorlage hat sie schon. Eine Vorlage mit deaktivierter Art setzt sie beim Anlegen trotzdem; die Vorlagenliste zeigt einen Hinweis. **Eigene Arten:** mit Name und Frist anlegen, Schlüssel `custom-` und 16 Hexziffern; löschen nur, solange kein Dokument (auch im Papierkorb) und keine Vorlage sie verwendet. **Eingebaute** lassen sich nicht löschen, nur deaktivieren; **Zurücksetzen** stellt Name, Frist und aktiv wieder her. **Reihenfolge:** alphabetisch nach Namen, „Sonstiges“ am Ende. **Technik:** Einstellungen als JSON in `system_settings` (`documents:kinds`, nur Abweichungen vom Grundbestand und eigene Arten), keine Migration; Grundbestand und Vorschlagsfristen bleiben in `MyDocs.Shared` (`DocumentKinds`, `RetentionRules`), `DocumentKindCatalog` legt beides zusammen. `GET /api/document-kinds` für alle, `/api/admin/document-kinds` zum Verwalten. Änderungen stehen im Protokoll („Dokumentart geändert“ mit Name und Änderung). Der Desktop-Client lädt die Liste vom Server und behält den zuletzt geladenen Stand. |

## Runde 53 (02.12.2026, Regeln für den Posteingang)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 254 | Regeln für den Posteingang | Zu 20, 175 und 207: Unter **Verwaltung → Posteingangsregeln** pflegt der Administrator eine **geordnete Liste** von Regeln (als JSON in `system_settings`, höchstens 100). **Wenn:** Eingangskanal (Upload, Desktop, Kamera, Scan, Mail; leer = alle) und/oder **Stichwörter** (alle oder eines genügt, je mindestens 3 Zeichen), gesucht in Titel, Herkunft (Mail-Betreff), Dateinamen und erkanntem Text, ohne Groß-/Kleinschreibung, Bindestriche wie Leerzeichen. **Dann** (mindestens eins): **Titel**, **Dokumentart** (nur aktive Arten aus 253), **Eintrag vorschlagen**, **Posteingang einer Person** (Mitglied mit Konto). Die Regeln greifen nur im Posteingang, **beim Eingang** (Kanal, Dateiname, Betreff) und **noch einmal nach der Texterkennung**; von oben nach unten setzt die erste passende aktive Regel, die ein Feld vorgibt, dieses Feld. Weitergeleitet wird **nur aus dem Haushalt** in einen privaten Posteingang, nie ein privates Dokument zu anderen. Vorgeschlagene Einträge berechnet der Server wie 175 beim Anzeigen, nur aus Einträgen, die die Person sieht; sie stehen vor den übrigen Vorschlägen („Regel …“) und sind in der Zuordnung **schon ausgewählt**. **Zugeordnet wird weiter von Hand.** Jede Änderung am Dokument steht mit den Namen der Regeln im Protokoll („Regel für den Posteingang angewendet“), Änderungen an den Regeln als „Einstellungen geändert“. Später denkbar: Dokumentdatum, Vorgang (Steuerkategorie: 255). |

## Runde 54 (02.12.2026, Steuerkategorie aus Posteingangsregeln)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 255 | Steuerkategorie aus Posteingangsregeln | Zu 207 und 254: Eine Posteingangsregel kann als weitere Wirkung eine **Steuerkategorie** vorgeben. Sie setzt kein Steuerjahr am Dokument, sondern wird zum **Steuervorschlag** (207) und geht dort den Stichwörtern vor: Im Posteingang ist „Steuerlich relevant“ mit Jahr und Kategorie vorausgefüllt, auf der Seite „Steuern“ steht das Dokument unter den Vorschlägen. Übernommen wird weiter von Hand; wer das Steuerjahr leert, lehnt den Vorschlag ab. Es gilt die **erste passende aktive Regel mit Steuerkategorie**, nur solange das Dokument im Posteingang liegt; berechnet wird mit dem Suchtext, also beim Eingang, nach der Texterkennung und bei jeder Änderung. Das **Jahr** wie bei den Stichwörtern: ausdrücklich im Text genannt, sonst aus dem Dokumentdatum nach der Regel der Kategorie (Bescheid: Vorjahr; Lohn, Renten, Kapital, Vorsorge: Vorjahr bei Dokumenten aus dem ersten Halbjahr; sonst das Jahr des Dokuments). Als Hinweis erscheint „erkannt: Regel „…““; dafür merkt sich das Dokument, dass der Vorschlag aus einer Regel stammt (`suggested_tax_by_rule`, Hinweis bis 100 Zeichen wie der Name einer Regel). Kein Eintrag im Protokoll, weil am Dokument nichts geändert wird. |

## Runde 55 (02.12.2026, Platzhalter und Datum aus dem Text)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 256 | Platzhalter und Datum aus dem Text | Zu 254: Im **Titel einer Posteingangsregel** stehen Platzhalter für das Datum, an dem die Regel greift (Ortszeit des Servers): `{JJJJ}` Jahr, `{JJ}` Jahr zweistellig, `{MM}` Monat, `{TT}` Tag, dazu englisch `{YYYY}`, `{YY}`, `{DD}`; Groß-/Kleinschreibung egal, unbekannte Platzhalter bleiben stehen. **Dokumentdatum:** Im Posteingang stehen unter dem Feld bis zu **fünf Datumsangaben aus dem erkannten Text** in ihrer Reihenfolge, ein Klick übernimmt eine; berechnet beim Anzeigen aus den ersten 20.000 Zeichen, nichts gespeichert. Erkannt werden Zahlen (`01.04.2026`, `1.4.26`, `1-4-2026`, `1/4/2026`, `2026-04-01`) und Monatsnamen deutsch und englisch, ausgeschrieben oder abgekürzt (`8. Juli 2026`, `Jan 5, 26`, `January 5th, 2026`, `5-Jan-2026`). Punkt und Bindestrich heißen Tag.Monat.Jahr; beim Schrägstrich ebenso, außer nur Monat/Tag ergibt ein Datum (`4/25/2026`). Zweistellige Jahre sind 20xx bis 20 Jahre voraus, sonst 19xx; nur Jahre ab 1990 bis zehn Jahre voraus. Übernommen wird von Hand. |

## Runde 56 (02.12.2026, Platzhalter für das Vorjahr)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 257 | Platzhalter für das Vorjahr | Zu 256: `{VORJAHR}` (englisch `{LASTYEAR}`) im Titel einer Posteingangsregel ist das Jahr vor dem Datum, an dem die Regel greift, etwa „Lohnsteuerbescheinigung {VORJAHR}“ → „Lohnsteuerbescheinigung 2025“ bei Eingang im Jahr 2026. Für Bescheinigungen und Bescheide, die für das vergangene Jahr gelten. |

## Runde 57 (03.12.2026, automatisch zuordnen und erneut analysieren)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 258 | Automatisch zuordnen, erneut analysieren | Ändert 254 („Zugeordnet wird weiter von Hand“) und 256. Eine Posteingangsregel mit mindestens einem Eintrag kann **automatisch zuordnen** (Standard aus): Passt sie, kommt das Dokument ohne Rückfrage an die Einträge aller passenden automatischen Regeln und verlässt den Posteingang. Vorschläge anderer Regeln sowie Treffer über Nummern und IBAN lösen nichts aus. **Zeitpunkt:** sobald der Text erkannt ist; scheitert die Erkennung, bleibt das Dokument liegen. In myDocs geschriebene Dokumente ordnet nur die erneute Analyse zu. **Angaben:** Dokumentdatum nur, wenn es fehlt und im Text genau eines steht; Steuerjahr und -kategorie nur aus einer Regel, Stichwort-Vorschläge bleiben offen. Platzhalter im Titel verwenden das **Eingangsdatum**. **Privatgrenze:** Ein privates Dokument kommt nie an einen Eintrag, den mehr Personen sehen; es wartet dann im Posteingang. Für den Posteingang des Haushalts gilt sie nicht; was eine Regel an eine Person weitergibt, ist ab dann privat. **Nachsehen:** Der Posteingang zeigt unter **Automatisch zugeordnet** die letzten 30 Tage mit Regel und Einträgen; **Zurück in den Posteingang** löst alle Einträge (die Person muss jeden ändern dürfen) und sperrt weiteres automatisches Zuordnen bis zur nächsten Analyse von Hand. **Erneut analysieren** wendet die Regeln noch einmal an, einzeln und über die Mehrfachauswahl, für alle Dokumente, die man bearbeiten darf; der Text wird nur neu erkannt, wenn er fehlt. Bei **abgelegten Dokumenten** überschreiben Regeln Titel, Dokumentart und Steuerkategorie ohne Rückfrage; Datum und Steuerjahr bleiben, Einträge kommen nur durch automatische Regeln hinzu. Nach dem Anlegen oder Ändern einer Regel bietet die Verwaltung an, die Regeln auf den eigenen Posteingang und den des Haushalts anzuwenden. |

## Runde 58 (03.12.2026, Archiv und Papierkorb in jeder Liste)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 259 | Archiv und Papierkorb in jeder Liste | Über den Listen von Dokumenten, Einträgen, Zahlungen, Vorgängen und Vorlagen steht ein Umschalter **Aktuell, Archiv, Papierkorb**. Ins **Archiv** kommt ein Dokument **von Hand** oder **von selbst**, solange alle seine Einträge beendet, ersetzt, abgegeben, erledigt oder archiviert sind; läuft einer wieder, ist es wieder aktuell. Das Automatische wird berechnet, nicht gespeichert, und lässt sich von Hand nicht aufheben. **Suche**, **Steuern** (samt ZIP) und **Aufräumen** zeigen Archiviertes weiter mit an. Einträge bleiben bei 29. Vorgänge: erledigte im Archiv, verworfene im Papierkorb; Vorlagen: ausgeblendete im Archiv. Der Posteingang hat kein eigenes Archiv und zeigt dort alle archivierten Dokumente. |

## Runde 59 (04.12.2026, Verträge importieren)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 260 | Verträge & Abos importieren | Im Bereich **Verträge & Abos** liest **Importieren** eine Abo-Liste als **CSV** mit deutschen Spaltennamen. Was nicht in der Datei steht (Eigentum, Zuständigkeit, Inhaber, Kündigungsfrist, Sonderkündigung), wird **einmal für alle** gefragt, ebenso die Zuordnung der Kategorien und Zahlungskonten. Danach zeigt eine **Kontrolle** jede Zeile: abwählen, einzeln ändern, dann importieren. Gleichnamige Verträge sind abgewählt. Verträge mit vergangenem Ende kommen auf Wunsch als **beendet** an, ohne Folgevorgänge (10). Einen Rhythmus, den der Katalog nicht kennt (alle 2 Jahre), rechnet der Import auf das Jahr um. Spalten ohne eigenes Feld landen in den Notizen. |

## Runde 60 (04.12.2026, Abos: Termine, Preise und Kalender)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 261 | Termine von Verträgen & Abos | Ersetzt für Verträge die Frist „Ablaufdatum minus Kündigungsfrist“. Neue Felder im gemeinsamen Katalog: **Beginn**, **Abbuchung ab** (leer: Beginn), **Danach** (läuft unbefristet weiter, verlängert sich um 1 bis 24 Monate, endet von selbst). Die **Kündigungsfrist** ist eine Auswahlliste, auch bei Versicherungen; alte Freitexte werden beim Start umgestellt, Unklares kommt in die Notizen. Fehlt „Danach“, gilt der Zahlungsrhythmus; fehlt die Frist, gilt 1 Monat bei Mindestlaufzeit oder Verlängerung ab 3 Monaten, sonst der letzte Tag des Zeitraums. Beides ist als **angenommen** gekennzeichnet. Der Vorgang „Kündigen oder verlängern?“ entsteht nur, wenn am Vertrag **An Kündigung erinnern** (1, 2, 4, 8 Wochen vorher) gewählt ist; neue Verträge: nicht, bestehende mit Enddatum: 4 Wochen. Gekündigte und von selbst endende Verträge werden nach ihrem Ende automatisch **beendet**. Die Liste zeigt nächste Abbuchung, Kündbar bis und die Summe der nächsten 30 Tage; die **Monatsübersicht** (12 Monate) gibt es im Bereich und unter Zahlungen, dort für alle Zahlungen. |
| 262 | Preisverlauf | Jeder Vertrag hat eine **Preisliste** mit „gültig ab“. Beim Ändern des Betrags fragt myDocs: neuer Preis ab einem Tag oder nur Korrektur. Angekündigte Preise gelten ab ihrem Stichtag von selbst. Bisherige Abbuchungen und die Summe werden aus Beginn und Rhythmus **berechnet**, nicht gespeichert; der älteste Preis gilt rückwirkend und ist als geschätzt gekennzeichnet. Die Preisliste bleibt in myDocs, myLife bekommt den aktuellen Preis. Die Startseite zeigt die Preisänderung zum Vorjahr je Benutzer **auf Wunsch** (Standard aus), nur für Verträge, die damals schon liefen. |
| 263 | Kalender-Abo | Unter **Konto → Kalender-Abo** legt jeder eine **geheime Adresse** an, die sich erneuern und abschalten lässt (gespeichert nur als SHA-256, im Protokoll der Anfragen verdeckt). Drei Schalter: letzte Kündigungstage (nur Verträge mit Erinnerung) und Vertragsenden an, Abbuchungen mit Betrag aus. Enthalten sind nur Verträge, für die man zuständig ist oder die einem gehören; die Rechte gelten bei jedem Abruf neu. Ganztägig, ohne Alarm. |

## Runde 61 (04.12.2026, Vorlagen bearbeiten)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 264 | Vorlagen bearbeiten | Ändert 190 („nur ausblenden“). Mitglieder ändern auch **mitgelieferte Vorlagen**: Name, Angaben und Inhalt; löschen lassen sie sich weiter nicht. Ein eigener Name ersetzt den übersetzten überall. Neue Revisionen von myDocs überschreiben geänderten Inhalt **nicht**; die Liste zeigt „neuer Stand verfügbar“, und **Auf mitgelieferten Stand zurücksetzen** übernimmt ihn. Den Inhalt von Kapitel- und Textvorlagen bearbeitet man **im Editor** (ohne Bilder, ohne Arbeitsstand), Word, Excel und PowerPoint im Browser über **WebDAV** (252). Jede Speicherung ist eine neue Version, frühere lassen sich ansehen und **wiederherstellen**. Vorlagen haben keine Sperre: Im Editor meldet myDocs eine neuere Version, in Office gilt die letzte Speicherung. |

## Runde 62 (15.12.2026, Hilfefenster wie in cleverProducts)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 265 | Hilfefenster | Nach dem Vorbild von cleverProducts fährt die Hilfe **von rechts** herein (❓ oben in der Leiste); Seite und Dialoge rücken ein, sodass man daneben weiterarbeitet. Unter 960 px liegt das Fenster über der Seite. Zwei Reiter: **Hilfe** folgt der angezeigten Seite, dem Reiter oder dem offenen Dialog (dort ein eigenes ❓) und zeigt die passenden Themen der Anleitung; **Erste Schritte** ersetzt die Seite „Tutorial“ (224, 225): dieselben zwölf Kapitel als Module mit Schritten zum Abhaken, manche haken sich beim Öffnen der passenden Seite von selbst ab. Module für eine Rolle sieht angemeldet nur diese Rolle. `/tutorial` bleibt gültig und öffnet das Fenster. Nach der ersten Anmeldung öffnet es sich auf breiten Bildschirmen einmal von selbst. **Offen/zu, Reiter und Fortschritt liegen je Konto im Browser** (`localStorage`), nicht auf dem Server: keine Migration, dafür gilt der Stand nur auf diesem Gerät. Die Anmelde- und Einrichtungsseiten haben kein Hilfefenster. Die **Anleitung** (`/guide`) bleibt als Seite. |

## Runde 63 (17.12.2026, Wiedervorlage für Dateien)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 266 | Wiedervorlage an der Datei | Zu 11 und 13: Jede Datei kann **eine** Wiedervorlage haben, auch im Posteingang: **Datum**, **Intervall** in Monaten (freiwillig, 1–120), **zuständige Person** (vorbelegt mit der, die sie anlegt) und **Hinweis**. Sie steht am Dokument (`documents.reminder_*`). Am Stichtag legt der Wiedervorlage-Dienst einen Vorgang der neuen Art **Wiedervorlage** (`document`) an, der über `tasks.document_id` auf das Dokument zeigt; Startseite, tägliche Zusammenfassung, Push, Zurückstellen und Eskalation gelten wie sonst. Setzen im Menü der Datei, in der Vorschau, im Posteingang (auch ohne zuzuordnen) und per Mehrfachauswahl; dort werden vorhandene nach einem Hinweis ersetzt. |
| 267 | Abschluss und Wiederholung | Erledigen **ohne Pflichtergebnis** (anders als 15); „zuletzt geprüft“ am Eintrag ändert sich nicht. Einmalige entfallen danach. Mit Intervall zählt der nächste Termin **ab dem geplanten Tag**, gerechnet vom ersten Termin der Reihe (der 31. bleibt der 31.), bis zum ersten in der Zukunft. **Verwerfen** überspringt nur diesen Termin. Ein **neues Datum** an der Datei verwirft den offenen Vorgang, ohne Begründung; Zurückstellen im Vorgang bleibt bei 30 Tagen mit Begründung (16) und verschiebt den Rhythmus nicht. |
| 268 | Rechte, Archiv, Papierkorb | Setzen und ändern darf, wer die Datei bearbeiten darf; **erledigen**, zurückstellen und kommentieren auch die zuständige Person, selbst wenn sie nur liest. Wählbar ist nur, wer die Datei sieht. Den Vorgang sieht nur, wer die Datei sieht (100, 142), auch in Zusammenfassung und Eskalation. Verliert die Person den Zugriff, geht die Zuständigkeit an die des Eintrags bzw. des Posteingangs. Im **Archiv** bleibt die Wiedervorlage aktiv (anders als 29), im **Papierkorb** ruht sie: Der offene Vorgang wird verworfen und nach dem Wiederherstellen neu angelegt. Geht das Dokument endgültig, gehen seine Vorgänge mit. An myLife geht nichts davon. |
| 269 | Anzeige | Markierung an der Datei, auf der Startseite unter den Fristen der nächsten 90 Tage, auf der Seite **Vorgänge** als **Geplante Wiedervorlagen von Dateien**; der Vorgang steht auch am Eintrag der Datei. Das **Kalender-Abo** (263) hat dafür einen vierten Schalter, **aus**, auch bei bestehenden Abos, weil der Titel der Datei an den Kalenderanbieter geht; enthalten sind nur Wiedervorlagen, für die man zuständig ist. Ergänzt 132: Mails nennen bei Wiedervorlagen den **Titel der Datei**, keine Inhalte. |

## Runde 64 (17.12.2026, Anleitung im Hilfefenster)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 270 | Anleitung neben der Arbeit | Ersetzt in 265 Reiter, Inhalt und Abhaken; Vorbild ist jetzt **cleverDocs**. Das Fenster rechts (380 px, rückt Seite und Dialoge ein) zeigt die **Anleitung selbst**: oben die Themen zur angezeigten Seite, zum Reiter oder Dialog, darunter **Suche** und alle Teile. Ein **geöffnetes Thema bleibt stehen**, wenn man die Seite wechselt, einen Dialog öffnet, das Fenster schließt oder neu lädt, samt Leseposition; nur die Übersicht folgt der Seite. Anders als in cleverDocs gibt es **keine eigenen Kurztexte je Fenster**, damit die Anleitung nur einmal gepflegt wird. |
| 271 | Bedienung | Statt der Reiter zwei Symbole oben: **Doktorhut** für die Ersten Schritte, **Fragezeichen** für die Anleitung (vom Thema zur Übersicht, von dort zu). Auf dem Handy fehlt der Doktorhut aus Platzgründen. Das Fragezeichen eines Dialogs zeigt immer dessen Themen und schließt nie. Unter 960 px liegt das Fenster über der Seite, schließt sich beim Sprung auf eine Seite, und das Fragezeichen führt an dieselbe Stelle zurück. |
| 272 | Erste Schritte ohne Haken | Die Kapitel sind nur noch zum Lesen: kein Abhaken, kein Fortschritt, kein automatisches Erkennen. Beim ersten Anmelden gehen sie auf breiten Bildschirmen weiter einmal von selbst auf. Schon gespeicherter Fortschritt im Browser wird nicht mehr gelesen. |
| 273 | Menü „Hilfe“ | Ändert 225: Unten in der Seitenleiste fasst die Gruppe **Hilfe** über „Konto“ **Erste Schritte** (öffnet das Fenster) und **Anleitung** (öffnet die Seite `/guide`) zusammen. Die Seite bleibt vorerst; jedes Thema hat dort **Rechts im Fenster öffnen**. |

## Runde 65 (17.12.2026, Version im Desktop-Client)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 274 | Version von Client und Server | Der Desktop-Client zeigte bisher nur die Version des Servers, obwohl Menüs und Seiten aus dem Client kommen; ein veralteter Client sah damit aktuell aus. Jetzt steht oben neben dem Logo die Version des **Clients** und in der Fußzeile beides: „Client 1.7.3 · Server 1.7.4-ci.95 (118)“. Ohne Verbindung steht dort nur die des Clients. Im Browser bleibt es bei der Version des Servers. |

## Runde 66 (18.12.2026, Tutorial zum Abhaken)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 275 | Tutorial | Ändert 272: Die **Ersten Schritte** heißen wieder **Tutorial** (Doktorhut, **Hilfe → Tutorial**, Fenster) und sind eine Einführung zum **Durcharbeiten und Abhaken**. Ein Lernpfad in der Reihenfolge, in der ein Haushalt startet, aus **13 Kapiteln** mit je 3 bis 6 **Aufgaben**: Willkommen, Konto absichern, Haushalt und Ablageorte, erste Einträge, Posteingang, Vorgänge und Wiedervorlage, Verträge und Abos, Überblick, Bestand pflegen, Dokumente schreiben, Desktop-Client, myLife, für Administratoren. Jede Aufgabe hat einen kurzen Text und meist **Hier hin**, das die passende Seite öffnet; das Fenster bleibt daneben. Kapitel und Aufgaben für eine Rolle sieht nur, wer sie hat (Gäste etwa nicht „Vorgang anlegen“). `/tutorial` bleibt gültig. |
| 276 | Abhaken | Von Hand oder **von selbst, wenn man es getan hat**: Der Server liefert je Aktion des **Protokolls** den letzten Zeitpunkt der Person, neue Einträge auch je Art (`object-created:insurance`); welche Handlung zu welcher Aufgabe gehört, steht nur im Inhalt der Oberfläche. Es zählt auch, was vor dem Tutorial oder im Desktop-Client geschah. Neu im Protokoll: **Wiedervorlage gesetzt**. Ein herausgenommener Haken bleibt weg, bis die Handlung danach noch einmal geschieht. **Brauche ich nicht** je Aufgabe und je Kapitel (zählt als erledigt, zurücknehmbar), **Von vorn beginnen** für alles, auch das Erkannte. Gespeichert wird **am Konto** (`tutorial_marks`), gleich auf allen Geräten; der Stand aus dem Browser (bis 1.7.2) wird nicht übernommen. |
| 277 | Fortschritt und Öffnen | Im Fenster ein Balken für alle Aufgaben, an jedem Kapitel „3 von 5“, ein Haken oder „Übersprungen“; am **Doktorhut** und hinter **Hilfe → Tutorial** die Zahl offener Kapitel. Abgeschlossen ist das Tutorial, wenn alle Kapitel erledigt oder übersprungen sind; dann gibt es einen **Glückwunsch**. Von selbst geht es weiter nur **einmal nach der ersten Anmeldung** auf breiten Bildschirmen auf; bestehende Konten bekommen ihre Haken aus dem Protokoll, das Fenster öffnet sich bei ihnen nicht. |
| 278 | CI | Ändert 161: Die **Desktop-Pakete** entstehen nur noch bei einem Tag `v*`. Mit `main` und Tag zugleich gepusht bekam der zweite macOS-Job oft keinen Runner, und `main` war rot, obwohl alles stimmte; installierte Clients aktualisieren sich ohnehin nur aus Releases. Zwei Tests, die selten zufällig scheiterten (Hauptschlüssel mit umgedrehten Wörtern, Mehrfachauswahl), prüfen jetzt sicher. |

## Runde 67 (18.12.2026, Menü „Einstellungen“)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 279 | Menü | Ändert 225: Der Menüpunkt **Verwaltung** heißt **Einstellungen** (englisch **Settings**), ebenso Seitentitel, Teil der Anleitung und alle Verweise in Tutorial, Anleitung, Einrichtung und Mails an Administratoren. Adresse (`/admin`), Reiter und Rechte bleiben gleich; das Kapitel **Für Administratoren** behält seinen Namen. |

## Runde 68 (18.12.2026, Anleitung mit dem Code abgeglichen)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 280 | Anleitung | Ändert 224: Alle Themen von Tutorial und Anleitung sind mit Oberfläche und Server abgeglichen; Falsches ist berichtigt (etwa Knöpfe beim Einrichten, „Neue Version hochladen“, „Änderungen“ statt „Verlauf“, Prüfregeln nur für einige Arten, Installer unter **Konto → Geräte**). Neu ist der Teil **Grundlagen** mit **Menü und Kopfleiste** (Sprache, Hell/Dunkel, Version), **Tutorial und Anleitung** und **Bereiche und Arten** mit allen Bereichen; ergänzt sind unter anderem Kommentare, Preise und Termine von Verträgen, Folgevorgänge bei „läuft ab“ und „abgelaufen“, PDF-Einstellungen, Vorlagen hochladen, Zurücksetzen per `reset-user.sh` und die Liste der Sicherungen. Neue Funktionen bekommen ihre Hilfe im selben Schritt. |

## Runde 69 (18.12.2026, beendete Verträge ausblenden)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 281 | Beendete Verträge | Im Bereich **Verträge & Abos** stehen Verträge im Zustand **beendet** nicht mehr in der Liste. Über der Liste zeigt **Beendete einblenden (n)** sie wieder, **Beendete ausblenden** nimmt sie heraus; beim Wechsel des Bereichs sind sie wieder ausgeblendet. Gekündigte bleiben sichtbar, bis sie enden. Nur in der Liste, nicht in der Monatsübersicht (beendete zahlen nichts); Suche, Zahlungen und das Archiv sind unverändert. Andere Bereiche mit Verträgen (Versicherungen, Konten, Kredite) bleiben, wie sie sind. |

## Runde 70 (18.12.2026, Versicherungen: Art alphabetisch, eigene Spalten)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 282 | Auswahl „Art“ | Die **Art einer Versicherung** steht im Formular **alphabetisch** nach ihrem Namen in der Sprache der Oberfläche, **Sonstige** am Ende. Umgesetzt in MyCommon (`ObjectCatalog.IsSortedByName`, `CatalogText.Options`), damit myLife dieselbe Reihenfolge bekommt; gespeichert werden weiter dieselben Schlüssel. Andere Listen bleiben in ihrer Reihenfolge, weil sie eine natürliche haben (Rhythmus, Fristen) oder kurz sind; weitere lassen sich in `SortedByName` aufnehmen. Wirkt in myDocs, sobald MyCommon in einer neuen Version eingebunden ist. |
| 283 | Spalten bei Versicherungen | Im Bereich **Versicherungen** ist die Spalte **Angaben** aufgeteilt in **Art** (der Versicherung) und **Versicherer**, beide sortierbar und vom Filter durchsucht; die Spalte mit der Art des Eintrags entfällt, weil alle Versicherungen sind. Weitere Bereiche mit nur einer Art können so eigene Spalten bekommen (`ColumnsByType` in `AreaPage`). |

## Runde 71 (18.12.2026, Firmen)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 284 | Firmen | Neue Art **Firma** im Bereich **Wichtige Kontakte** (im gemeinsamen Katalog, MyCommon, also auch in myLife): Titel = Name, dazu **Branche** (Versicherung, Bank, Versicherungsmakler, Versorger, Telekommunikation, Handel, Behörde, Sonstige), Telefon, E-Mail, Website, Adresse, **Telefon Schaden / Notfall**, **Kundenportal**, „Im Todesfall benachrichtigen“. Firmen gehören **immer dem Haushalt**, nie privat, damit ihr Name in allen Einträgen sichtbar ist (Server lehnt privat ab). |
| 285 | Firmenfelder | Neuer Feldtyp **Company** wie der Ablageort (143): Der Name steht im Feld, die Verknüpfung getrennt unter `Locations` (Schlüssel = Feld); ohne Verknüpfung ist es Freitext. Firmenfelder: **Versicherer** (Branche Versicherung), **Bank** bei Konto, Depot („Bank / Broker“) und Schließfach, **Herausgeber (Bank)** bei Karten, **Gläubiger bzw. Schuldner** bei Krediten (Branche Bank), **Anbieter** bei Verträgen und **Firma** beim Kontakt. Die Auswahl zeigt die Firmen der passenden Branche zuerst und bietet „‚…‘ als Firma anlegen“ (nur mit Namen und Branche). Der Server prüft Verknüpfungen (nur auf Felder der Art, nur auf Einträge der passenden Art; eine Verknüpfung auf einen Eintrag im Papierkorb bleibt), verknüpft Freitext mit einer gleichnamigen Firma (Groß-/Kleinschreibung egal) und trägt eine Umbenennung von Firma oder Ablageort mit Historie in die verknüpften Einträge. Gelöscht behalten die Einträge den Namen als Text. |
| 286 | Versicherungsmakler | Das Feld `broker` der Versicherung hieß wegen des gleichnamigen Depotfelds „Bank / Broker“; es heißt jetzt **Versicherungsmakler** und verweist auf einen **Kontakt oder eine Firma**: ein Makler mit Ansprechpartner als Kontakt (dessen Feld **Firma** auf das Maklerbüro zeigt) oder nur das Büro als Firma. |
| 287 | Bestand | Beim ersten Start mit Firmen legt myDocs aus den Namen in allen Firmenfeldern **einmal** Firmen an und verknüpft sie (Merker `upgrade.companies` in den Systemeinstellungen, damit später bewusst freier Text frei bleibt); gleiche Namen ohne Rücksicht auf Groß-/Kleinschreibung werden eine Firma, die Branche kommt aus dem Feld. Beim Kredit nur, wenn ich ihn schulde; verliehenes Geld hat meist eine Person als Gegenüber. Zuständig für die neue Firma ist, wer für den ersten Eintrag zuständig ist. Die Testdaten bekommen ihre Firmen ebenso. |
| 288 | Verwendet in | Listen tragen die Verknüpfungen mit (`ObjectSummaryDto.Locations`); das Datenblatt einer Firma oder eines Ablageorts zeigt **Verwendet in** mit allen verknüpften Einträgen (vorher fehlten Ablageorte dort, obwohl die Anleitung es versprach), ebenso der Offline-Stand. Nach myLife gehen Firmen wie Ablageorte mit, auch wenn jemand anderes für sie zuständig ist, ebenso eine Firma, auf die der Makler verweist. myLife wählt und legt Firmen genauso an und trägt Umbenennungen nach. |

## Runde 72 (19.12.2026, „Kontakte & Firmen“, Umfang für myLife)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 289 | Bereichsname | Der Bereich 10 heißt **Kontakte & Firmen** statt „Wichtige Kontakte“ (englisch „Contacts & companies“), seit er auch die Firmen (284) enthält. Umbenannt im gemeinsamen Katalog (MyCommon 0.9.1), also in myDocs und myLife; Nummer und Schlüssel bleiben, es gibt nichts zu migrieren. |
| 290 | Umfang für myLife | Ändert 163: Neben Ablageorten und Firmen kommen auch **Kontakte** mit, auf die Einträge verweisen (Versicherungsmakler, Vermieter, Steuerberatung, Arbeitgeber, Ansprechpartner vor Ort …), auch wenn jemand anderes für sie zuständig ist; vorher entfiel der Verweis in myLife ohne Hinweis. Mitgenommene Einträge ziehen ihre eigenen Ablageorte, Firmen und Kontakte nach. Private Einträge anderer bleiben draußen. **Berichtigt:** Ein Dokument an einem mitgenommenen Eintrag stand im Export, ließ sich aber nicht abholen (404), und myLife brach den Abgleich ab; Export und Abruf verwenden jetzt denselben Umfang. |

## Runde 73 (19.12.2026, Redesign: Breiten, Hilfe, Listen)

| Nr. | Thema | Entscheidung |
| ---: | --- | --- |
| 291 | Breite des Menüs | Die Seitenleiste hat am Rand einen **Griff**: ziehen, Pfeiltasten, Doppelklick setzt zurück. 200 bis 480 Pixel, höchstens 35 % des Fensters; gemerkt im **Browser**, weil die passende Breite am Bildschirm hängt, nicht an der Person. Unter 960 Pixeln bleibt es bei der festen Breite. |
| 292 | Breite der Hilfe | Ebenso am linken Rand des Hilfefensters, 300 bis 800 Pixel, höchstens 45 %; Seite und Dialoge rücken entsprechend ein. |
| 293 | Hilfe in drei Bereichen | Ändert 270, 271, 273, 275 und 277: Oben im Hilfefenster wechselt man zwischen **Erste Schritte** (zehn Punkte zum Abhaken, je mit Knopf in den Bereich), **Anleitungen** (Abläufe, ohne Haken) und **Hilfe** (Funktionen des angezeigten Fensters; wechselt mit Seite, Reiter und Dialog). Ein **Fragezeichen** öffnet und schließt das Fenster, der Doktorhut entfällt; die Zahl daran zählt offene Punkte. Das Tutorial mit 13 Kapiteln entfällt, seine Themen stehen in den Anleitungen. Die Schlüssel der Punkte bleiben (`kapitel:schritt`), Haken und Übersprungenes zählen weiter; `/tutorial` öffnet die Ersten Schritte. Ein Test verlangt zu jedem Fenster eine Hilfe in beiden Sprachen. |
| 294 | Listen | Alle Listen haben den Kopf aus „Über mich“, 60 Pixel hohe Zeilen wie „Haushalt“ und gebänderte Zeilen im Grau des gemeinsamen Farbschemas (`TableStriped` in `EckisTheme`) wie in myLife; einfache Tabellen über die Klasse `mydocs-list`. Datenblätter sind keine Listen und bleiben, wie sie sind. |
| 295 | Knöpfe zum Anlegen | Heißen überall **Neu**; was angelegt wird, sagt die Seite und für Vorlesehilfen das `aria-label`. Hinzufügen und Hochladen (Passkey, Format, Datei) behalten ihren Namen. |
| 296 | Zeilen je Seite | Jede Liste merkt sich ihre Zahl, auch **Alle**; die Vorgabe steht unter **Konto → Details**. Eine neue Vorgabe gilt für alle Listen und hebt einzeln gewählte Werte auf. Beides liegt am **Konto** (`users.rows_per_page`, `users.list_rows`) und gilt auf jedem Gerät. |
| 297 | Update ohne Rückfragen | Ändert 228: `tools/update.sh` fragt nichts mehr. Es übernimmt eine neue `docker-compose.yml` immer (Kopie der alten als `.bak`), macht ohne oder nach fehlgeschlagener Sicherung mit einer Warnung weiter und löscht am Ende immer alte Images (`docker image prune -f`). |
| 298 | Herunterladen | Ergänzt 155: **Herunterladen** steht an jedem Dokument, in allen Listen (Eintrag, Posteingang, automatisch Zugeordnetes, Suche, Steuern, Aufräumen, Archiv, Papierkorb), in der Vorschau und an Vorlagen. Im Desktop-Client speichert es jetzt wirklich: in den Downloads-Ordner des Systems, ohne etwas zu überschreiben („Name (2).pdf“), mit **Im Ordner zeigen**; auch PDF, Word, ältere Versionen, das Steuer-ZIP und der Offline-Stand. Die schreibgeschützte Kopie heißt dort **Öffnen** und hat einen eigenen Knopf. |

## Runde 74 (19.12.2026, Dateinamen und schon vorhandene Dokumente)

| Nr. | Thema | Entscheidung |
| --- | --- | --- |
| 299 | Dateinamen | Ändert 197, 198 und 208: Unter **Einstellungen → Dateinamen** legt der Administrator zwei Formate fest: den **internen Namen** (Vorgabe `{Titel} - {Datum}`, an jeder Version gespeichert und in den Listen gezeigt) und den **Namen beim Herunterladen** (`{Objekt} - {Titel} - {Datum}`, jedes Mal frisch gebildet), der auch beim Öffnen, Auschecken, für Office (WebDAV), PDF und Word, offline, im Steuer-ZIP und in myLife gilt. Objekt, Objektart und Bereich gibt es nur beim Herunterladen, weil ein Dokument an mehreren Einträgen hängen kann; es gilt der geöffnete Eintrag, sonst der alphabetisch erste **sichtbare**. Formatierungen nach einem Doppelpunkt (Datum, GROSS/klein, erste/letzte/max …). Fehlendes entfällt samt Trennzeichen, ohne Dokumentdatum gilt der Tag des Hochladens, gleiche Angaben stehen einmal da; höchstens 150 Zeichen, gekürzt an den Titeln. Ältere Versionen enden auf „(Version 2)“. Der interne Name folgt Titel, Datum und Dokumentart; beim Update und bei einem neuen Format benennt myDocs **den ganzen Bestand** um. Eine geöffnete Datei (Check-out, Office) behält ihren Namen bis zum nächsten Öffnen. Auf der Platte heißen die Dateien weiter nach ihrem Hash (99). |
| 300 | Schon vorhandene Dokumente | Der Name vom Hochladen bleibt an der Version (`original_name`), für Suche, Posteingangsregeln und zum Erkennen von Doppeltem. Beim Hochladen von Hand vergleicht myDocs **Inhalt** (sicher) und **Originalname** (Hinweis) und fragt: nicht hochladen, trotzdem, oder (bei gleichem Namen) als neue Version. Was über Scanner, Mail oder Eingangsordner kommt, wird angenommen und im Posteingang markiert. Gemeldet wird nur, was die Person selbst sieht, ohne Papierkorb und Admin-Einsicht. Kameraaufnahmen haben keinen Originalnamen. |

## Runde 75 (19.12.2026, Farben der PDFs)

| Nr. | Thema | Entscheidung |
| --- | --- | --- |
| 301 | Farben der Layoutvorlagen | Ändert 234: PDFs aus dem eingebauten Editor nehmen die Farben der Oberfläche (heller Modus, `EckisTheme`). Titel und alle **Überschriften** sowie die **Linie der Kopfzeile** haben die Farbe des Menühintergrunds #2A4256; unter Überschriften und auf dem Deckblatt steht kein Strich mehr. **Tabellen**: Titelzeile #EAF0F5 mit Schrift #53687A, klein, fett und in Großbuchstaben wie in den Listen; gebändert ab der ersten Zeile mit #F7FAFC, Linien #D5DFE7. Orange bleiben nur Links (#8A5800) und der Strich neben Zitaten. **„myDocs Standard“** kommt als Revision 3, **„Brief DIN 5008“** als Revision 2. Wie bisher (189): Fertige Fassungen behalten ihr PDF, bis man **PDF mit aktueller Vorlage neu erzeugen** wählt; selbst bearbeitete und eigene Layoutvorlagen bleiben unverändert. Fehlt einer eigenen Vorlage das gebänderte Tabellenformat, bändert myDocs in derselben Farbe. |

## Runde 76 (19.12.2026, Bereiche im Menü alphabetisch)

| Nr. | Thema | Entscheidung |
| --- | --- | --- |
| 302 | Bereiche im Menü | Die Gruppe **Bereiche** in der Seitenleiste ist **alphabetisch** sortiert, nach dem Namen in der Sprache der Oberfläche (Umlaute wie im Wörterbuch). Kacheln der Übersicht und Auswahllisten behalten die Reihenfolge des Katalogs. Ebenso in myLife (dort 155). |

## Runde 77 (19.12.2026, Domain: Registrar als Firma)

| Nr. | Thema | Entscheidung |
| --- | --- | --- |
| 303 | Domain | Ergänzt 285 und 287: Der **Registrar** einer Domain ist ein Firmenfeld (Auswahl aus **Kontakte & Firmen**, „‚…‘ als Firma anlegen“, Freitext bleibt möglich), ohne eigene Branche. Neben der Kundennummer gibt es die **Auftrags-/Vertragsnummer** (`contractNumber`). Beim ersten Start damit legt myDocs aus vorhandenen Registrar-Namen **einmal** Firmen an und verknüpft sie (eigener Merker, siehe 306); übriger freier Text bleibt frei. Im gemeinsamen Katalog (MyCommon 0.9.2), also auch in myLife (dort 156). |

## Runde 78 (19.12.2026, Einträge duplizieren)

| Nr. | Thema | Entscheidung |
| --- | --- | --- |
| 304 | Duplizieren | Am geöffneten Eintrag steht zwischen **Bearbeiten** und **Löschen** der Knopf **Duplizieren** (für Mitglieder, nicht im Papierkorb). Er öffnet **Neu** (`/object/new/{Art}?copy={ID}`) mit allen Angaben des Formulars, auch Titel, Notizen, Ablaufdatum, Eigentum und Zuständigkeit; gespeichert wird erst mit **Speichern**, **Abbrechen** führt zum Original zurück. Nicht kopiert werden Dokumente, Vorgänge, Kommentare, Freigaben, Zustand, Prüfung und die Preisliste eines Vertrags. Wer einen mit ihm geteilten privaten Eintrag dupliziert, bekommt ihn als eigenen privaten. Ist das Original von myLife ausgenommen (57), ist es die Kopie auch. Ebenso in myLife (dort 157). |

## Runde 79 (19.12.2026, Service und Auswahl aus Einträgen)

| Nr. | Thema | Entscheidung |
| --- | --- | --- |
| 305 | Service | Ergänzt 249: Neue Art **Service** (`service`) in **Technik & Netzwerk** für Dienste, die man selbst betreibt, etwa Plex; nur in myDocs. Felder: Zweck, **Server** (Technikgerät), **Port** (Text, auch mehrere), **Installiert mit**, **Erreichbar über**, bei Reverse Proxy der weiterleitende Service (NGINX Proxy Manager ist selbst ein Service), Adresse, **Domain**, **Initialer Login** (nur der Zugang nach der Installation, nie ein geltendes Passwort), **Administrator-Login** als Verweis auf den Passwortmanager und Name des Eintrags darin (3). Lebenszyklus aktiv → beendet → archiviert, Prüfung alle 12 Monate. Neue Dokumentarten **Installation**, **Konfiguration / Docker Compose**, **Update**, **White Paper** (bis zum Ende des Eintrags). Compose-Dateien (`.yml`, `.yaml`) und andere Konfigurationen gelten als Text: mit Vorschau und in der Suche. |
| 306 | Auswahl aus Einträgen | Was es als Eintrag gibt, wird gewählt statt getippt. Neuer Feldtyp **Entry** (MyCommon): Name im Feld, Verknüpfung getrennt wie beim Firmenfeld (285), für beliebige Arten. **Firmen:** Händler, Aussteller, Träger der Altersvorsorge, Finanzamt, ausstellende Behörde, Dienst (Online-Konto), Anbieter (Krypto-Wallet). **Personen** (Inhaber, Vollmacht, Versicherungsnehmer, Halter, Patient …) aus den Kontakten, dazu die Personen des Haushalts als Namen. **Ausstellende Stelle** und **Mieter**: Firma oder Kontakt; **Ersatzschlüssel**: Ablageort oder Kontakt; **Zwei-Faktor-Gerät**: Gerät. Verweise auf Kontakte (Arbeitgeber, Werkstatt, Praxis, Vermieter, Steuerberater …) nehmen auch Firmen. Freier Text bleibt möglich, Vorhandenes bleibt stehen. Der Server verknüpft gleiche Namen nur mit Einträgen des Haushalts und neu nie mit privaten Einträgen anderer; Umbenennungen ziehen überall mit. Beim ersten Start werden vorhandene Namen einmal zu Firmen (Merker `upgrade.companies.later`, ersetzt den aus 303), bei Dienst und Krypto-Anbieter nur verknüpft. **Text bleiben** Felder für mehrere Personen (Bezugsberechtigte, Zugangsberechtigte, Eigentümer und Anteile, Kopien bei, Zusatzkarten), der Standort eines Technikgeräts (249) und der Name des Eintrags im Passwortmanager. |

## Runde 80 (19.12.2026, Name der Domain in Verweisen)

| Nr. | Thema | Entscheidung |
| --- | --- | --- |
| 307 | Domain in Verweisen | Verweist ein Eintrag auf eine Domain (etwa der Service, 305), stehen in der Auswahl, im Datenblatt und in Listen der **Domainname** statt des Titels: Der Titel ist frei und heißt bei mehreren Domains leicht gleich („Domäne“). Bei allen anderen Arten gilt weiter der Titel. |

## Runde 81 (19.12.2026, Abschnitt „Verknüpfungen“)

| Nr. | Thema | Entscheidung |
| --- | --- | --- |
| 308 | Verknüpfungen | Ändert 288: Am geöffneten Eintrag steht unter dem Datenblatt der Abschnitt **Verknüpfungen** statt der Zeile „Verweise von“ / „Verwendet in“. Er zeigt nur **eingehende** Verweise (ausgehende stehen als Felder im Datenblatt), nach Art gruppiert mit Anzahl, je Eintrag Titel, verknüpfendes Feld und zwei wichtige Angaben (beim Service Port und Adresse, ebenso in der Bereichsliste). Beendete, abgegebene und ersetzte blendet ein Schalter ein, archivierte fehlen. **Neu** bietet Mitgliedern alle Arten an, die auf diesen Eintrag verweisen können (bei mehreren Feldern mit Feldname), und öffnet das Formular mit eingetragenem Verweis (`/object/new/{Art}?link={Feld}&to={ID}`); an einem privaten Eintrag ist auch der neue privat. Gespeichert führt es zum neuen Eintrag, **Abbrechen** zurück. Ohne Verknüpfungen bleibt nur die Zeile mit **Neu**; passt keine Art, fehlt der Abschnitt. Offline und im Papierkorb bleibt die Zeile im Datenblatt. Ebenso in myLife (dort 159). |

## Runde 82 (19.12.2026, Zustände der Verträge & Abos)

| Nr. | Thema | Entscheidung |
| --- | --- | --- |
| 309 | Zustände der Verträge & Abos | Ändert 9 und 281, nur für die Art **Vertrag / Abo**: genau vier Zustände, **aktiv, beendet, gekündigt, ruhend**. **Beendete** liegen sofort im **Archiv** (auch die nach 261 von selbst beendeten und importierten), der Knopf „Beendete einblenden“ entfällt; zurück geht es über den Zustand *aktiv*. Den eigenen Schritt „archiviert“ gibt es hier nicht mehr, archivierte sind per Migration *beendet* (Datum aus dem Verlauf). **Ruhend** hat ein Datum („Ruht seit“): Der Vertrag bleibt in der Liste und kündbar, wird weiter geprüft, zählt aber nicht zu Zahlungen, nächster Abbuchung und Summe bisher; nach dem Reaktivieren rechnet die Summe die Pause wieder mit. Versicherungen, Konten, Kredite, Domains, Arbeit und Rente behalten das Muster Vertrag. myLife zeigt „ruht seit“ und lässt ruhende in seinen Zahlungen weg (dort 160). |

## Runde 83 (31.12.2026, Freigabe und Editor über das ganze Fenster)

| Nr. | Thema | Entscheidung |
| --- | --- | --- |
| 310 | Freigabe | Ändert 192, 200, 205 und 252 (jede Speicherung eine Version): Dokumente aus **Markdown, Text und Office** haben einen Status, **Entwurf** oder **Freigegeben**; Scans, PDFs und Bilder haben keinen und behalten je Hochladen eine Version. Im Entwurf **überschreibt** jedes Speichern den Stand (Editor, Word über WebDAV, Desktop-Client, erneutes Hochladen), ohne Zwischenstände; ein Zähler je Fassung (Revision) erkennt wie bisher Konflikte. **Freigeben** darf, wer das Dokument bearbeiten darf, mit freiwilliger Änderungsnotiz und auch für mehrere auf einmal; danach ist es nur noch zu lesen. **Neue Fassung** legt aus dem freigegebenen Dokument den nächsten Entwurf an, der sich verwerfen lässt. Die Freigabe lässt sich **zurücknehmen**, solange es keine neuere Fassung gibt. Tabelle, Vorschau und Suche zeigen die neueste Fassung, auch als Entwurf; **Historie** am Dokument zeigt alle mit Status, Person, Datum und Notiz. **myLife** (169) bekommt nur die letzte freigegebene. Solange jemand das Dokument in Arbeit hat (Sperre), geht kein Statuswechsel. Der Bestand gilt als freigegeben; neu Angelegtes und Hochgeladenes beginnt als Entwurf. Freigegebene Fassungen dünnt myDocs nicht aus (250). Statuswechsel stehen im Protokoll. |
| 311 | Stempel | Ändert 199 (Schalter „Wasserzeichen“ entfällt): Solange ein Dokument Entwurf ist, steht **„ENTWURF“** groß, halbtransparent und schräg auf jeder Seite, in der Vorschau und im PDF, auch bei Word und Excel. Den Stempel setzt der Worker (`/v1/stamp`, pikepdf) auf eine eigene Ableitung; die Originaldatei bleibt unverändert. **PDF als eigenes Dokument ablegen** geht erst nach der Freigabe. |
| 312 | Speichern und Sicherung | Ändert 192 und 205: Nur **Speichern** ändert das Dokument. Ungespeichertes sichern beide Editoren 1,5 Sekunden nach der letzten Eingabe im Hintergrund und bieten es beim nächsten Öffnen an, **Weiterarbeiten** oder **Verwerfen**. |
| 313 | Editorfläche und Markdown-Hilfe | Hauptmenü, Gliederung und Text stehen nebeneinander und reichen bis zum unteren Fensterrand; Gliederung und Text scrollen getrennt, auf schmalen Bildschirmen stehen sie untereinander. **?** in der Werkzeugleiste öffnet rechts die Übersicht aller Schreibweisen mit Ergebnis; ein Test prüft, dass der Editor jedes Beispiel annimmt. |
| 314 | Gliederung | Unterkapitel stehen je Ebene eingerückt (vorher ging das in der deutschen Oberfläche durch ein Komma in der CSS-Angabe verloren). **Auswählen** über der Gliederung zeigt Kästchen, um mehrere Kapitel auf einmal zu löschen, mit einer Rückfrage. Ein Kapitel nimmt seine Unterkapitel mit; einzeln abgewählte bleiben und rücken auf. Ein Kapitel muss bleiben; endgültig wird das Löschen erst mit **Speichern** (312). |

## Runde 84 (31.12.2026, Art in Technik & Netzwerk)

| Nr. | Thema | Entscheidung |
| --- | --- | --- |
| 315 | Art in Technik & Netzwerk | Ergänzt 249 und 305: Die Spalte **Art** zeigt die genauere Art (Fernseher / Beamer, Server / NAS, Heimnetz …), darunter klein die Art des Eintrags; ein Service hat keine genauere und heißt **Service**. Die Spalte ist sortierbar. Ein Auswahlfeld **Art** über der Liste filtert nach Technikgerät, Netzwerk oder Service im Ganzen oder nach einer genaueren Art; angeboten wird nur, was in der Liste vorkommt. Weitere Bereiche mit mehreren Arten können das so bekommen (`KindFieldsByArea` in `AreaPage`). |

## Offen

| Thema | Was fehlt |
| --- | --- |
| Signatur des Desktop-Clients | Erst mit Zertifikaten (Apple Developer Program, Code-Signing für Windows); bis dahin Warnungen bei der Installation (243) |
