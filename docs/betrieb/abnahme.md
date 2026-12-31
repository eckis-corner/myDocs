# Abnahme von M1 bis M7 auf der Synology

Checkliste für die Meilensteine M1 (Teil 1–8), M2 (Teil 9–12), M3 (Teil 13–17), M4 (Teil 18), M5 (Teil 19), M6 (Teil 20, dazu Zusatztypen und Steuern in Teil 22), M7 (Teil 21) und Hilfe und Menü (Teil 23) auf der DS1520+ ([meilensteine.md](../meilensteine.md)). Erst danach kommen echte Daten (67). Zum Abhaken: `[ ]` durch `[x]` ersetzen. Wenn etwas nicht wie beschrieben funktioniert: notieren, was du getan hast und was passiert ist, dann weiter mit dem nächsten Punkt.

Gebraucht werden drei Konten mit eigenen Mail-Adressen: **A** (Administrator), **B** (Mitglied) und **C** (Gast). Für Teil 1–8 müssen die Adressen nicht echt sein; für die Abnahme von M2 (Teil 9–12) brauchen A und B echte Postfächer.

## 1. Installation

- [ ] Ordner, `.env` und Rechte wie in [installation.md](installation.md), Abschnitte 1–3
- [ ] `MYDOCS_BACKUP_KEY` erzeugt (`openssl rand -base64 32`), in die `.env` eingetragen, **ausgedruckt** und getrennt von der NAS abgelegt
- [ ] Projekt im Container Manager gestartet, `http://<IP>:8090/health/ready` liefert `Healthy`
- [ ] Nginx Proxy Manager mit `client_max_body_size 110m;`, `https://mydocs.eckis-corner.de` erreichbar, Zertifikat gültig
- [ ] myLife läuft daneben unverändert weiter
- [ ] Die Seite sieht aus wie myLife, auch in Orange (233); Schrift Titillium Web; hell und dunkel umschaltbar; Deutsch und Englisch umschaltbar

## 2. Einrichtung und Anmeldung

- [ ] Einrichtungscode aus dem Protokoll von `mydocs-app-1`; ein falscher Code wird abgelehnt
- [ ] Konto A mit Passwort und Authenticator-App angelegt, die 10 Wiederherstellungscodes gesichert
- [ ] Nach einem Neustart des Containers steht kein Einrichtungscode mehr im Protokoll, `/setup` leitet zur Anmeldung
- [ ] Abmelden, neu anmelden: erst Passwort, dann Code. Derselbe Code ein zweites Mal wird abgelehnt
- [ ] Anmeldung mit einem Wiederherstellungscode klappt; derselbe Code klappt kein zweites Mal
- [ ] Fünfmal falsches Passwort: Konto für 15 Minuten gesperrt
- [ ] Konto → Sicherheit: Passkey hinzugefügt (Laptop oder Smartphone); bei der nächsten Anmeldung nach dem Passwort „Mit Passkey bestätigen“; die Authenticator-App geht weiterhin
- [ ] Konto → Sicherheit (246): Passwort mit falschem aktuellem Passwort → „Das aktuelle Passwort stimmt nicht.“; abweichende Wiederholung → Hinweis, nichts gesendet; richtig geändert → dieser Browser bleibt angemeldet, ein zweiter Browser ist nach spätestens einer Minute abgemeldet, der Desktop-Client verlangt eine neue Anmeldung; Anmeldung nur noch mit dem neuen Passwort; im Protokoll „Passwort geändert“
- [ ] Konto → Sicherheit (246): nach einer Anmeldung mit Passkey steht bei ihm unter „Zuletzt verwendet“ die Uhrzeit, bei unbenutzten „–“; „Passkey hinzufügen“ geht erst mit Bezeichnung
- [ ] Konto → Details (232): ein Foto (JPEG, Handy) als Bild gewählt → es steht oben rechts statt des Kontosymbols, auch nach dem Neuladen und im Desktop-Client; ein zweites Bild ersetzt es; eine SVG- oder PDF-Datei wird abgelehnt; „Bild entfernen“ → wieder das Kontosymbol; im Protokoll „Profilbild geändert“ bzw. „Profilbild entfernt“
- [ ] Konto → Details (245): Name und Vorname stehen in den Feldern; geändert und gespeichert → oben im Konto-Menü, im Haushalt und an neuen Aufgaben steht der neue Name, die Initialen folgen; ohne Name erscheint „Bitte einen Namen eingeben.“ und nichts wird gespeichert; die E-Mail-Adresse ist nicht änderbar; im Protokoll „Details geändert“

## 3. Benutzer und Haushalt (als A)

- [ ] Einstellungen → Benutzer: B als Mitglied und C als Gast angelegt, Aktivierungslinks kopiert
- [ ] B und C aktivieren ihr Konto über den Link (im privaten Fenster des Browsers oder auf dem Smartphone); ein zweites Öffnen des Links sagt „ungültig“
- [ ] Haushalt: alle drei als Personen sichtbar; als A ein Kind ohne Konto mit Geburtsdatum hinzugefügt
- [ ] Als C: Haushalt nur lesbar, kein Knopf „Neu“
- [ ] C gesperrt: Anmeldung von C sagt „gesperrt“; entsperrt: Anmeldung geht wieder
- [ ] Zugang von B zurückgesetzt: altes Passwort geht nicht mehr, neuer Link funktioniert
- [ ] Das eigene Konto lässt sich weder sperren noch herabstufen

## 4. Einträge (als A und B)

- [ ] Je Bereich mindestens ein Testeintrag, etwa Girokonto (IBAN), Haftpflicht, Stromvertrag, Ausweis mit Ablaufdatum
- [ ] Unter „Ablageorte“ zwei Orte; bei einem Schließfach den Ablageort des Schlüssels gewählt; das Datenblatt des Ablageorts zeigt „Verwendet in“
- [ ] Pflichtfeld leer lassen: Hinweis direkt am Feld
- [ ] B ändert den Eintrag von A; die Änderungen erscheinen unter „Änderungen“ mit Name, Zeit, alt → neu
- [ ] A und B bearbeiten denselben Eintrag gleichzeitig: wer zuletzt speichert, bekommt den Hinweis auf die Änderung des anderen
- [ ] Als C: Einträge lesbar, kein Knopf „Bearbeiten“ und kein „Neu“
- [ ] B legt einen **privaten** Eintrag an: A und C sehen ihn nicht, auch nicht in der Suche
- [ ] B gibt ihn A zum Lesen frei: A sieht ihn, kann ihn nicht ändern; im Protokoll von B steht „Eintrag angesehen (Freigabe)“
- [ ] Löschen: Eintrag liegt im Papierkorb, lässt sich wiederherstellen

## 5. Dokumente

- [ ] PDF hochgeladen: Vorschau im Browser; Bild hochgeladen: Vorschau
- [ ] Word- oder Excel-Datei hochgeladen: Der Download liefert die Originaldatei, die Vorschau ein PDF (ab M3)
- [ ] Neue Version derselben Datei hochgeladen: „2 Versionen“, die alte lässt sich herunterladen
- [ ] Eine Datei mit 50–100 MB hochgeladen (prüft die Grenze im Nginx Proxy Manager)
- [ ] Per SSH: `ls /volume1/docker/mydocs/data/app/files/*/` zeigt nur Dateien mit langen Hex-Namen; `strings` auf eine Datei zeigt keinen lesbaren Inhalt
- [ ] Mehrere Einträge (228): Die Police an „Hausrat“ hochladen, im Menü **Einträge zuordnen …** die Wohnung dazu → an beiden Einträgen dasselbe Dokument, darunter „Auch bei: …“ mit Link zum anderen; eine neue Version an einem Eintrag erscheint auch am anderen
- [ ] Löschen eines solchen Dokuments: Die Abfrage nennt den anderen Eintrag; **Nur hier entfernen** → nur noch beim anderen Eintrag, nichts im Papierkorb; **Überall löschen** → bei keinem mehr, im Papierkorb
- [ ] Verschieben (230): Ein Dokument am falschen Eintrag → **Verschieben …** → einen Eintrag aus einem anderen Bereich wählen → hier weg, dort mit allen Versionen; im Protokoll „Dokument vom Eintrag gelöst“ und „Dokument zugeordnet“

