# myDocs – Architektur

Stand: 27.11.2026, Entwurf. Die Nummern in Klammern verweisen auf das [Entscheidungsprotokoll](entscheidungen.md). Objekttypen, Lebenszyklus und Prüfregeln stehen in [objekttypen.md](objekttypen.md).

## 1. Leitprinzipien

1. **myDocs ist der Alltag, myLife der Notfall (1).** myDocs führt Objekte und Dokumente und hält sie aktuell. myLife bekommt einen Auszug und bleibt ohne myDocs voll funktionsfähig.
2. **Nichts bleibt liegen.** Jedes Objekt hat eine zuständige Person und eine Wiedervorlage. Eine Prüfung endet nur mit einem Ergebnis (15).
3. **Eine Sprache für beide Apps.** Objekttypen, Felder und Auswahllisten kommen aus `MyCommon.Catalog` (6).
4. **Eine Oberfläche, zwei Hosts.** Browser und Desktop nutzen dieselben Komponenten über dieselbe API (37).
5. **Wenige bewegliche Teile.** PostgreSQL für Daten und Suche, ein Worker für die schwere Arbeit, keine weiteren Dienste (25, 43).

## 2. Nutzer, Haushalt und Rechte (4, 5, 31–35)

| Begriff | Bedeutung |
| --- | --- |
| **Benutzer** | Person mit Login. Nur der Administrator legt Benutzer an. |
| **Person** | Stammdaten (Name, Geburtsdatum …), mit oder ohne Benutzer. Wird in Objektfeldern als Beteiligte verwendet (Versicherungsnehmer, versicherte Person, Kontoinhaber). |
| **Haushalt** | Gemeinsamer Bestand. Mitglieder lesen und schreiben, Gäste lesen. |
| **Privates Objekt** | Gehört einer Person. Sichtbar für sie, für Personen mit Freigabe (lesen/bearbeiten) und für den Administrator im Modus „Admin-Einsicht“. |
| **Administrator** | Benutzer mit Zusatzrecht: Benutzer, Einstellungen, System. Sieht fremde private Objekte nur im Modus „Admin-Einsicht“. Jeder solche Zugriff erscheint im Audit-Log des Eigentümers. |

Die Rechte prüft immer der Server, in jeder Abfrage, auch in der Volltextsuche (26).

## 3. Komponenten

```mermaid
flowchart LR
    subgraph Clients
        WEB["Browser<br/>MyDocs.Web (WASM)<br/>MyDocs.UI + MudBlazor"]
        DESK["Desktop<br/>MyDocs.Desktop (Photino)<br/>MyDocs.UI + Check-out, Eingangsordner, Benachrichtigungen"]
        ML["myLife im Browser<br/>Seite „myDocs“"]
    end

    subgraph Synology["Synology DS1520+ – Docker Compose"]
        NPM["Nginx Proxy Manager (TLS)"]
        APP["mydocs-app<br/>ASP.NET Core 10<br/>API, Auslieferung WASM,<br/>Hintergrunddienste"]
        WRK["mydocs-worker<br/>LibreOffice, OCRmyPDF, Tesseract"]
        DB[("mydocs-db<br/>PostgreSQL 17<br/>Daten + Volltextindex")]
        FILES[["Volume files<br/>verschlüsselte Blobs"]]
        SCAN[["Freigabe scan<br/>Scanner-Eingang"]]
        BAK[["Volume backup"]]
        APP --> DB
        APP --> FILES
        APP --> BAK
        APP <-- "internes Netz, Klartext je Auftrag" --> WRK
        APP --> SCAN
    end

    IMAP["IMAP-Postfach"]
    SMTP["SMTP"]
    NTFY["ntfy (optional)"]

    WEB -- HTTPS --> NPM --> APP
    DESK -- HTTPS + Gerätetoken --> NPM
    ML -- "HTTPS, lesendes Token, CORS" --> NPM
    APP --> IMAP
    APP --> SMTP
    APP --> NTFY
```

### Projekte

