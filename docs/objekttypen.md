# myDocs – Objekttypen, Lebenszyklus und Prüfregeln

Stand: 27.11.2026, Entwurf. Die Objekttypen kommen aus `MyCommon.Catalog` (6). Grundlage ist der Katalog von myLife ([myLife/docs/objekttypen.md](https://github.com/eckis-corner/myLife/blob/main/docs/objekttypen.md)). Dieses Dokument beschreibt, was myDocs ergänzt.

## 1. Was jedes Objekt in myDocs zusätzlich hat

| Baustein | Beschreibung |
| --- | --- |
| Besitz | Haushalt oder Person (4, 34) |
| Zuständig | Person, bei Haushaltsobjekten Pflicht (12) |
| Lebenszyklus | Zustand nach dem Muster des Typs (9) |
| Wiedervorlage | Nächstes Datum aus den Prüfregeln, von Hand überschreibbar (13) |
| Zuletzt geprüft / überfällig seit | Aus den Vorgängen „Prüfung“ (14, 15) |
| Vorgänge | Offene und erledigte Vorgänge zum Objekt (11) |
| Dokumente | n:m, mit Versionen (21, 27) |
| Historie | Feldänderungen, Zustandswechsel, Besitzwechsel (27, 34) |
| Kommentare | Verlauf (50) |
| In myLife führen | Ja/Nein, vorbelegt aus `MyLifeRelevant` (57) |
| Nachfolger | Verweis bei „ersetzt durch …“ (10) |

## 2. Lebenszyklus-Muster (9, 10)

### Vertrag

```mermaid
stateDiagram-v2
    [*] --> InAbschluss
    InAbschluss --> Aktiv
    Aktiv --> Gekündigt: gekündigt zum …
    Gekündigt --> Aktiv: Kündigung zurückgenommen
    Gekündigt --> Beendet: Enddatum erreicht
    Aktiv --> Beendet
    Beendet --> Archiviert
```

| Übergang | Folgevorgang |
| --- | --- |
| → gekündigt | „Kündigungsbestätigung ablegen“, fällig nach 14 Tagen |
| → beendet | „Letzte Abrechnung prüfen“, „Lastschrift prüfen“ |

### Vertrag / Abo (309)

*aktiv, gekündigt, ruhend, beendet*, nur für den Typ `contract`. Beendete liegen sofort im Archiv, ruhende zahlen nichts. Folgevorgänge wie beim Muster Vertrag.

### Gültigkeit

```mermaid
stateDiagram-v2
    [*] --> Gueltig
    Gueltig --> LaeuftAb: Vorlauf vor Ablaufdatum (automatisch)
    LaeuftAb --> Abgelaufen: Ablaufdatum (automatisch)
    LaeuftAb --> Ersetzt
    Abgelaufen --> Ersetzt
    Ersetzt --> Archiviert
    Abgelaufen --> Archiviert
```

| Übergang | Folgevorgang |
| --- | --- |
| → läuft ab | „Verlängern oder ersetzen?“ |
| → abgelaufen | „Ersatz anlegen“ |
| → ersetzt | Wiedervorlage geht auf den Nachfolger über |

### Steuererklärung (182)

in Arbeit → abgegeben → beschieden → bestandskräftig → archiviert. Nach einem Einspruch oder geänderten Bescheid geht es von „beschieden“ zurück zu „abgegeben“. Bestandskräftige Jahre sind nicht mehr aktiv.

### Bestand

*vorhanden → abgegeben/verkauft → archiviert.* Wird ein Objekt abgegeben, entsteht der Vorgang „Zugehörige Verträge prüfen“ (z. B. die Kfz-Versicherung beim Verkauf des Autos), mit den verknüpften Objekten als Liste.

## 3. Zuordnung der Typen aus myLife

| Typ | Muster | In myLife führen (vorbelegt) |
| --- | --- | --- |
| Persönliche Daten | – (kein Lebenszyklus) | ja |
| Ausweisdokument | Gültigkeit | ja |
| Bankkonto, Depot, Schließfach | Vertrag | ja |
| Karte | Gültigkeit | ja |
| Kredit / Darlehen | Vertrag | ja |
| Versicherung | Vertrag | ja |
| Vertrag / Abo | Vertrag | ja |
| Urkunde / Dokument | Gültigkeit | ja |
| Immobilie, Fahrzeug, Wertgegenstand | Bestand | ja |
| Online-Konto, Domain, Krypto-Wallet, Gerät | Vertrag (Domain) bzw. Bestand | ja |
| Kontakt | – | ja |
| Arbeitgeber, Altersvorsorge, Steuern | Vertrag bzw. – | ja |
| Ablageort | – | ja (63) |
| Bestattung, Organspende, Haustier, Brief, Sonstiger Wunsch, Aufgabe der Checkliste, Passwortmanager | **nur in myLife** (64) | – |

## 4. Zusatztypen nur in myDocs (7, 176–179, 182, 249)

`MyLifeRelevant = false`. Sie stehen in `ObjectCatalog.MyDocsAreas` und `ObjectCatalog.MyDocsTypes` (my-common), nicht in den Listen, die myLife nutzt, und gehen nie nach myLife (176).

**Umgesetzt (29.11.2026):**

| Bereich | Typ | Muster | Felder |
| --- | --- | --- | --- |
| 13 Einkommen, Rente & Steuern | Steuerjahr (`taxYear`, 182) | Steuererklärung | Jahr, Steuern (Verweis), Steuerberater, Abgabefrist, abgegeben am, Bescheid vom, Einspruchsfrist bis, Erstattung / Nachzahlung; zeigt die steuerlich relevanten Dokumente des Jahres (180, 181) |
| 15 Anschaffungen & Rechnungen | Anschaffung (`purchase`) | Bestand | *Art* (Haushaltsgerät, Möbel, Elektronik, Werkzeug & Garten, Fahrrad, Sonstiges), Marke/Modell, Seriennummer, Händler, Kaufdatum, Kaufpreis, Gewährleistung bis, Zahlungskonto; Ablaufdatum = **Garantie bis** |
| 15 Anschaffungen & Rechnungen | Rechnung / Beleg (`invoice`) | – | *Art* (Handwerker, haushaltsnahe Dienstleistung, sonstige Dienstleistung, Kauf, Sonstiges), Aussteller, Rechnungsdatum, Betrag, davon Arbeitskosten (§ 35a EStG), bezahlt am, Zahlungskonto, steuerlich relevant, Steuerjahr |
| 16 Gesundheit | Arzt / Behandlung (`healthProvider`) | – | Person, *Fachrichtung*, Arzt/Praxis (Kontakt), Krankenversicherung, Anlass / Behandlung; Befunde, Rezepte und Rechnungen als Dokumente |
| 16 Gesundheit | Arztrechnung (`medicalBill`) | – | Person, Arzt/Praxis (Arzt / Behandlung oder Kontakt), Rechnungsdatum, Betrag, bezahlt am, Zahlungskonto, eingereicht bei und am, erstattet (Betrag) und am, steuerlich relevant, Steuerjahr |

**Umgesetzt (30.11.2026):**

| Bereich | Typ | Muster | Felder |
| --- | --- | --- | --- |
| 6 Urkunden & Dokumente | Korrespondenz (`correspondence`, 236) | Angelegenheit: offen → erledigt → archiviert | Gegenüber (Kontakt), Aktenzeichen / Zeichen, begonnen am, Bezug (Verweis); ein Eintrag je Angelegenheit, die Briefe als Dokumente |
| 0 Über mich | Schule / Ausbildung (`education`, 237) | – | *Art* (Schule, Studium, Berufsausbildung, Weiterbildung / Kurs, Sonstiges), Person, Einrichtung (Kontakt), Beginn, Ende, Abschluss; ein Eintrag je Person und Station, Zeugnisse als Dokumente |

**Umgesetzt (01.12.2026):**

| Bereich | Typ | Muster | Felder |
| --- | --- | --- | --- |
| 17 Technik & Netzwerk | Technikgerät (`techDevice`, 249) | Bestand | *Art* (Fernseher / Beamer, HiFi / Audio, Smart Speaker, Streaming / Receiver, Spielkonsole, Router / Modem, Switch / Access Point / Repeater, Server / NAS, PC / Mac, Laptop, Tablet, Smartphone, Drucker / Scanner, Smart Home, Kamera, Sonstiges), Marke / Modell, Seriennummer, Standort, Netzwerkanschluss (LAN, WLAN, ohne), bei LAN/WLAN Netzwerk (Verweis), Gerätename, IP- und MAC-Adresse; Betriebssystem / Firmware, Installationen & Dienste, Eintrag im Passwortmanager, Herstellerkonto, Gerät für den Notfall (myLife); Händler, Kaufdatum, Kaufpreis, Gewährleistung bis, Zahlungskonto; Ablaufdatum = **Garantie bis** |
| 17 Technik & Netzwerk | Netzwerk (`network`, 249) | – | *Art* (Heimnetz, Gastnetz, IoT / Smart Home, VPN, Sonstiges), Internetanschluss (Vertrag), Router (Technikgerät), WLAN-Name, Eintrag im Passwortmanager, IP-Bereich, Gateway, DHCP-Bereich, DNS-Server, VLAN-ID, Fernzugriff & Portfreigaben; Diagramm als Dokument |

**Umgesetzt (19.12.2026):**

| Bereich | Typ | Muster | Felder |
| --- | --- | --- | --- |
| 17 Technik & Netzwerk | Service (`service`, 305) | Service: aktiv → beendet → archiviert | Zweck, Server (Technikgerät), Port, *Installiert mit* (Docker Compose, Docker-Container ohne Compose, Paket, virtuelle Maschine, direkt installiert, Sonstiges), *Erreichbar über* (Reverse Proxy, Portfreigabe, nur VPN, nur Heimnetz, Sonstiges), Reverse Proxy (Service), Adresse, Domain (Verweis), initialer Login, Administrator-Login: Passwortmanager (Verweis) und Eintrag darin; Docker-Compose-Datei, Installation, Updates und White Paper als Dokumente |

Namen von Firmen, Personen, Ablageorten und Geräten wählen alle Typen aus den vorhandenen Einträgen (306).

## 5. Prüfregeln (13) – offen

Arbeitsstand für die Standardwerte. Jedes Objekt kann sie überschreiben.

| Typ | Prüfintervall | Fristregel |
| --- | --- | --- |
| Versicherung | 12 Monate | 6 Wochen vor dem letzten Kündigungstermin (Hauptfälligkeit minus Kündigungsfrist) |
| Vertrag / Abo | 6 Monate | 4 Wochen vor Ende der Mindestlaufzeit bzw. dem nächsten Kündigungstermin |
| Kredit | 12 Monate | 6 Monate vor dem Ende der Zinsbindung |
| Bankkonto, Depot | 12 Monate | – |
| Ausweisdokument, Karte | – | 3 Monate vor dem Ablauf |
| Urkunde (Vollmachten, Verfügungen) | 24 Monate | – |
| Anschaffung | – | 4 Wochen vor dem nächsten Ende von Garantie oder Gewährleistung (177) |
| Technikgerät | 12 Monate | wie die Anschaffung (249) |
| Netzwerk, Service | 12 Monate | – |
| Steuerjahr | – | 6 Wochen vor der Abgabefrist (solange nicht abgegeben), dann 2 Wochen vor dem Ende der Einspruchsfrist (182) |

## 6. Dokumentarten und Aufbewahrung (28)

Umgesetzt mit Entscheidung 174 (`RetentionRules` in `MyDocs.Shared`): Rechnung 2 Jahre ab Jahresende, Beleg 2 Jahre ab Dokumentdatum, Brief 3 Jahre, Vertrag/Police/Kündigung 3 Jahre nach dem Ende der Einträge, Bescheid und Kontoauszug 10 Jahre ab Jahresende, Urkunde und Gehaltsabrechnung dauerhaft. Mit Entscheidung 179 dazu: Garantieschein und Bedienungsanleitung bis zum Ende des Eintrags, Befund / Arztbrief dauerhaft, mit 305 Installation, Konfiguration / Docker Compose, Update und White Paper bis zum Ende des Eintrags; Rechnung und Beleg an einer Anschaffung zählen ab deren Ende. Die Tabelle unten war der Vorschlag dazu. Seit Entscheidung 253 sind das die Grundwerte: Unter **Verwaltung → Dokumentarten** lassen sich Name und Frist jeder Art ändern, Arten deaktivieren und eigene anlegen.

| Dokumentart | Aufbewahrung (Vorschlag) | Bezugspunkt |
| --- | --- | --- |
| Police / Vertrag | bis 3 Jahre nach dem Ende | Ende des Objekts |
| Beitrags- und Änderungsmitteilung | 3 Jahre | Dokumentdatum |
| Rechnung Handwerker / Dienstleistung am Grundstück | 2 Jahre (§ 14b UStG), steuerlich ggf. länger | Ende des Jahres |
| Kaufbeleg mit Garantie | solange man den Gegenstand hat, danach 2 Jahre (179) | Ende der Anschaffung |
| Steuerbescheid und Belege | bis zur Bestandskraft, Empfehlung 10 Jahre | Steuerjahr |
| Renten- und Versicherungsverlauf, Urkunden | dauerhaft | – |
| Kontoauszug | 10 Jahre bei steuerlichem Bezug, sonst 3 Jahre | Dokumentdatum |
| Korrespondenz | 3 Jahre | Dokumentdatum |