## 6. Suche

- [ ] Suche nach einem Teil der IBAN findet das Girokonto
- [ ] Suche nach „Privathaftpflicht“ findet die Haftpflicht, ein Tippfehler im Namen des Versicherers ebenfalls
- [ ] Suche nach einem Dateinamen findet das Dokument und führt zum Eintrag
- [ ] **Herunterladen** (298) am Eintrag, in Suche, Posteingang, Steuern, Archiv und Papierkorb liefert die Originaldatei; im Desktop-Client liegt sie danach im Ordner „Downloads“, beim zweiten Mal als „… (2)“, und **Im Ordner zeigen** markiert sie

## 7. Protokoll und Admin-Einsicht

- [ ] Einstellungen → Protokoll (als B): eigene Aktionen und die Freigabe aus Teil 4
- [ ] Einstellungen → Gesamtes Protokoll (als A): Anmeldungen, Fehlversuche aus Teil 2, Benutzerverwaltung; IPs gekürzt
- [ ] A schaltet die Admin-Einsicht ein (Rückfrage, gelbes Band): Der private Eintrag von B ist sichtbar, aber nicht änderbar
- [ ] Im Protokoll von B steht „Admin-Einsicht“ mit dem Namen von A
- [ ] Neu laden: Admin-Einsicht ist aus

## 8. Sicherung und Rücksicherung

- [ ] Einstellungen → Sicherung: kein Hinweis „kein Sicherungsschlüssel“; „Jetzt sichern“, die Sicherung erscheint in der Liste und unter `data/app/backup`
- [ ] Hauptschlüssel mit Code angezeigt, **ausgedruckt** und getrennt von der NAS abgelegt; im Protokoll steht „Hauptschlüssel angezeigt“
- [ ] Am nächsten Morgen: Sicherung um 3 Uhr ist da
- [ ] **Rücksicherung geprobt:** einen Testeintrag löschen, Projekt stoppen, `restore … --confirm` wie in [installation.md](installation.md), Abschnitt 7, Projekt starten – der Eintrag und sein Dokument sind wieder da
- [ ] `/volume1/docker/mydocs` ist in Hyper Backup aufgenommen

## 9. Einstellungen und Mail (M2, als A)

- [ ] Einstellungen → Allgemein und E-Mail: Adresse `https://mydocs.eckis-corner.de`, eigenes SMTP-Konto, **Speichern und Testmail an mich** kommt an
- [ ] Neu laden: beim Passwort steht „Hinterlegt“, das Passwort selbst ist nicht zu sehen
- [ ] Optional ntfy: Server eingetragen, Test an ein abonniertes Thema kommt in der App an
- [ ] Ein neues Konto D anlegen: Der Aktivierungslink kommt zusätzlich per Mail, der Link darin funktioniert
- [ ] Größte Datei auf 10 MB gesetzt: Eine Datei mit 20 MB wird abgelehnt; danach wieder 100 MB

## 10. Vorgänge und Wiedervorlage (M2)

- [ ] Ein Eintrag wird gekündigt (Lebenszyklus): Die Folgevorgänge erscheinen unter „Vorgänge“ und auf der Objektseite
- [ ] Bei einer Versicherung Hauptfälligkeit in zwei Monaten und Kündigungsfrist „1 Monat“ eingetragen: Spätestens nach 15 Minuten steht unter „Vorgänge“ die Frist „Kündigen oder verlängern?“
- [ ] Eine Prüfung mit Ergebnis abgeschlossen: „zuletzt geprüft“ am Eintrag ist heute
- [ ] Eine Prüfung zurückgestellt: nur mit Begründung, höchstens 30 Tage; die Begründung steht als Kommentar am Vorgang
- [ ] B kommentiert einen Vorgang von A; A sieht den Kommentar

## 11. Startseite (M2)

- [ ] Die Startseite zeigt fällige Vorgänge, Fristen, Zahlungen je Monat, Posteingang und Zustand des Bestands
- [ ] „Meins“ und „Haushalt“ zeigen unterschiedliche Zahlen, sobald B eigene Einträge hat
- [ ] Die Summe der Zahlungen stimmt mit den Beträgen der Verträge überein (jährlich ÷ 12 usw.)

## 12. Benachrichtigungen (M2, als A und B)

- [ ] Konto → Benachrichtigungen: B stellt die Zusammenfassung auf die nächste volle Stunde, **Speichern und testen** bringt eine Testmail
- [ ] Ein Vorgang von B mit Fälligkeit gestern: Zur gewählten Stunde kommt die Zusammenfassung, am selben Tag kein zweites Mal
- [ ] Ohne fällige Vorgänge kommt keine Zusammenfassung
- [ ] Konto → Benachrichtigungen (248): Karten „Tägliche Zusammenfassung“ und „Push-Nachrichten (ntfy)“ nebeneinander, als Mitglied darunter „Mail-Eingang“; der Hinweis unten nennt Uhrzeit und Adresse der Zusammenfassung und das ntfy-Thema; Zusammenfassung aus oder kein Thema → der Hinweis sagt es; ohne ntfy ist das Thema gesperrt und die Karte sagt warum
- [ ] Mit ntfy: Die Push-Nachricht nennt nur Zahlen, keine Titel

## 13. Verarbeitung und Volltext (M3.1, M3.2)

- [ ] Einstellungen → Verarbeitung: „Der Worker ist bereit.“, „0 fehlgeschlagen“
- [ ] Ein Brief, mit dem Handy fotografiert und als JPEG hochgeladen: kurz „Wird verarbeitet …“, dann Vorschaubild; die Vorschau ist ein PDF, gerade ausgerichtet
- [ ] Ein Scan als PDF ohne Text (vom Scanner): Die Suche nach einem Wort aus dem Brief findet das Dokument und zeigt die Stelle
- [ ] Eine Word- und eine Excel-Datei: Vorschaubild und Vorschau als PDF, der Download ist die Originaldatei
- [ ] Ein PDF mit Text (etwa eine Rechnung als Download): Suche nach der Rechnungsnummer findet es
- [ ] Suche nach einem Wort im Plural, das im Brief im Singular steht (etwa „Versicherungen“): wird gefunden
- [ ] B lädt ein Dokument an einen privaten Eintrag: A findet ein Wort daraus **nicht** (ohne Admin-Einsicht)
- [ ] Per SSH: `sudo docker exec mydocs-worker-1 ls /tmp` ist nach der Verarbeitung leer; `sudo docker exec mydocs-worker-1 python3 -c "import urllib.request; urllib.request.urlopen('https://example.com', timeout=5)"` scheitert (kein Internet)
- [ ] Worker stoppen, ein Dokument hochladen: Es wird gespeichert und bleibt „Wird verarbeitet …“; Worker starten: nach spätestens 10 Minuten fertig

## 14. Posteingang (M3.3, als A, B und C)

- [ ] B: Posteingang → **Hochladen** von drei Dateien: alle drei erscheinen als „Privat“; A sieht sie nicht, auch nicht in der Admin-Einsicht; C sieht im Menü keinen Posteingang
- [ ] B zuordnen: Titel ändern, Dokumentart „Rechnung“, Datum, zwei Einträge, „Vorgang dazu anlegen“ mit Fälligkeit; danach steht das Dokument an beiden Einträgen und der Vorgang unter „Vorgänge“ bei B
- [ ] B: **An den Haushalt geben**; A sieht es jetzt und kann **Selbst übernehmen**
- [ ] B: **Verwerfen**, unter **Papierkorb** **Zurückholen**
- [ ] Startseite: Der Block „Posteingang“ zählt bei „Meins“ nur den eigenen, bei „Haushalt“ auch den gemeinsamen; ein Klick auf einen Titel öffnet ihn im Posteingang
- [ ] Die Suche nach einem Wort aus einem Dokument im Posteingang findet es und führt in den Posteingang
- [ ] Ein Dokument eine Woche liegen lassen: Vorgang „Posteingang abarbeiten“ bei B, nach dem Zuordnen ist er weg