```text
my-common (eigenes Repo eckis-corner/my-common)
  MyCommon.Catalog   Schema, ObjectCatalog, Auswahllisten, Feldprüfungen, Lebenszyklus-Muster, ReviewRule, PaymentDefinition, Ressourcen
  MyCommon.Ui        Theme, AppLogo, LanguageMenu, UserMenu, Grundlayout, ObjectForm, ObjectDatasheet

myDocs (dieses Repo)
  src/
    MyDocs.Shared     DTOs, API-Verträge
    MyDocs.ApiClient  typisierter HTTP-Client, von MyDocs.UI genutzt
    MyDocs.UI         Razor Class Library: alle Seiten und Komponenten
    MyDocs.Web        Hosting im Browser (Interactive WebAssembly, ohne Prerendering)
    MyDocs.Server     ASP.NET Core: API, Identity, EF Core/Npgsql, Speicher, Hintergrunddienste
    MyDocs.Worker     Verarbeitung (Container mit LibreOffice, OCRmyPDF, Tesseract)
    MyDocs.Desktop    Photino.Blazor-Host (Fenster, Schema mydocs://, Dialoge)
    MyDocs.Desktop.Core  Anmeldung, Schlüsselspeicher, Check-out/Check-in, Eingangsordner
  tests/
    MyDocs.Tests      xUnit, bUnit, Integrationstests mit Testcontainers
```

| Komponente | Aufgabe |
| --- | --- |
| **MyDocs.UI** | Dashboard, Objekte (Formular und Datenblatt aus `MyCommon.Ui`), Vorgänge, Posteingang, Dokumente mit Versionen und Vorschau, Suche, Zahlungen, Admin. Greift nie direkt auf Dienste zu, nur über `MyDocs.ApiClient`. Plattformfunktionen (Datei öffnen, Ordner beobachten) über Schnittstellen, die nur der Desktop-Host implementiert. |
| **MyDocs.Server** | REST-API, Anmeldung (Cookie für den Browser, Token-Endpunkt für Geräte und für myLife), Rechteprüfung, Speicher, Volltextsuche, Audit-Log, Mail-Outbox. Hintergrunddienste: Wiedervorlage und Eskalation, tägliche Zusammenfassung, IMAP-Abruf, Scan-Ordner, Aufbewahrung, myLife-Abgleich, Papierkorb, Sicherung. |
| **MyDocs.Worker** | Zustandslos, ohne Datenbank und ohne Schlüssel (136): Die App nimmt einen Auftrag aus ihrer Tabelle, schickt die entschlüsselte Datei per HTTP und verschlüsselt PDF, Text und Vorschaubild aus der Antwort. Eine Datei gleichzeitig, Arbeitsdateien im tmpfs, kein Internet. Eigener Container, damit die App schlank bleibt. |
| **MyDocs.Desktop** | Hostet `MyDocs.UI` mit Photino in der WebView des Systems. Die Logik (Anmeldung, Schlüsselspeicher, Check-out/Check-in, Eingangsordner) liegt testbar in `MyDocs.Desktop.Core`; Inhalte lädt die WebView über das Schema `mydocs://` mit dem Gerätetoken. Benachrichtigungen des Systems statt Tray (160). |

### Warum so

- **WebAssembly statt Blazor Server (39):** Im Browser und im Desktop läuft dasselbe Ausführungsmodell (Komponente → API). Die Synology hält keine Verbindungen pro Sitzung, und auf dem Smartphone gibt es keine Abbrüche von SignalR.
- **Photino statt MAUI (36):** MAUI unterstützt kein Linux. Mit Photino bleibt die MudBlazor-Oberfläche erhalten, und der Client läuft als echtes .NET im Prozess. Weil die UI vollständig in `MyDocs.UI` liegt, bleibt ein späterer Wechsel des Hosts überschaubar.
- **Kein Zero-Knowledge (2):** OCR, Volltextsuche, Vorschau und Zuordnungsvorschläge setzen voraus, dass der Server die Inhalte lesen kann. Der Server steht beim Eigentümer. Für den Ernstfall bleibt myLife zuständig.

## 4. Anmeldung (40, 41)