## 15. Kamera (M3.4, als B am Handy)

- [ ] Posteingang → **Kamera** → **Seite fotografieren**: Die Rückkamera öffnet sich; drei Seiten eines Briefs aufnehmen
- [ ] Eine Seite nach vorn schieben, eine drehen, eine an zwei Rändern zuschneiden: Die Vorschau zeigt es gleich
- [ ] **Als PDF in den Posteingang**: Das Dokument „Kamera …“ erscheint, nach der Verarbeitung mit Vorschaubild; die Vorschau zeigt die Seiten in der gewählten Reihenfolge, gerade ausgerichtet und zugeschnitten
- [ ] Die Suche nach einem Wort aus dem Brief findet das Dokument
- [ ] Am Computer: **Fotos wählen** mit mehreren Bildern auf einmal

## 16. Scan-Ordner (M3.5)

- [ ] Einstellungen → Verarbeitung: „Der Scan-Ordner wird beobachtet.“
- [ ] Einen Brief ins Ziel des Haushalts scannen: Nach spätestens einer Minute liegt er im Posteingang des Haushalts („Scanner“), die Datei ist aus dem Ordner verschwunden
- [ ] Einen mehrseitigen Brief scannen: Er kommt als ein Dokument mit allen Seiten an, nicht vorzeitig
- [ ] In das Ziel von B scannen: Er liegt im privaten Posteingang von B, A sieht ihn nicht
- [ ] Eine Textdatei in den Ordner legen: Sie landet in `_fehler`
- [ ] Im Papierkorb der Freigabe `scan` liegt nichts (Papierkorb aus)

## 17. Mail-Eingang (M3.6, als A und B)

- [ ] A: Einstellungen → Mail-Eingang ausfüllen, authserv-id eintragen; **Speichern und Postfach testen** meldet das Postfach als erreichbar
- [ ] B: Konto → Benachrichtigungen zeigt die Adresse des Mail-Eingangs; eine zweite eigene Adresse unter „Weitere Absenderadressen“ eintragen
- [ ] B leitet eine Mail mit einer PDF-Rechnung und einem Bild weiter: Nach spätestens 2 Minuten liegen beide im privaten Posteingang von B, Herkunft „Mail“ mit Absender und Betreff; die Mail liegt im Ordner `myDocs-verarbeitet`
- [ ] B schickt eine Mail ohne Anhang: Der Mailtext liegt als Dokument im Posteingang, die Vorschau ist ein PDF
- [ ] B schickt von der zweiten Adresse: kommt ebenfalls an
- [ ] Eine Mail von einer fremden Adresse: liegt in `myDocs-abgelehnt`, nichts im Posteingang
- [ ] Eine Excel-Datei mit Makro (.xlsm): im Posteingang mit „Enthält Makros“
- [ ] Eine Mail mit einer .zip- oder .html-Datei: der Anhang fehlt, der Rest kommt an
- [ ] Im Protokoll von B steht bei einer abgelehnten Mail der Grund

**Abnahme M3:** Ein Brief, der per Kamera, Scanner und Mail hereinkommt, ist jedes Mal durchsuchbar und zugeordnet.

## 18. Desktop-Client (M4, als B, auf Windows, macOS und Linux)

Anleitung: [desktop.md](desktop.md). Je System:

- [ ] Paket aus dem Release installieren und starten; **Im Browser anmelden** öffnet den Standardbrowser, nach **Erlauben** zeigt der Client die Übersicht
- [ ] Web-App → Konto → **Geräte** zeigt den Rechner als „Dieses Gerät“ nur im Client, im Browser ohne Markierung
- [ ] Konto → Geräte (247): Tabelle mit Symbol je System, Angemeldet am, Zuletzt aktiv und Letzte Adresse, nach Spalten sortierbar; Widerrufen über das Symbol am Zeilenende mit Rückfrage; bei „Dieses Gerät“ warnt die Rückfrage, dass sich der Client abmeldet; ohne Geräte führt „Anleitung öffnen“ zu „Den Desktop-Client verbinden“
- [ ] Vorschaubilder und PDF-Vorschau erscheinen im Client; **Herunterladen** öffnet die Datei schreibgeschützt in der Standard-App
- [ ] Eine Excel-Liste: **Bearbeiten**, ändern, speichern → Benachrichtigung, im Browser ist die Änderung da, weiter als eine Version im Status **Entwurf**; C bzw. A sieht „In Bearbeitung von B“ und kann keine Version hochladen
- [ ] WLAN aus, weiter ändern und speichern → Benachrichtigung „keine Verbindung“; Client beenden (Rückfrage), WLAN an, Client starten → die Änderung ist im Entwurf da
- [ ] A hebt die Sperre auf und lädt selbst eine Version hoch; B speichert danach → Benachrichtigung „Konflikt“, „… (Konflikt B …)“ steht am Eintrag, nichts ist überschrieben
- [ ] **Fertig**: Die Sperre ist weg, die Datei verschwindet aus „In Bearbeitung“
- [ ] Posteingang → **Ordner wählen**, eine PDF hineinlegen → nach wenigen Sekunden im Posteingang, die Datei liegt in `hochgeladen`
- [ ] Eine Datei in die Ablagefläche eines Eintrags ziehen → wird hochgeladen (auch im Browser prüfen)
- [ ] Gerät in der Web-App widerrufen → der Client zeigt wieder „Verbinden“
- [ ] **Abmelden** im Client → das Gerät verschwindet aus der Liste

**Abnahme M4:** Eine Excel-Liste lässt sich auf allen drei Systemen öffnen, ändern und speichern, und jede Speicherung steht im Entwurf auf dem Server (310).

## 19. Abgleich mit myLife (M5, als B, myLife ab 1.2)

Vorher: `MYDOCS_MYLIFE_URL` und `MYLIFE_MYDOCS_URL` gesetzt (installation.md, Abschnitt 6d).

- [ ] myDocs → Konto → **myLife**: Die Liste zeigt die eigenen Einträge und die Haushaltseinträge, für die B zuständig ist; ein Eintrag von C fehlt
- [ ] **Mit myLife verbinden** → das Token erscheint einmal; **In myLife öffnen** → myLife fragt nach dem Entsperren „Mit myDocs unter … verbinden?“, ohne Warnung zur Adresse
- [ ] Nach **Verbinden** zeigt myLife die Einträge als „neu“; **Verschlüsselt übernehmen** → die Einträge stehen in den Bereichen, das Datenblatt zeigt „gepflegt in myDocs“
- [ ] In myLife **Bearbeiten**: Titel und Felder sind gesperrt, Wunsch und Notiz lassen sich ändern und speichern
- [ ] An einer Versicherung in myDocs die Beitragshöhe ändern und die Police mit **Nach myLife übernehmen** markieren → myDocs → myLife zeigt „Seit dem letzten Abgleich hat sich etwas geändert“; in myLife zeigt die Übersicht „1 Änderungen aus myDocs“
- [ ] Übernehmen → in myLife stehen der neue Beitrag und die Police; die Seite myLife in myDocs zeigt „auf dem aktuellen Stand“
- [ ] Im Container von myLife (`docker exec` auf die Datenbank) `SELECT payload FROM objects LIMIT 1` → nur Chiffrat, kein Beitrag und kein Versicherer im Klartext
- [ ] **In myLife führen** an einem Eintrag ausschalten → beim nächsten Abgleich „nicht mehr in myDocs“, Standard „als eigenen Eintrag behalten“
- [ ] Eine Prüfung in myDocs 14 Tage überfällig werden lassen (oder einen Eintrag mit überfälliger Prüfung nehmen) → nach dem Abgleich zeigt das Datenblatt in myLife „Stand ungeprüft seit …“, auch im Lesemodus einer Vertrauensperson
- [ ] **Verbindung trennen** in myDocs → myLife meldet „Das Token gilt nicht mehr“
- [ ] In myLife **myDocs-Wiederherstellung** anlegen und den Ablageort der 24 Wörter eintragen

**Abnahme M5:** Eine Änderung an einer Versicherung in myDocs steht nach dem Abgleich verschlüsselt in myLife, und der myLife-Server sieht nur Chiffrat.

## 20. Komfort (M6, als B)

- [ ] **Zahlungen**: „Meins“ zeigt eigene und zuständige Einträge mit Beitrag; Summen je Monat und Jahr stimmen mit einer Rechnung von Hand überein
- [ ] „Haushalt“ zeigt auch, wofür A zuständig ist, nie private Einträge von A; Gruppieren nach Konto zeigt das belastete Girokonto
- [ ] Einen Vertrag **kündigen zum** in drei Monaten → er steht weiter in der Liste mit „gekündigt zum …“; „Nur gekündigte“ zeigt, was je Monat wegfällt
- [ ] Ein Dokument als **Rechnung** mit Dokumentdatum vor drei Jahren ablegen → an der Liste „aufbewahren bis …“; nach höchstens 15 Minuten der Vorgang **Aufräumen** mit Link zur Seite
- [ ] Seite **Aufräumen**: **Dauerhaft behalten** → die Zeile verschwindet, später schließt sich der Vorgang; nichts wurde gelöscht
- [ ] Eine **Police** an einer laufenden Versicherung hat keine Frist; nach „beendet“ steht dort Ende + 3 Jahre
- [ ] Einen Brief mit Policennummer oder IBAN eines Eintrags scannen → im Posteingang steht beim Zuordnen **Vorschläge:** mit dem Eintrag; ein Klick übernimmt ihn

**Abnahme M6:** Zahlungen, Aufräumen und Vorschläge funktionieren mit echten Unterlagen, und nichts wird ohne Klick gelöscht.

## 21. Vorlagen, Editor und PDF aus Markdown (M7, als A)

**Testdateien** auf dem Mac erzeugen: `python3 tools/abnahme/m7-testdaten.py` legt unter `TestResults/abnahme-m7` vier Dateien an:

| Datei | Wofür |
| --- | --- |
| `Kündigung (Abnahme).dotx` | Dateivorlage (Word) mit Platzhaltern für Absender, Empfänger, Versicherer und Policennummer |
| `Abnahme-Layout v1.dotx` | Layoutvorlage mit **blauem** Logo (drei weiße Balken) auf dem Deckblatt und in der Kopfzeile, deutsche Formatvorlagen wie aus einem deutschen Word |
| `Abnahme-Layout v2.dotx` | dieselbe Vorlage mit **orangem** Logo (weißer Kreis), später als neue Version |
| `Heizung und Haustechnik.md` | fremde Markdown-Datei mit Vorspann, HTML, tiefer Überschrift, fremden und eingebetteten Bildern, Tabelle und Fußnote |

Wer mag, prüft Punkt 4 und 5 zusätzlich mit einer echten, in Word gebauten Vorlage (etwa QuACX.dotx).

**Vorbereitung**

- [ ] Haushalt: A hat eine Anschrift (sie wird zum Absender)
- [ ] Ein Kontakt „Muster Versicherung AG“ mit mehrzeiliger Anschrift
- [ ] Eine Versicherung „Privathaftpflicht“ mit Versicherer „Muster Versicherung AG“ und Versicherungsnummer „PHV-55443“
- [ ] Einstellungen → Verarbeitung: „Der Worker ist bereit.“

**Punkt 1: Word-Brief aus einer Dateivorlage**

- [ ] Vorlagen → Dateivorlagen → **Vorlage hochladen**: `Kündigung (Abnahme).dotx`, Name „Kündigung“, Dokumentart „Kündigung“, für den ganzen Haushalt
- [ ] Desktop-Client: Eintrag „Privathaftpflicht“ → Dokumente **Neu** → Vorlage „Kündigung“; der Dialog fragt nach Absender und Empfänger; Empfänger aus den Kontakten „Muster Versicherung AG“ → **Anlegen**
- [ ] Das Dokument steht am Eintrag mit Dokumentart „Kündigung“ und öffnet sich sofort in Word (Check-out)
- [ ] Im Brief: Absender mit Anschrift oben rechts, Anschrift der Versicherung mehrzeilig, Datum von heute, Betreff „Kündigung meiner Privathaftpflicht, Versicherungsnummer PHV-55443“, im Text Policennummer und Versicherer; **nirgends ein `{{…}}`**
- [ ] Einen Satz ändern, speichern, **Fertig** → am Eintrag ist die Änderung da, Status **Entwurf**

**Punkt 2: Kapiteldokument „Dokumentation“ im Browser**

- [ ] Im Browser am Eintrag des Hauses (oder im Posteingang) **Neu** → Kapitelvorlage „Dokumentation“ → der Editor öffnet sich mit der Gliederung der Vorlage
- [ ] Text schreiben, ein Kapitel hinzufügen und einrücken, eine Tabelle, ein Bild (PNG oder JPEG) mit Beschriftung und eine Fußnote einfügen
- [ ] Neu laden: myDocs bietet den ungespeicherten Text an, **Weiterarbeiten** behält ihn
- [ ] **Speichern** → „Gespeichert.“, am Dokument weiter Version 1 im Status **Entwurf**

**Punkt 3: Markdown-Datei wird Kapiteldokument**

- [ ] `Heizung und Haustechnik.md` in den Posteingang hochladen und dem Eintrag des Hauses zuordnen
- [ ] Öffnen: Titel „Heizung und Haustechnik“, Kapitel Einleitung, Heizung (mit Unterkapitel Sommerbetrieb), Elektrik, Wasser
- [ ] Der Editor zeigt „Beim Übernehmen der Markdown-Datei ging etwas verloren:“ mit fünf Hinweisen: Vorspann, HTML, Bilder von fremden Servern, Bilder neben der .md, Überschriften tiefer als Ebene 4
- [ ] Das eingebettete Bild (rot und grün) ist im Kapitel „Elektrik“ zu sehen; die beiden anderen Bilder sind nur noch als Text da
- [ ] Die Tabelle steht im Kapitel „Heizung“, die Spalte „Baujahr“ rechtsbündig
- [ ] Die Fußnote steht im Kapitel „Heizung“ als Fußnote, nicht als `[^wartung]` im Text, obwohl ihr Text in der .md ganz am Ende steht
- [ ] Version 1 ist die Originaldatei (Download liefert die .md unverändert); **Freigeben**, **Neue Fassung** und **Speichern** machen Version 2 im eigenen Format

**Punkt 4: PDF im Design einer eigenen Layoutvorlage**

- [ ] Vorlagen → Layoutvorlagen → **Vorlage hochladen**: `Abnahme-Layout v1.dotx`, Name „Abnahme-Layout“
- [ ] Die Prüfung meldet nur „Formatvorlage fehlt, myDocs ergänzt sie: mydocs code“; keine Warnung zu Schriften (Arial wird maßgleich ersetzt)
- [ ] **Probe-PDF ansehen**: blaues Logo auf dem Deckblatt und klein in der Kopfzeile, Überschriften blau
- [ ] In der „Dokumentation“: **Verweis auf ein Dokument …** auf „Heizung und Haustechnik“ und auf den Kündigungsbrief aus Punkt 1
- [ ] In beiden Kapiteldokumenten **PDF-Einstellungen** → Layoutvorlage „Abnahme-Layout“; **Vorschau (PDF)** zeigt das Design mit Wasserzeichen „Entwurf“, auch in Safari
- [ ] In beiden **Speichern** und **Freigeben**, dann **Als PDF herunterladen**. Im PDF:
  - Deckblatt mit blauem Logo, Titel, Autor, Datum und Fassung
  - Inhaltsverzeichnis mit Seitenzahlen, die stimmen
  - jedes Kapitel der Ebene 1 auf einer neuen Seite, nummeriert
  - Kopfzeile mit Logo und Titel, Fußzeile „Fassung … · Datum“ und „Seite x von y“
  - Tabelle, Bild mit Beschriftung, Fußnote unten auf der Seite
  - in der „Dokumentation“ am Ende „Mitgeltende Dokumente“ mit „Heizung und Haustechnik“ und dem Kündigungsbrief, jeweils mit Datum
  - Änderungsverzeichnis mit den Änderungsnotizen