| Client | Verfahren |
| --- | --- |
| Browser | ASP.NET Core Identity. Passwort plus TOTP oder Passkey (Fido2NetLib). Sitzungs-Cookie `HttpOnly`, `Secure`, `SameSite=Strict`, Antiforgery, Rate-Limiting, Sperre nach Fehlversuchen. |
| Desktop | Der Client öffnet den Systembrowser mit Authorization Code und PKCE und empfängt den Code über Loopback (`http://127.0.0.1:<port>`). Er erhält ein Zugriffstoken (kurz) und ein Refresh-Token je Gerät, gespeichert im Schlüsselspeicher des Betriebssystems. Geräte erscheinen unter „Konto → Geräte“ und sind widerrufbar. |
| myLife | Lesendes Token je Person, erzeugt in myDocs unter „Konto → myLife“. Bereich ist nur `mylife:read` für die eigenen markierten Objekte und für Haushaltsobjekte, bei denen die Person zuständig ist. |

## 5. Objekte, Lebenszyklus und Vorgänge (8–16)

```mermaid
flowchart LR
    R["ReviewRule<br/>(Katalog / Objekt)"] -->|berechnet| D["nächste Wiedervorlage"]
    D -->|fällig| V["Vorgang „Prüfung“"]
    V -->|Ergebnis| E{"Ergebnis"}
    E -->|unverändert / geändert| D
    E -->|gekündigt| L["Lebenszyklus: gekündigt"]
    E -->|ersetzt durch| N["Nachfolger übernimmt Wiedervorlage"]
    L -->|Folgeregel| F["Vorgang „Kündigungsbestätigung ablegen“"]
```

- Der Dienst `ReviewService` (`BackgroundService`) prüft alle 15 Minuten. Er legt fällige Vorgänge an, setzt „läuft ab“ und „abgelaufen“ und führt die Eskalation durch: Tag 0, Tag 7, Tag 14 an den Haushalt, danach „überfällig“. Jeder Übergang ist idempotent und landet in der Historie. Zeiten laufen über `TimeProvider`.
- Die Folgeregeln des Lebenszyklus stehen im Katalog, die UI hat keine eigene Logik dafür.
- Zurückstellen verschiebt höchstens 30 Tage und verlangt eine Begründung.

## 6. Dokumente

### 6.1 Speicherung (22, 27)

- Jede Datei wird mit einem eigenen Schlüssel per AES-256-GCM verschlüsselt, in Blöcken von 1 MiB wie bei myLife. Der Dateischlüssel ist mit dem **Server-Hauptschlüssel** verpackt.
- Der Hauptschlüssel liegt in `data/app/keys`, nicht in der Datenbank. Er wird zusätzlich als 24 Wörter ausgedruckt und in myLife geführt (46).
- Ablage unter `files/<sha256 des Klartexts>`. Gleiche Inhalte werden nur einmal gespeichert. Damit der Hash nichts verrät, wird er mit einem Server-Geheimnis per HMAC gebildet.
- Eine freigegebene Version ist unveränderlich; einen Entwurf (Markdown, Text, Office) überschreibt das Speichern (310). Ein Dokument hat eine aktuelle Version und eine Liste älterer Versionen, die sich wiederherstellen lassen.

### 6.2 Verarbeitung (23, 24)

```mermaid
flowchart LR
    IN["Eingang<br/>Upload · Kamera · Desktop-Ordner ·<br/>Scan-Ordner · IMAP"] --> ST["Original speichern"]
    ST --> Q[("Auftrag")]
    Q --> W1["Typ erkennen"]
    W1 -->|Office| W2["LibreOffice → PDF-Vorschau"]
    W1 -->|Bild/Scan| W3["OCRmyPDF → PDF/A"]
    W1 -->|PDF ohne Text| W3
    W2 --> W4["Text extrahieren → tsvector"]
    W3 --> W4
    W1 -->|PDF mit Text| W4
    W4 --> W5["Vorschaubild"]
    W5 --> PE["Posteingang mit Zuordnungsvorschlägen (175)"]
```

Ableitungen (OCR-PDF, Vorschau, Text, Vorschaubild) gehören zu einer Version und können jederzeit neu erzeugt werden.