- [ ] **Als Word herunterladen** öffnet sich in Word ohne Reparaturmeldung
- [ ] **PDF als eigenes Dokument ablegen** → ein PDF-Dokument am selben Eintrag
- [ ] Zeit für das PDF der „Dokumentation“ auf der DS1520+ notieren (Klick bis Download): ______ s

**Punkt 5: Neues Logo ändert erst die nächste Fassung**

- [ ] Layoutvorlage „Abnahme-Layout“ → **Neue Version hochladen**: `Abnahme-Layout v2.dotx` → „2 Versionen“, Probe-PDF mit orangem Logo
- [ ] „Dokumentation“ → **Als PDF herunterladen**: weiterhin **blaues** Logo (die Fassung merkt sich Version 1 der Vorlage)
- [ ] **Neue Fassung**, eine Kleinigkeit ändern, **Speichern**, **Als PDF herunterladen**: jetzt **orangenes** Logo
- [ ] „Heizung und Haustechnik“ (ohne neue Fassung) zeigt noch blau; im Menü des Dokuments **PDF mit aktueller Vorlage neu erzeugen** → nach kurzer Zeit orange, ohne neue Version des Dokuments
- [ ] Das abgelegte PDF aus Punkt 4 bleibt blau

**Abnahme M7:** Brief aus Word-Vorlage, Kapiteldokument aus dem Browser und aus einer .md, PDF im eigenen Design mit Verzeichnis und Mitgeltenden, und eine neue Vorlage ändert erst die nächste Fassung.

## 22. Zusatztypen und Steuern (nach M6, als B)

**Anschaffungen & Rechnungen**

- [ ] In der Navigation stehen die Bereiche „Anschaffungen & Rechnungen“ und „Gesundheit“ vor den Ablageorten
- [ ] **Anschaffung** „Waschmaschine“: Art Haushaltsgerät, Kaufdatum, Kaufpreis, Garantie bis in 3 Wochen, Gewährleistung bis in 2 Jahren; Kaufbeleg als Dokumentart „Rechnung“ und einen Garantieschein anhängen
- [ ] Nach höchstens 15 Minuten der Vorgang „Garantie endet bald: Gerät prüfen und Mängel melden“
- [ ] Am Kaufbeleg steht kein „aufbewahren bis“, solange die Anschaffung vorhanden ist; nach „abgegeben/verkauft“ steht dort Ende + Aufbewahrungsdauer
- [ ] An der Anschaffung gibt es keinen Schalter „In myLife führen“; nach dem Abgleich taucht sie in myLife nicht auf
- [ ] **Rechnung / Beleg** „Heizungswartung“: Art Handwerker, Betrag, davon Arbeitskosten, steuerlich relevant mit Steuerjahr des Vorjahres

**Gesundheit**

- [ ] **Arzt / Behandlung** mit Person, Fachrichtung und Praxis aus den Kontakten; einen Befund als Dokumentart „Befund / Arztbrief“ anhängen (Aufbewahrung: dauerhaft)
- [ ] **Arztrechnung** mit Verweis auf die Behandlung, Betrag, eingereicht und erstattet, steuerlich relevant mit Steuerjahr des Vorjahres

**Steuern**

- [ ] Eintrag **Steuerjahr** (Bereich „Einkommen, Rente & Steuern“) für das Vorjahr mit Abgabefrist in 5 Wochen → Frist zur Abgabe unter „Vorgänge“; „abgegeben am“ und „Einspruchsfrist bis“ in 10 Tagen eintragen → die Frist gilt jetzt der Einspruchsfrist
- [ ] An einem beliebigen Dokument **Angaben ändern** → „Steuerlich relevant“: Steuerjahr vorgeschlagen, Kategorie „Spenden & Beiträge“ wählen
- [ ] Seite **Steuern**, Vorjahr: das Dokument unter „Spenden & Beiträge“, die Dokumente der Heizungswartung und der Arztrechnung „über den Eintrag“ unter „Handwerker & haushaltsnahe Dienste“ und „Krankheitskosten“; unter „Einträge des Jahres“ beide Rechnungen mit Betrag
- [ ] Eine Lohnsteuerbescheinigung (oder eine Zuwendungsbestätigung) scannen → im Posteingang ist das Steuerjahr vorausgefüllt; ein zweites Dokument dieser Art an einen Eintrag legen → in der Dokumentliste und unter „Vorschläge“ „Steuerlich relevant für …?“; **Übernehmen** markiert es, **Nicht steuerlich** lässt den Vorschlag nicht wiederkommen
- [ ] Ein privates Dokument von A mit Steuerjahr: B sieht es auf der Seite „Steuern“ nicht
- [ ] Suche ohne Begriff mit Filter Steuerjahr und Steuerkategorie zeigt dieselben Dokumente; die Adresse enthält die Filter
- [ ] **Als ZIP herunterladen**: je Kategorie ein nummerierter Ordner, Dateien als „Datum Titel.endung“, „Übersicht.csv“ öffnet sich in Excel mit Umlauten und Spalten; Vorschläge sind nicht dabei; im Protokoll steht jedes Dokument als Download
- [ ] Im Desktop-Client gibt es keinen ZIP-Export

**Abnahme Zusatztypen und Steuern:** Belege zu Anschaffungen, Handwerkern und Arzt stehen an ihrem Eintrag, und die Seite „Steuern“ sammelt ein Jahr vollständig für die Steuerberatung.

## 23. Hilfe und Menü (als A und C)

- [ ] Seitenleiste: oben das Hauptmenü bis „Aufräumen“, unten immer sichtbar **Einstellungen**, **Hilfe** (Erste Schritte, Anleitungen, Hilfe zu diesem Fenster), **Konto**; mit aufgeklappten „Einstellungen“ und „Konto“ scrollt die untere Leiste selbst
- [ ] Als A: unter **Einstellungen** Protokoll, Papierkorb, Allgemein, Benutzer, Gesamtes Protokoll, Sicherung; als C nur Protokoll und Papierkorb
- [ ] **Konto**: Benachrichtigungen, Sicherheit, Geräte, myLife, Abmelden; **Konto → Abmelden** führt zur Anmeldung (im Desktop-Client zu „Verbinden“)
- [ ] Konto-Menü oben rechts: Name, Sicherheit, als A die Admin-Einsicht, Abmelden
- [ ] **❓** oben in der Leiste öffnet und schließt das Hilfefenster, die Seite rückt ein; im Bereich **Hilfe** wechselt der Inhalt mit Seite, Reiter und Dialog
- [ ] **Haushalt → Neu**: Der Dialog steht neben dem Hilfefenster, sein ❓ zeigt die Hilfe zum Dialog; das Fenster lässt sich dabei scrollen und schließen
- [ ] **Erste Schritte**: zehn Punkte zum Abhaken, jeder Knopf öffnet den richtigen Bereich; ein neuer Eintrag hakt „Den ersten Eintrag anlegen“ von selbst ab; die Haken sind auch auf einem anderen Gerät da; die Zahl am Fragezeichen sinkt mit jedem Punkt
- [ ] Rand des Menüs und des Hilfefensters ziehen: Die Breite bleibt nach dem Neuladen, Doppelklick setzt sie zurück
- [ ] Unter einer langen Liste **Zeilen je Seite** auf **Alle** stellen, wegwechseln und zurück: Die Wahl bleibt; **Konto → Details → Zeilen je Seite** gilt für alle Listen
- [ ] Auf dem Smartphone liegt das Hilfefenster über der Seite und lässt sich mit dem Kreuz schließen
- [ ] **Anleitungen**: Suche nach „Posteingang“ klappt die Treffer auf; „Zu …“ führt auf die richtige Seite
- [ ] Abmelden, dann `https://mydocs.eckis-corner.de/tutorial` und `/guide` aufrufen: Die Ersten Schritte und die Anleitungen sind ohne Anmeldung lesbar, die Seitenleiste ist leer
- [ ] Sprache auf Englisch: Alle drei Bereiche der Hilfe sind englisch
- [ ] Stichproben: Was Hilfe und Anleitungen zu Posteingang, Vorgängen und Desktop-Client sagen, stimmt mit der App überein (Abweichungen notieren)

## 24. Konto zurücksetzen (als A, per SSH)

- [ ] `tools/reset-user.sh` in den Projektordner kopieren; `sudo sh reset-user.sh <Adresse von C>`, Rückfrage mit `ja` → Aktivierungslink erscheint
- [ ] C kommt mit Passwort und Passkey nicht mehr hinein; über den Link neues Passwort und Authenticator-App → Anmeldung klappt, die Daten von C sind da
- [ ] Im Protokoll steht „Zugang zurückgesetzt“ mit „Kommandozeile“

## 25. Update per Skript (als A, per SSH)

- [ ] `tools/update.sh` in den Projektordner kopieren; `sudo sh update.sh` zeigt laufende und eingestellte Version und läuft ohne Rückfragen durch
- [ ] Mit Sicherungsschlüssel: neue Datei unter `data/app/backup`, im Protokoll „Sicherung erstellt“; ohne Schlüssel kommt eine Warnung und das Update läuft weiter
- [ ] Eine Zeile in der `docker-compose.yml` ändern → das Skript zeigt den Unterschied und übernimmt die neue; die alte liegt als `.bak` daneben
- [ ] Nach dem Update „Fertig: alt → neu“; Anmeldung, Dokument öffnen und Vorschau (Worker) gehen

## 26. Dokumentnummer (234, 235, als B)

- [ ] Nach dem Update: jedes Dokument zeigt in der Liste vor dem Dateinamen eine Nummer D-…; die ältesten haben die kleinsten, keine kommt doppelt vor
- [ ] Ein neues Dokument (Upload, Posteingang, Vorlage) bekommt die nächste Nummer; ein Dokument löschen und eins hochladen → die gelöschte Nummer kommt nicht wieder
- [ ] **Bearbeiten** am Dokument zeigt oben „Dokumentnummer: D-…“
- [ ] Suche nach `D-000001` und nach `d1` findet genau dieses Dokument; das private Dokument von C findet B auch mit der Nummer nicht
- [ ] Word-Vorlage mit `{{Dokumentnummer}}` → das neue Dokument enthält seine eigene Nummer
- [ ] Kapiteldokument mit `[[dokument:D-…|Text]]` im Markdown-Modus, **Speichern** → PDF mit „Mitgeltende Dokumente“ und Spalte **Nr.**
- [ ] Nach einer Rücksicherung bekommt ein neues Dokument eine höhere Nummer als alle zurückgeholten

## 27. Korrespondenz und Schule / Ausbildung (236, 237, als B)

- [ ] **Urkunden & Dokumente → Neu → Korrespondenz** „Nebenkosten 2025“ mit Gegenüber und Aktenzeichen; Zustand „offen“; der Schalter „In myLife führen“ fehlt
- [ ] Einen Brief mit diesem Aktenzeichen in den Posteingang scannen → die Angelegenheit steht unter den Vorschlägen
- [ ] Zustand auf **erledigt** (Datum ist Pflicht), danach wieder auf **offen**
- [ ] **Über mich → Neu → Schule / Ausbildung** ohne Art → Fehler; mit Art „Schule“, Person und Einrichtung gespeichert; ein Zeugnis als „Urkunde / Nachweis“ angehängt → „dauerhaft aufbewahren“
- [ ] Nach dem nächsten Abgleich mit myLife: keiner der beiden Einträge ist dort

## 28. Meldungen an Administratoren (238–240, als A)

- [ ] Unter **Konto → Benachrichtigungen** ein ntfy-Thema eintragen und in der ntfy-App abonnieren
- [ ] Sobald unter **Einstellungen → Verarbeitung** eine Datei als fehlgeschlagen zählt (eine Verarbeitung gibt erst nach gut einem Tag Wiederholungen auf): Mail „myDocs: Verarbeitung fehlgeschlagen“ und Push kommen **einmal**, oben in der App steht der rote Hinweis mit **Nachsehen** → Einstellungen
- [ ] **Erneut versuchen** → nach spätestens 5 Minuten ist der Hinweis weg; im gesamten Protokoll stehen „Meldung an Administratoren“ und „Problem behoben“
- [ ] Unter **Einstellungen → Mail-Eingang** ein falsches Passwort speichern → nach gut 30 Minuten Mail „Mail-Eingang gestört“ mit der Fehlermeldung; richtiges Passwort → der Hinweis verschwindet
- [ ] Unter **Einstellungen → Mailversand** ein falsches SMTP-Passwort speichern und eine **Testmail** senden → nach gut 20 Minuten kommt „Mails nicht zustellbar“ als **Push** (die Mail selbst geht ja nicht), der Hinweis steht in der App; richtiges Passwort → die Testmail geht raus, der Hinweis verschwindet spätestens nach 24 Stunden
- [ ] B (kein Administrator) sieht keinen Hinweis und bekommt keine Meldung

## 29. Installer und automatische Aktualisierung (241–243, als B)

Voraussetzung: Es gibt zwei Releases, etwa `v1.0.0` und `v1.0.1`, und die Synology läuft auf `1.0.0` (`MYDOCS_VERSION=1.0.0`).

- [ ] Windows: `myDocs-win-x64-Setup.exe` aus dem Release `v1.0.0` → SmartScreen **Trotzdem ausführen** → myDocs startet ohne Rückfrage nach Administratorrechten, steht im Startmenü
- [ ] macOS: `myDocs-osx-arm64-Setup.pkg` → **Datenschutz & Sicherheit → Trotzdem öffnen** → installieren → myDocs unter „Programme“
- [ ] Linux: AppImage ausführbar machen und starten
- [ ] Je System verbinden wie in Teil 18: Anmeldung, Check-out und Eingangsordner gehen wie vorher
- [ ] Nach einer Minute erscheint **kein** Hinweis auf ein Update, obwohl `v1.0.1` existiert (der Server ist noch `1.0.0`)
- [ ] Synology auf `1.0.1` aktualisieren, Client neu starten → nach gut 30 Sekunden „Version 1.0.1 von myDocs ist geladen“; **Jetzt neu starten** mit Rückfrage → der Client kommt mit 1.0.1 wieder, die Anmeldung ist noch da
- [ ] Auf einem zweiten Rechner den Hinweis ignorieren und den Client beenden → beim nächsten Start läuft 1.0.1
- [ ] Mit einer ausgecheckten Datei neu starten → sie ist danach weiter ausgecheckt, Speichern lädt weiter hoch
- [ ] Windows: Deinstallieren über **Einstellungen → Apps** entfernt das Programm, `%APPDATA%\myDocs` bleibt

## 30. Technik und Netzwerk (249, als B)