### 6.3 Office-Dokumente bearbeiten (17)

```mermaid
sequenceDiagram
    autonumber
    participant U as Nutzer
    participant D as Desktop-Client
    participant S as Server
    participant O as Office-App

    U->>D: „Bearbeiten“
    D->>S: Check-out (Sperre)
    S-->>D: aktuelle Version
    D->>D: Arbeitsordner, Datei entschlüsselt ablegen
    D->>O: mit Standard-App öffnen
    loop bei jedem Speichern
        O->>D: Datei geändert (File-Watcher, entprellt)
        D->>S: neue Version hochladen
    end
    U->>D: „Fertig“ (oder Datei geschlossen)
    D->>S: Check-in, Sperre aufheben
    D->>D: lokale Kopie entfernen
```

- Die Sperre zeigt in der Oberfläche an, wer die Datei gerade bearbeitet und seit wann. Sie läuft nach einer Frist ab, und ein Admin bzw. die Person mit der Sperre kann sie aufheben.
- Ohne Verbindung arbeitet man an der ausgecheckten Datei weiter. Die Versionen werden beim Wiederverbinden hochgeladen (38).
- Wurde die Sperre in der Zwischenzeit aufgehoben und gibt es eine neuere Version, entsteht **keine** stille Überschreibung, sondern eine Konfliktversion mit Hinweis.
- In Browser und Smartphone gibt es Download und PDF-Vorschau, keine Bearbeitung (18).

> Mit M7 sind Kapitel- und Textdokumente auch im Browser bearbeitbar (185), siehe 6.7.

### 6.4 Posteingang und Mail (19, 20, 49)

- Der Scan-Ordner auf der Synology gehört zum Haushalt. Desktop-Eingangsordner, Kamera und IMAP landen privat bei der Person, von der der Eingang stammt.
- IMAP: nur hinterlegte Absender mit bestandener SPF- und DKIM-Prüfung. Anhänge nur aus einer Positivliste, Makros werden markiert, der Mailtext wird auf Wunsch als PDF abgelegt.
- **Zuordnungsvorschläge (175):** Beim Anzeigen des Posteingangs vergleicht der Server den erkannten Text mit Nummern, IBAN, Kennzeichen und Domains der Einträge, die die Person sieht (ohne Leerzeichen und Bindestriche, mindestens 6 Zeichen), und schlägt bis zu drei Einträge vor. Zugeordnet wird von Hand.
- **Regeln für den Posteingang (254):** `InboxRules` wendet die Regeln des Administrators in `InboxIntake` und nach der Texterkennung im `DocumentProcessor` an (Titel, Dokumentart, Haushalt → Person); vorgeschlagene Einträge kommen beim Anzeigen dazu. Die Steuerkategorie einer Regel (255) wird mit dem Suchtext in `SearchIndex` zum Steuervorschlag (`TaxSuggestions`, `suggested_tax_by_rule`). Platzhalter im Titel ersetzt `InboxRuleTitles` (256); `DateSuggestions` liest Datumsangaben aus dem Text für die Liste des Posteingangs.

### 6.5 Aufbewahrung und Aufräumen (28, 174)

- Je Dokumentart eine vorgeschlagene Frist mit Bezugspunkt (Dokumentdatum, Jahresende, Ende der Einträge, dauerhaft), von Hand je Dokument überschreibbar (`documents.retain_until`). Name, Frist und aktiv stellt die Verwaltung je Art ein, dazu eigene Arten (253, `DocumentKindCatalog`, Einstellung `documents:kinds`).
- Ist die Frist abgelaufen, legt der Wiedervorlage-Dienst je Person einen Vorgang „Aufräumen“ an; die Seite **Aufräumen** zeigt die Dokumente mit „In den Papierkorb“, „1 Jahr länger“, „Dauerhaft behalten“. **Nie automatisch löschen.**

### 6.6 Zahlungen (62, 173)

- Seite **Zahlungen**: alle laufenden regelmäßigen Zahlungen nach dem Katalog (`PaymentDefinition`), „Meins“ oder „Haushalt“, gruppiert nach Bereich, Konto oder zuständiger Person, mit Summen je Monat und Jahr. Gekündigte Einträge laufen bis zu ihrem Datum mit; der Filter „gekündigt zum …“ zeigt, was bis dahin wegfällt.

### 6.7 Vorlagen, Editor und PDF aus Markdown (184–218, M7)

| Was | Wo bearbeitet | Woraus | PDF |
| --- | --- | --- | --- |
| Office, LibreOffice, Apple | Desktop per Check-out (17) | Dateivorlage (Kopie, docx/odt mit Platzhaltern) | Worker wie bisher (138) |
| Kapiteldokument | Editor in `MyDocs.UI` (Browser und Desktop) | Kapitelvorlage oder .md aus einem Eingang (204) | Layoutvorlage → DOCX → Worker (197) |
| Text (.txt) | Texteditor in `MyDocs.UI` | leere Datei | Worker wie bisher |

```mermaid
flowchart LR
    ED["Editor (Tiptap)<br/>Kapitel als Sicherung"] -->|Speichern| MD["Entwurf der Fassung: .md<br/>YAML-Vorspann + Kapitel"]
    MD --> IDX["Suche (Text aus .md)"]
    MD --> B["App: DOCX bauen (OpenXML)"]
    LV["Layoutvorlage .dotx<br/>(Version)"] --> B
    ST["Einstellungen<br/>global → Layout → Dokument"] --> B
    B -->|"DOCX, Klartext je Auftrag"| W["Worker: LibreOffice<br/>Verzeichnis und Felder aktualisieren → PDF"]
    W --> R["Ableitung „rendition“<br/>Vorschau · Download · myLife"]
    R -.->|„PDF als eigenes Dokument ablegen“| FIX["festes PDF-Dokument"]
```

- **DOCX in der App, nicht im Worker:** Nur die App kennt Kapitel, Rechte, Adressen und Platzhalter. Der Worker bleibt zustandslos und ohne Schlüssel (136). Er bekommt ein fertiges DOCX und liefert das PDF.
- **Vorlage als Design-Quelle:**
  - Formatvorlagen werden über ihre internen Namen gefunden (`heading 1` statt „Überschrift 1“).
  - Alles vor `{{Inhalt}}` ist Deckblatt, Kopf- und Fußzeilen bleiben aus der Vorlage.
  - Platzhalter `{{…}}` werden nach dem Zusammenfügen der Textläufe ersetzt.
  - Fehlende Formatvorlagen ergänzt myDocs mit eigenen Definitionen.
- **Stempel (311):** Ist die Fassung Entwurf, legt der Worker „ENTWURF“ über jede Seite; das gestempelte PDF ist eine eigene Ableitung (`pdf-draft`).
- **Ableitung je Fassung:** Schlüssel aus Inhalt, Version der Layoutvorlage und Hash der Einstellungen. Eine neue Version der Vorlage gilt erst für die nächste Fassung oder nach „PDF mit aktueller Vorlage neu erzeugen“ (189).
- **Editor im WebAssembly-Client:** Tiptap-Bündel aus `MyDocs.UI/wwwroot/lib/editor` (CSP `script-src 'self'` genügt). Markdig, `EditorMarkdown` und `MarkdownNormalizer` laufen im Client; der Server prüft beim Speichern der Fassung die .md noch einmal.
- **Sperre:** dieselben Sperrfelder am Dokument wie der Check-out, mit der Art „Editor“ (193, 218).
- **Worker:** neuer Schritt `/v1/docx-pdf` (Python-UNO, Verzeichnisse und Felder aktualisiert, 219) und `/v1/fonts` (Schriften im PDF für die Prüfung, 223).

## 7. Suche (25, 26)

- `tsvector` mit Konfiguration `german` über Titel, Objektfelder, Dokumenttext, Notizen, Vorgänge und Kommentare, gewichtet (Titel A, Felder B, Text C).
- `pg_trgm` für Teilwörter und Tippfehler bei Titeln und Nummern (Policen-, Kunden-, Vertragsnummer, IBAN).
- Die Rechte sind Teil des SQL: Haushalt ∪ eigene ∪ freigegebene. Fremde private Objekte des Admins kommen nur im Modus „Admin-Einsicht“ dazu.