- [ ] In der Navigation steht **Technik & Netzwerk** zwischen Gesundheit und Ablageorten
- [ ] **Neu → Netzwerk** „Heimnetz“ mit Internetanschluss (Vertrag), IP-Bereich und WLAN-Name; ein Diagramm als Dokument angehängt; der Schalter „In myLife führen“ fehlt
- [ ] **Neu → Technikgerät** ohne Art → Fehler; mit Art „Fernseher / Beamer“, Standort und Netzwerkanschluss **ohne** → keine Felder für Adressen; auf **WLAN** umgestellt → Netzwerk, Gerätename, IP- und MAC-Adresse erscheinen
- [ ] Ein Router als Technikgerät, danach im Heimnetz als **Router** gewählt; das Datenblatt des Netzes verlinkt auf den Router
- [ ] Die Suche nach einer IP-Adresse und nach einem Dienst aus **Installationen & Dienste** findet das Gerät
- [ ] Ein Gerät hat die Prüfung „alle 12 Monate“; mit **Garantie bis** in drei Wochen steht die Frist „Garantie oder Gewährleistung endet“ auf dem Dashboard
- [ ] Kaufbeleg als **Rechnung** angehängt → kein Aufbewahrungsende; Gerät auf **abgegeben** → Ende 2 Jahre danach
- [ ] Nach dem nächsten Abgleich mit myLife: keiner der Einträge ist dort; ein verknüpftes **Gerät** unter Digitales geht wie bisher
- [ ] In der Liste steht unter **Art** etwa „Fernseher / Beamer“ oder „Service“; Klick auf die Spalte sortiert, das Feld **Art** filtert nach Technikgerät, Netzwerk, Service oder einer genaueren Art (315)

## 31. Ausdünnen alter Versionen (250, als A)

Voraussetzung: Ein Dokument ohne Freigabe, etwa ein PDF, mit vielen Versionen durch mehrmaliges Hochladen über einige Tage. Freigegebene Fassungen bleiben immer (310).

- [ ] **Einstellungen → Allgemein → Alte Versionen**: Der Schalter ist aus, die Fristen stehen auf 30 und 365 Tagen
- [ ] **Je Tag eine Version bis** auf 10 Tage → **Vorschau** markiert die Fristen als Fehler; zurück auf 365 → **Vorschau** nennt eine Zahl (mit frischen Versionen meist „keine Version“)
- [ ] Zum Ausprobieren **Alle Versionen behalten** auf 1 Tag → **Vorschau** zählt die Speicherungen von vorgestern und älter, außer der letzten je Tag
- [ ] Einschalten, **Speichern**; am nächsten Tag hat das Dokument weniger Versionen, die erste und die aktuelle sind noch da, die Nummern haben Lücken
- [ ] Im Protokoll des Dokuments steht „Alte Versionen ausgedünnt“ mit den Nummern
- [ ] Ein Dokument mit Aufbewahrung **dauerhaft** und ein ausgechecktes Dokument behalten alle Versionen
- [ ] Danach **Alle Versionen behalten** wieder auf 30 Tage stellen (oder ausschalten) und speichern

## 32. Offline lesen im Desktop-Client (251, als B)

- [ ] Im Client einen Eintrag mit zwei Dokumenten öffnen, oben **Offline verfügbar** anklicken → Meldung „Auf diesem Rechner offline verfügbar.“, das Symbol ist gefüllt
- [ ] **Offline verfügbar** in der Seitenleiste zeigt den Eintrag mit „2 Dokumente“ und dem Stand
- [ ] Im Ordner `offline` des Clients (Windows `%APPDATA%\myDocs`, macOS/Linux `~/.config/myDocs`) lässt sich keine Datei öffnen oder lesen
- [ ] WLAN aus (oder den Container stoppen), **Erneut versuchen** bzw. Client neu starten → Offline-Seite mit dem Eintrag, Datenblatt mit den Feldern, zuständiger Person und Ablageort
- [ ] Filter mit einem Teil des Titels findet den Eintrag; ein verknüpfter Eintrag, der nicht offline ist, steht ohne Link da
- [ ] **Öffnen** zeigt ein Dokument schreibgeschützt in der Standard-App
- [ ] Wieder online: im Browser eine neue Version hochladen, im Client **Jetzt abgleichen**, offline öffnet sich die neue Fassung
- [ ] Im Protokoll des Dokuments steht das Öffnen mit „(offline)“
- [ ] Im Browser den Eintrag löschen → nach **Jetzt abgleichen** ist er aus der Liste verschwunden
- [ ] **Abmelden** im Client → der Ordner `offline` ist weg

## 33. WebDAV für Office (252, als B, im Browser)

Voraussetzung: Microsoft Office auf Windows und/oder Mac, LibreOffice zum Vergleich, Adresse der Instanz eingetragen.

- [ ] Am Word-Dokument im Browser **In Word bearbeiten** → Rückfrage des Browsers bestätigen → Word öffnet das Dokument ohne Anmeldung
- [ ] Im zweiten Browser als A: „In Bearbeitung von B“, kein **In Word bearbeiten** und kein Hochladen einer Version
- [ ] In Word ändern und speichern → am Dokument ist die Änderung von B da, weiter Version 1 im Status **Entwurf**; nochmal speichern ebenso
- [ ] Word schließen → nach dem Neuladen ist das Dokument frei
- [ ] Gleiches mit Excel (xlsx) und PowerPoint (pptx)
- [ ] Im Menü **In LibreOffice bearbeiten** → LibreOffice öffnet und speichert zurück
- [ ] **Adresse zum Bearbeiten kopieren**, **Sperre aufheben**, die Adresse in Word über **Datei → Öffnen** eingeben → sie geht nicht mehr
- [ ] Im Protokoll: „Ausgecheckt“ mit WebDAV, „Gespeichert“ mit „(WebDAV)“; im Container-Protokoll steht der Schlüssel nicht, nur `/dav/…/Datei.docx`
- [ ] Im Desktop-Client gibt es den Knopf nicht; **Bearbeiten** checkt dort weiter aus

## 34. Dokumentarten (253, als A)

- [ ] **Einstellungen → Dokumentarten**: die eingebauten Arten mit Aufbewahrung und den Spalten **Dokumente** und **Vorlagen**; nach jeder Spalte sortierbar
- [ ] „Rechnung“ anklicken, Frist von 2 auf 1 Jahr ab Jahresende → gibt es alte Rechnungen, nennt myDocs vorher ihre Zahl; **Trotzdem speichern** → sie stehen unter **Aufräumen**, gelöscht ist nichts. Danach wieder auf 2 Jahre
- [ ] Namen von „Schreiben“ in „Brief“ ändern → in den Auswahllisten (Posteingang, Dokumentangaben) und im Englischen steht „Brief“; **Zurücksetzen** holt Name und Frist zurück, die Markierung „angepasst“ verschwindet
- [ ] **Neu**: Dokumentart „Nebenkostenabrechnung“, 3 Jahre ab Jahresende → erscheint als „eigene“ in den Auswahllisten; einem Dokument zuweisen → **Löschen** ist gesperrt
- [ ] Eine unbenutzte eigene Art anlegen und **Löschen** → weg; eine eingebaute Art lässt sich nicht löschen
- [ ] „Garantieschein“ **Deaktivieren** → nicht mehr in den Auswahllisten; ein Dokument mit Garantieschein zeigt die Art weiter; wieder **Aktivieren**
- [ ] Als B: kein Reiter **Dokumentarten** in den Einstellungen

## 35. Posteingangsregeln (254–258, als A und B)

Voraussetzung: Scan-Ordner und Mail-Eingang wie in Teil 16 und 17 eingerichtet; zwei Einträge für B, etwa „Girokonto“ und „Arbeitgeber“.