## 8. Brücke zu myLife (56–64, 162–172)

```mermaid
sequenceDiagram
    autonumber
    participant B as myLife im Browser (Tresor entsperrt)
    participant D as myDocs-API
    participant L as myLife-Server

    B->>L: Verbindung holen (Chiffrat), mit dem Tresorschlüssel öffnen
    B->>D: GET /api/mylife/export (Bearer mdl_…, CORS)
    D-->>B: Einträge der Person im Klartext über TLS, Fingerabdruck
    B->>B: Vergleich mit den verknüpften Einträgen (myDocs-ID in der Nutzlast)
    B->>B: Vorschau „3 neu, 5 geändert, 1 nicht mehr in myDocs“
    B->>D: GET /api/mylife/documents/{id}/content (nur markierte, neue Fassungen)
    B->>B: nach Bestätigung verschlüsseln (Bereichs- und Dateischlüssel)
    B->>L: Einträge und Dokumente speichern (Chiffrat)
    B->>D: POST /api/mylife/synced (Fingerabdruck)
```

- **myDocs** (`MyLifeBridge`, `MyLifeEndpoints`): Token je Konto (162), Umfang je Person (163), Export im [Brückenformat](brueckenformat.md) (164), Quittung und Vorgang „myLife abgleichen“ nach 30 Tagen (165), CORS nur für myLife (166). Schalter **In myLife führen** am Eintrag, **Nach myLife übernehmen** am Dokument, Seite **Konto → myLife**.
- **myLife** (`MyDocsBridge`, Seite „myDocs“): Verbindung verschlüsselt am Konto (167), Verknüpfung und Schreibschutz (168), feste Kopien der Dokumente (169), Umgang mit Einträgen, die nicht mehr kommen (170), Hinweis auf der Übersicht (171), Eintrag „myDocs-Wiederherstellung“ (172). `connect-src` enthält den Origin von myDocs.
- Einbahnstraße (59, 61): Von myLife geht nur die Quittung an myDocs. Nur in myLife bleiben Wünsche, Briefe, Bestattung, Organspende, Checkliste, Passwortmanager-Notfallzugang, Vertrauenspersonen und Notfallzugang (64).

## 9. Datenmodell (PostgreSQL, Entwurf)

| Tabelle | Wichtige Felder |
| --- | --- |
| `users` | Identity-Felder, PersonId, IsAdmin, Status, Sprache, Zeit für die Zusammenfassung |
| `persons` | Id, Name, Vorname, Geburtsdatum, UserId (optional), Anschrift (M7, 202) |
| `devices` | Id, UserId, Name, Plattform, RefreshTokenHash, LastSeenAt, RevokedAt |
| `mylife_links` | UserId, TokenHash (SHA-256), CreatedAt, LastUsedAt, LastSyncedAt, SyncedFingerprint, PendingSince (162, 165) |
| `objects` | Id, TypeKey, Title, Owner (Haushalt oder PersonId), ResponsibleId, LifecycleState, Fields (`jsonb`), SchemaVersion, ExpiryDate, NextReviewOn, LastReviewedAt, OverdueSince, MyLifeSync, ReplacedById, ArchivedAt, IsDeleted, DeletedAt, `xmin` |
| `object_shares` | ObjectId, PersonId, Recht (lesen/bearbeiten) |
| `object_history` | Id, ObjectId, At, ActorId, Feld, Alt, Neu |
| `review_rules` | ObjectId, Art, Parameter (überschreibt die Regel aus dem Katalog) |
| `tasks` | Id, Kind, Title, ResponsibleId, DueOn, Priority, State, WaitUntil, Outcome, Note, CreatedBy, ClosedAt |
| `task_objects` | TaskId, ObjectId |
| `comments` | Id, TaskId oder ObjectId, AuthorId, At, Text |
| `documents` | Id, Owner, DocumentKind, DocumentDate, Title, CurrentVersionId, InboxState, Source, RetentionUntil, ToMyLife, IsDeleted |
| `document_versions` | Id, DocumentId, Nummer, BlobHash, Size, MimeType, FileName, CreatedBy, CreatedAt, HasMacros |
| `document_objects` | DocumentId, ObjectId |
| `derivatives` | VersionId, Art (ocrPdf, preview, thumbnail, text, rendition), BlobHash, Engine und Version; bei `rendition` zusätzlich TemplateVersionId und Hash der Einstellungen (198) |
| `blobs` | Hash, WrappedKey, Size, RefCount |
| `checkouts` | (Sperrfelder am Dokument) LockedBy, LockedAt, LockExpiresAt, LockKind (Check-out oder Editor, 193) |
| `formats` (M7) | Endung, Name, MIME-Typ, Gruppe, Bearbeitung, Sichtbar, Eigen (186; Grundbestand im Code, hier nur Abweichungen und eigene) |
| `templates` (M7) | Id, Art (Datei, Kapitel, Layout), Name, Beschreibung, Format, DocumentKind, Owner (Haushalt oder PersonId), LayoutTemplateId, PdfSettings (`jsonb`), Mitgeliefert, Ausgeblendet, IsDeleted (187–190) |
| `template_versions` (M7) | Id, TemplateId, Nummer, BlobHash, CreatedBy, CreatedAt, Prüfergebnis (Schriften, unbekannte Platzhalter, 203) |
| `document_chapters` (M7) | Id, DocumentId, Kennung, Titel, Ebene, Reihenfolge, Body (Markdown); Arbeitsstand (191, 192) |
| `document_drafts` (M7) | DocumentId, BaseVersion, BaseRevision, Title, Front (`jsonb`: Layoutvorlage, Einstellungen, Brief, Mitgeltende, Fassungen), ChangedSince, UpdatedAt, UpdatedBy |
| `document_attachments` (M7) | Id, DocumentId, BlobHash, Name, Breite, Maße (Bilder im Editor, 194) |
| `search_index` | Ressource, tsvector, Owner, Rechte-Kontext |
| `jobs` | Id, Art, Ressource, State, Versuche, NextAttemptAt, Fehler |
| `mail_senders` | PersonId, Adresse |
| `settings`, `audit_log`, `mail_outbox` | wie myLife |

## 10. Betrieb (42–46)

- `docker-compose.yml` mit `app`, `worker` und `db`. Die App lauscht auf einem lokalen Port, Nginx Proxy Manager leitet `mydocs.eckis-corner.de` weiter.
- Images für `linux/amd64`, gebaut über GitHub Actions nach `ghcr.io/eckis-corner/mydocs` und `ghcr.io/eckis-corner/mydocs-worker`.
- Volumes: `data/app` (darin `files`, `keys`, `backup`), `data/postgres` und die Freigabe `scan`.
- Sicherung wie myLife, Rücksicherung per `restore`. Ohne `keys` und Hauptschlüssel sind die Dateien verloren.
- Die Desktop-Builds für Windows, macOS und Linux erzeugt die CI (Installer bzw. AppImage). Die Signierung ist noch offen.

## 11. Querschnitt

- **Lokalisierung:** `.resx` de/en, Grundbestand aus `MyCommon`.
- **Logging:** Serilog. Tokens, Hashes, Cookies und Dokumentinhalte werden nie protokolliert.
- **Audit-Log:** Anmeldung, Ansehen, Ändern, Herunterladen, Check-out und Check-in, Freigaben, Besitzwechsel, Admin-Einsicht, myLife-Export, Admin-Aktionen.
- **Sicherheits-Header:** CSP (`script-src 'self' 'wasm-unsafe-eval'`), HSTS über den Proxy, `X-Content-Type-Options`, `Referrer-Policy: no-referrer`. CORS nur für die Domain von myLife und nur für die Export-Endpunkte.
- **Tests:** xUnit (Regeln und Eskalation mit `FakeTimeProvider`, Rechte in der Suche), bUnit (Komponenten), Testcontainers (PostgreSQL, Worker), Ende-zu-Ende-Abläufe mit Playwright.