- [ ] Als A **Einstellungen → Posteingangsregeln → Neu** ohne Bedingung oder ohne Wirkung → Hinweis, **Speichern** gesperrt
- [ ] Regel „Gehaltsabrechnung“: Stichwörter `Gehaltsabrechnung, Entgelt`, **Ein Stichwort genügt**; **Titel setzen** `Gehaltsabrechnung {JJJJ}-{MM}`, Dokumentart „Gehaltsabrechnung“, **Steuerkategorie vorschlagen** „Arbeit & Beruf“, unter **Einträge vorschlagen** beide Einträge in der nach Art gruppierten Liste ankreuzen (die Liste bleibt offen), **In den Posteingang von** B → in der Übersicht eine Zeile mit je einem Chip pro Wirkung und Eintrag
- [ ] Eine Gehaltsabrechnung in den Posteingang des Haushalts scannen → sie liegt im privaten Posteingang von B, mit Titel „Gehaltsabrechnung <Jahr>-<Monat>“ und Dokumentart „Gehaltsabrechnung“
- [ ] Als B beim Zuordnen: beide Einträge unter **Vorschläge:** mit „Regel „Gehaltsabrechnung““ und schon angekreuzt; **Steuerlich relevant** ist an, Steuerjahr und Kategorie vorausgefüllt mit „erkannt: Regel „Gehaltsabrechnung““
- [ ] Unter dem Dokumentdatum stehen unter **Im Text:** Datumsangaben aus der Abrechnung; ein Klick übernimmt eines
- [ ] Im Protokoll des Dokuments „Regel für den Posteingang angewendet“ mit dem Namen der Regel
- [ ] Zweite Regel „Lohnsteuerbescheinigung“ mit Eingangskanal **Mail** und Titel `Lohnsteuerbescheinigung {VORJAHR}`; eine Mail mit PDF schicken → Titel mit dem Vorjahr
- [ ] Ein Dokument, auf das beide Regeln passen: den Titel setzt die obere; mit den Pfeilen unter **Reihenfolge** tauschen → beim nächsten passenden Dokument setzt ihn die andere
- [ ] Regel mit **Aktiv** ausschalten → ein neues passendes Dokument bleibt unverändert
- [ ] **In den Posteingang von** wirkt nicht auf ein Dokument, das B privat hochlädt
- [ ] Einen vorgeschlagenen Eintrag löschen → in der Übersicht der Regel in Warnfarbe „(Eintrag gelöscht)“; eine Regel mit deaktivierter Dokumentart zeigt die Art in Warnfarbe und setzt sie nicht
- [ ] Regel löschen → bereits bearbeitete Dokumente behalten Titel und Dokumentart
- [ ] **Automatisch zuordnen** ist ohne Eintrag gesperrt; mit einem Haushaltseintrag einschalten, **Speichern** → myDocs bietet **Jetzt auf den Posteingang anwenden** an
- [ ] Ein passendes Dokument in den Posteingang des Haushalts scannen → nach der Texterkennung steht es am Eintrag und im Posteingang unter **Automatisch zugeordnet** mit dem Namen der Regel
- [ ] **Zurück in den Posteingang** → es liegt wieder dort und bleibt liegen, bis **Erneut analysieren** gewählt wird
- [ ] Dasselbe Dokument privat hochladen → es bleibt im Posteingang, der Haushaltseintrag ist vorausgewählt
- [ ] Am Eintrag ein Dokument mit eigenem Titel **Erneut analysieren** → die Regel überschreibt den Titel, Datum und Steuerjahr bleiben

## 36. Hilfe zu den neuen Funktionen (als A)

- [ ] **Anleitungen**: Suche nach „Posteingangsregel“ und „Dokumentart“ findet die Themen **Regeln für den Posteingang** und **Dokumentarten und Aufbewahrungsfristen**; ihre Knöpfe führen in die richtigen Reiter der Einstellungen
- [ ] Im Bereich **Hilfe** zeigen die beiden Reiter ihre eigene Erklärung und verweisen auf diese Themen; dasselbe auf Englisch

## 37. Archiv und Papierkorb (als B)

- [ ] Dokument an einem Eintrag **Ins Archiv**: verschwindet unter **Aktuell**, steht unter **Archiv**; **Aus dem Archiv holen** bringt es zurück
- [ ] Vertrag auf **beendet** setzen: seine Dokumente liegen im Archiv; zurück auf **aktiv**: wieder aktuell
- [ ] Nach dem Update stehen unter **Kontakte & Firmen** Firmen für die bisherigen Versicherer, Banken und Anbieter; die Einträge sind mit ihnen verknüpft (Symbol im Feld), ein privat verliehener Kredit nicht
- [ ] Ein Kontakt des Haushalts, für den jemand anderes zuständig ist, als **Versicherungsmakler** gewählt: Nach dem Abgleich steht er auch in myLife, der Verweis führt dorthin
- [ ] Beim Anlegen einer Versicherung im Feld **Versicherer** tippen: Versicherungen stehen oben; „‚…‘ als Firma anlegen“ legt die Firma an und verknüpft sie
- [ ] Unter **Versicherungsmakler** einen Kontakt oder eine Firma wählen; das Datenblatt der Firma zeigt **Verwendet in**
- [ ] Eine Firma umbenennen: Der neue Name steht in den Einträgen, die Änderungen zeigen ihn; eine Firma lässt sich nicht privat stellen
- [ ] Im Bereich **Versicherungen** stehen **Art** und **Versicherer** als eigene Spalten; beim Anlegen ist die Auswahl **Art** alphabetisch, **Sonstige** am Ende
- [ ] Im Bereich **Verträge & Abos** fehlt der beendete Vertrag in der Liste; **Beendete einblenden (1)** zeigt ihn, **Beendete ausblenden** nimmt ihn wieder heraus
- [ ] Dokument löschen, über **Papierkorb** der Liste **Wiederherstellen**
- [ ] **Steuern**: Ein archiviertes Dokument des Jahres steht weiter unter **Alle** und im ZIP

## 38. Dateinamen und schon vorhandene Dokumente (299, 300, als A und B)

- [ ] **Einstellungen → Dateinamen**: Das Beispiel ändert sich beim Tippen, ein falscher Platzhalter wird gemeldet
- [ ] Ein Dokument an einem Eintrag herunterladen: Der Name lautet „Eintrag - Titel - Datum“
- [ ] Titel ändern: Der Name in der Liste ändert sich mit; unter **Bearbeiten** steht der Name beim Hochladen
- [ ] Im Desktop-Client auschecken und in Word bearbeiten: Das Fenster zeigt den neuen Namen, Speichern ändert den Entwurf
- [ ] Dieselbe Datei noch einmal hochladen: myDocs fragt nach; mit gleichem Namen und anderem Inhalt gibt es **Als neue Version ablegen**
- [ ] Dieselbe Datei über den Scan-Ordner: Im Posteingang steht **Schon vorhanden** mit Link

## 39. Freigabe, Stempel und Editor (310–313, als B)

Voraussetzung: App und Worker sind auf demselben Stand; der Stempel braucht den neuen Worker.

- [ ] Nach dem Update sind alle vorhandenen Markdown-, Text- und Office-Dokumente **Freigegeben**, Scans und PDFs haben keinen Status
- [ ] Eine Word-Datei hochladen: Status **Entwurf**, die Vorschau zeigt auf jeder Seite schräg „ENTWURF“; der Download der Word-Datei selbst hat keinen Stempel
- [ ] **Freigeben** mit Änderungsnotiz: Status **Freigegeben**, Vorschau ohne Stempel, **In Word bearbeiten** fehlt
- [ ] **Neue Fassung**: Version 2 als Entwurf mit Stempel; **Historie** zeigt beide Fassungen mit Person, Datum und Notiz
- [ ] **Entwurf verwerfen** → wieder Version 1, freigegeben; **Freigabe zurücknehmen** → Version 1 ist wieder Entwurf
- [ ] Mehrere Entwürfe **Auswählen** und zusammen **Freigeben**
- [ ] Im Kapitel-Editor reichen Gliederung und Text bis zum unteren Fensterrand; ein langer Text scrollt, die Gliederung bleibt stehen
- [ ] In der Gliederung stehen Unterkapitel eingerückt; **Auswählen** → mehrere ankreuzen → **Löschen** entfernt sie auf einmal, die Nummern stimmen danach
- [ ] **?** in der Werkzeugleiste öffnet rechts die Markdown-Übersicht, daneben lässt sich weiterschreiben
- [ ] Etwas tippen, ohne **Speichern** schließen: Das Dokument ist unverändert, beim nächsten Öffnen bietet myDocs den Text an
- [ ] Für myLife markiertes Dokument mit neuer Fassung als Entwurf: Der Abgleich überträgt weiter die freigegebene

## Ergebnis

- [ ] Alle Punkte erledigt oder die Abweichungen notiert und an Claude weitergegeben
