namespace MyDocs.UI.Help;

/// <summary>Die Hilfe zu jedem Fenster auf Deutsch (293): Seiten, Reiter der Einstellungen und Dialoge.</summary>
public static partial class HelpContent
{
    private static HelpWindow[] GermanWindows() =>
    [
        new("uebersicht", "Übersicht",
            "Deine Startseite: was ansteht und in welchem Zustand der Bestand ist.",
            [
                ("Meine / Haushalt", "Zeigt nur, wofür du zuständig bist, oder alles, was du im Haushalt sehen darfst."),
                ("Überfällig und diese Woche", "Offene Vorgänge, nach Fälligkeit. Ein Klick öffnet den Vorgang."),
                ("Fristen in den nächsten 90 Tagen", "Ablaufdaten und Kündigungstermine, die näher rücken."),
                ("Regelmäßige Zahlungen", "Summe je Monat. Der Schalter blendet die Preisänderung zum Vorjahr ein, **Alle Zahlungen** öffnet die Einzelheiten."),
                ("Posteingang", "Wie viele Dokumente noch auf eine Zuordnung warten."),
                ("Zustand des Bestands", "Einträge mit fehlenden Angaben, lange nicht geprüfte und solche, die auf den Abgleich mit myLife warten."),
            ]),

        new("suche", "Suche",
            "Durchsucht Einträge und Dokumente, auch den erkannten Text von Scans.",
            [
                ("Suchfeld", "Findet auch Teile von Nummern und Wörter mit Tippfehlern. Dasselbe Feld steht oben in der Kopfleiste."),
                ("Bereich, Dokumentart, Steuerjahr, Steuerkategorie", "Grenzen die Treffer ein und lassen sich kombinieren."),
                ("Herunterladen", "Holt das gefundene Dokument als Originaldatei."),
                ("Auswählen", "Blendet Kästchen ein, um mehrere Treffer gemeinsam zu bearbeiten."),
            ]),

        new("vorgaenge", "Vorgänge",
            "Alles, was zu tun ist: Prüfungen, Fristen und Aufgaben, aus Regeln oder von Hand angelegt.",
            [
                ("Neu", "Legt einen eigenen Vorgang an, mit Fälligkeit und zuständiger Person."),
                ("Meine / Haushalt", "Nur deine Vorgänge oder alle, die du sehen darfst."),
                ("Zeile anklicken", "Öffnet den Vorgang zum Bearbeiten, Erledigen oder Zurückstellen. Verweise in der Zeile führen zur Seite oder Datei, um die es geht."),
                ("Auswählen", "Mehrere Vorgänge ankreuzen und gemeinsam ändern oder verwerfen."),
                ("Geplante Wiedervorlagen", "Wiedervorlagen an Dateien, die erst später fällig werden."),
            ]),

        new("zahlungen", "Zahlungen",
            "Alle laufenden Zahlungen aus Versicherungen, Verträgen, Krediten und Karten, umgerechnet auf Monat und Jahr.",
            [
                ("Meine / Haushalt", "Nur Einträge, für die du zuständig bist, oder alle sichtbaren."),
                ("Gruppieren nach", "Fasst nach Bereich, Konto oder Zuständigkeit zusammen, jeweils mit Summe."),
                ("Nur gekündigte", "Zeigt, was gekündigt ist und wie viel dadurch je Monat wegfällt. Mit dem Datum daneben grenzt du den Zeitraum ein."),
                ("Auswählen", "Mehrere Einträge gemeinsam bearbeiten."),
            ]),

        new("steuern", "Steuern",
            "Sammelt je Jahr alle Dokumente, die steuerlich relevant sind.",
            [
                ("Steuerjahr", "Wechselt das Jahr."),
                ("Herunterladen", "Holt ein einzelnes Dokument als Originaldatei."),
                ("Als ZIP herunterladen", "Alle Dokumente des Jahres in einer Datei, etwa für die Steuerberatung."),
                ("Vorschläge", "Dokumente, die nach Art und Text steuerlich aussehen. **Übernehmen** markiert sie, **Nicht steuerlich** blendet den Vorschlag aus."),
                ("Einträge des Jahres", "Einträge, die zu diesem Steuerjahr gehören."),
            ]),

        new("in-bearbeitung", "In Bearbeitung",
            "Dateien, die du im Desktop-Client gerade bearbeitest. Andere können sie so lange nicht ändern.",
            [
                ("Öffnen", "Öffnet die Datei wieder im passenden Programm. Jede Speicherung landet im Entwurf."),
                ("Fertig: einchecken", "Lädt den letzten Stand hoch und gibt die Datei wieder frei."),
                ("Änderungen verwerfen", "Gibt die Datei frei, ohne noch nicht Hochgeladenes zu übernehmen."),
                ("Wartet auf Upload", "Der Server ist gerade nicht erreichbar; der Client lädt später von selbst hoch."),
            ]),

        new("offline", "Offline verfügbar",
            "Einträge, die verschlüsselt auf diesem Rechner liegen und ohne Verbindung lesbar sind.",
            [
                ("Jetzt abgleichen", "Holt den aktuellen Stand vom Server."),
                ("Nicht mehr offline", "Entfernt die Kopie von diesem Rechner; der Eintrag in myDocs bleibt."),
            ]),

        new("posteingang", "Posteingang",
            "Hier wartet alles Neue, bis du es einem Eintrag zuordnest. Links die Liste, rechts Vorschau und Angaben.",
            [
                ("Neu", "Legt ein Dokument aus einer Vorlage an; zuordnen kannst du es später."),
                ("Kamera", "Fotografiert Seiten und macht daraus ein PDF."),
                ("Hochladen", "Lädt eine oder mehrere Dateien hoch. Mit **In den Posteingang des Haushalts** sehen sie alle Mitglieder, sonst nur du."),
                ("Herunterladen", "Holt die Originaldatei, auch wenn es keine Vorschau gibt."),
                ("Bezeichnung, Dokumentart, Datum", "Was beim Dokument stehen soll. Erkannte Daten aus dem Text übernimmst du mit einem Klick."),
                ("Einträge", "Wozu das Dokument gehört, einer oder mehrere. Passende Vorschläge stehen darunter."),
                ("Vorgang dazu anlegen", "Legt beim Zuordnen gleich eine Aufgabe an, etwa Rechnung bezahlen."),
                ("Wiedervorlage", "Erinnert dich an das Dokument, solange es hier liegt. Beim Zuordnen entfällt sie."),
                ("Zuordnen", "Legt das Dokument an den gewählten Einträgen ab; es verlässt den Posteingang."),
                ("An den Haushalt geben / Selbst übernehmen", "Macht ein privates Dokument für alle Mitglieder sichtbar oder holt ein gemeinsames zu dir."),
                ("Verwerfen", "Legt das Dokument 30 Tage in den Papierkorb, danach wird es gelöscht."),
                ("Automatisch zugeordnet", "Was Posteingangsregeln in den letzten 30 Tagen ohne Rückfrage abgelegt haben, mit dem Weg zurück."),
            ]),

        new("kamera", "Mit der Kamera erfassen",
            "Macht aus fotografierten Seiten ein einziges PDF im Posteingang.",
            [
                ("Seite fotografieren / Fotos wählen", "Nimmt eine Seite auf oder holt vorhandene Bilder."),
                ("Nach vorn, Nach hinten", "Ändert die Reihenfolge der Seiten."),
                ("Drehen und Zuschneiden", "Richtet die Seite aus und entfernt den Rand."),
                ("Seiten als PDF in den Posteingang", "Fasst alle Seiten zusammen und legt sie ab."),
            ]),

        new("bereich", "Bereich",
            "Die Einträge dieses Bereichs. Ein Klick auf eine Zeile öffnet den Eintrag mit Angaben, Dokumenten und Vorgängen.",
            [
                ("Neu", "Legt einen Eintrag an. Gibt es mehrere Arten, wählst du sie zuerst."),
                ("Aktuell, Archiv, Papierkorb", "Wechselt zwischen laufenden, abgeschlossenen und gelöschten Einträgen."),
                ("Filtern", "Zeigt nur Zeilen, in denen der Text vorkommt."),
                ("Spaltenkopf", "Ein Klick sortiert nach dieser Spalte, ein zweiter kehrt die Reihenfolge um."),
                ("Auswählen", "Blendet Kästchen ein. Angekreuzte Einträge lassen sich gemeinsam bearbeiten oder löschen."),
                ("Zeilen je Seite", "Diese Liste merkt sich deine Wahl. Die Vorgabe für alle Listen steht unter **Konto → Details**."),
            ]),

        new("bereich-vertraege", "Verträge & Abos",
            "Laufende Verträge mit nächster Abbuchung und letztem Kündigungstag.",
            [
                ("Neu", "Legt einen Eintrag an. Gibt es mehrere Arten, wählst du sie zuerst."),
                ("Importieren", "Übernimmt viele Verträge auf einmal aus einer CSV-Datei."),
                ("Liste / Monate", "Wechselt von der Liste zur Übersicht, was in welchem Monat abgebucht wird."),
                ("Kündbar bis", "Letzter Tag, an dem die Kündigung eingehen muss. Fehlen Angaben, steht **angenommen** dabei."),
                ("Aktuell, Archiv, Papierkorb", "Laufende, gekündigte und ruhende Verträge stehen unter Aktuell, beendete im Archiv, gelöschte im Papierkorb."),
                ("Filtern", "Zeigt nur Zeilen, in denen der Text vorkommt."),
                ("Spaltenkopf", "Ein Klick sortiert nach dieser Spalte, ein zweiter kehrt die Reihenfolge um."),
                ("Auswählen", "Blendet Kästchen ein. Angekreuzte Einträge lassen sich gemeinsam bearbeiten oder löschen."),
                ("Zeilen je Seite", "Diese Liste merkt sich deine Wahl. Die Vorgabe für alle Listen steht unter **Konto → Details**."),
            ]),

        new("bereich-kontakte", "Kontakte & Firmen",
            "Personen, die ihr braucht, und Firmen wie Versicherer, Banken und Anbieter. Andere Einträge wählen sie aus dieser Liste.",
            [
                ("Kontakt", "Eine Person, etwa aus der Steuerberatung oder vom Maklerbüro. Im Feld **Firma** wählst du, wo sie arbeitet."),
                ("Firma", "Gehört immer dem Haushalt. Benennst du sie um, ändert sich ihr Name in allen verknüpften Einträgen."),
                ("Verknüpfungen", "Steht am geöffneten Eintrag und zeigt, wo Kontakt oder Firma vorkommt."),
                ("Neu", "Legt einen Eintrag an. Gibt es mehrere Arten, wählst du sie zuerst."),
                ("Aktuell, Archiv, Papierkorb", "Wechselt zwischen laufenden, abgeschlossenen und gelöschten Einträgen."),
                ("Filtern", "Zeigt nur Zeilen, in denen der Text vorkommt."),
                ("Spaltenkopf", "Ein Klick sortiert nach dieser Spalte, ein zweiter kehrt die Reihenfolge um."),
                ("Auswählen", "Blendet Kästchen ein. Angekreuzte Einträge lassen sich gemeinsam bearbeiten oder löschen."),
                ("Zeilen je Seite", "Diese Liste merkt sich deine Wahl. Die Vorgabe für alle Listen steht unter **Konto → Details**."),
            ]),

        new("import", "Verträge importieren",
            "Übernimmt Verträge aus einer CSV-Datei mit der Spalte Name, höchstens 2 MB.",
            [
                ("CSV-Datei wählen", "Datei in die Fläche ziehen oder anklicken."),
                ("Für alle Verträge", "Angaben, die in der Datei fehlen: wem die Verträge gehören, wer zuständig ist und ob an die Kündigung erinnert wird."),
                ("Kategorie und Zahlungskonto", "Ordnet den Werten der Datei eine Vertragsart und ein Konto in myDocs zu."),
                ("Weiter zur Kontrolle", "Zeigt alle Zeilen. Nur angekreuzte werden importiert; mit dem Stift änderst du einzelne."),
            ]),

        new("eintrag", "Eintrag",
            "Alles zu diesem Eintrag an einem Ort: Angaben, Dokumente, Vorgänge, Kommentare und Änderungen.",
            [
                ("Bearbeiten", "Öffnet das Formular mit allen Feldern."),
                ("Zustand ändern", "Etwa gekündigt, abgelaufen oder ersetzt. myDocs legt passende Folgevorgänge an."),
                ("Prüfung", "Wann der Eintrag zuletzt geprüft wurde und wann wieder. **Jetzt prüfen** legt den Vorgang sofort an."),
                ("Verknüpfungen", "Alle Einträge, die auf diesen verweisen, nach Art geordnet. **Neu** legt einen weiteren an, in dem dieser schon eingetragen ist."),
                ("Dokumente: Neu / Hochladen", "Legt ein Dokument aus einer Vorlage an oder lädt Dateien hoch."),
                ("Dokumente: Pfeil nach oben", "Ersetzt einen Entwurf durch eine Datei. Bei freigegebenen Dokumenten, Scans und PDFs kommt eine neue Fassung dazu."),
                ("Dokumente: Status", "**Entwurf** lässt sich bearbeiten, **Freigegeben** nur lesen. Freigeben, Freigabe zurücknehmen, neue Fassung und Entwurf verwerfen stehen im Menü an der Zeile."),
                ("Dokumente: Herunterladen", "Holt die Originaldatei. Im Desktop-Client landet sie im Ordner „Downloads“."),
                ("Dokumente: Menü an der Zeile", "Wiedervorlage setzen, Einträge zuordnen, verschieben, archivieren, nach myLife übernehmen und die **Historie** aller Fassungen."),
                ("Vorgänge: Neu", "Legt einen Vorgang an, der zu diesem Eintrag gehört."),
                ("Freigaben", "Nur bei privaten Einträgen: wer ihn lesen oder bearbeiten darf."),
                ("In myLife führen", "Ob der Eintrag beim Abgleich nach myLife übernommen wird."),
                ("Änderungen", "Wer wann was geändert hat."),
                ("Löschen", "Legt den Eintrag 30 Tage in den Papierkorb."),
            ]),

        new("eintrag-bearbeiten", "Eintrag bearbeiten",
            "Das Formular mit den Feldern dieser Art. Gespeichert wird erst mit **Speichern**.",
            [
                ("Titel", "Unter diesem Namen steht der Eintrag in allen Listen."),
                ("Gehört", "Dem Haushalt: alle sehen den Eintrag. Einer Person: nur sie und wem sie ihn freigibt."),
                ("Zuständig", "Wer sich kümmert und die Vorgänge dazu bekommt."),
                ("Firma oder Ablageort", "Aus der Liste wählen. Steht die Firma noch nicht darin, legst du sie direkt beim Tippen an."),
                ("Prüfen alle … Monate", "Leer gilt die Regel der Art, 0 schaltet die regelmäßige Prüfung ab."),
                ("An Kündigung erinnern", "Legt rechtzeitig vor dem letzten Kündigungstag einen Vorgang an."),
            ]),

        new("vorlagen", "Vorlagen",
            "Vorlagen, aus denen neue Dokumente entstehen: Dateien, Kapiteldokumente und Layouts für PDFs.",
            [
                ("Vorlage hochladen", "Nimmt eine eigene Datei als Vorlage auf, auf Wunsch nur für dich."),
                ("Name und Angaben bearbeiten", "Name, Beschreibung und die Dokumentart, die neue Dokumente bekommen."),
                ("Inhalt bearbeiten", "Öffnet Kapitel- und Textvorlagen im Editor, Office-Dateien im passenden Programm."),
                ("Ausblenden", "Nimmt die Vorlage aus der Auswahl, ohne sie zu löschen."),
                ("Auf mitgelieferten Stand zurücksetzen", "Übernimmt die Fassung, die myDocs mitliefert."),
                ("Probe-PDF ansehen", "Zeigt, wie ein Layout gedruckt aussieht."),
            ]),

        new("vorlage-bearbeiten", "Vorlage bearbeiten",
            "Ändert den Inhalt einer Vorlage. Vorhandene Dokumente bleiben unverändert.",
            [
                ("Speichern", "Legt eine neue Version der Vorlage an."),
                ("Platzhalter", "Stellen wie `{{Eintrag.policyNumber}}` füllt myDocs beim Anlegen eines Dokuments aus."),
            ]),

        new("kapiteleditor", "Kapiteldokument",
            "Schreibt ein Dokument in Kapiteln. **Speichern** überschreibt den Entwurf. Ein freigegebenes Dokument lässt sich hier nur lesen.",
            [
                ("Gliederung", "Kapitel anlegen, verschieben, einrücken und löschen."),
                ("Werkzeugleiste", "Formatierung, Tabellen, Bilder, Fußnoten, Verweise und Platzhalter. Das **?** zeigt alles, was Markdown kann, mit Schreibweise und Ergebnis."),
                ("Vorschau (PDF)", "Zeigt den Stand im Editor als PDF mit dem Stempel „ENTWURF“."),
                ("PDF-Einstellungen", "Layout und bei Briefen Absender, Empfänger und Betreff."),
                ("Speichern", "Übernimmt deine Änderungen in den Entwurf. Ungespeichertes sichert myDocs im Hintergrund und bietet es beim nächsten Öffnen an."),
                ("Freigeben", "Speichert und macht die Fassung fest; der Stempel im PDF entfällt. Die Notiz dazu steht im Änderungsverzeichnis des PDF."),
                ("Neue Fassung", "Nur bei freigegebenen Dokumenten: legt den nächsten Entwurf an."),
                ("Ungespeicherte Änderungen verwerfen", "Kehrt zum gespeicherten Stand zurück."),
            ]),

        new("texteditor", "Textdatei",
            "Bearbeitet eine Textdatei direkt im Browser.",
            [
                ("Herunterladen", "Holt die zuletzt gespeicherte Fassung der Datei."),
                ("Speichern", "Überschreibt den Entwurf. Ungespeichertes sichert myDocs im Hintergrund und bietet es beim nächsten Öffnen an."),
                ("Freigeben", "Speichert und macht die Fassung fest. Danach geht es nur mit **Neue Fassung** weiter."),
            ]),

        new("haushalt", "Haushalt",
            "Alle Personen im Haushalt, auch ohne eigenes Konto, etwa Kinder.",
            [
                ("Neu", "Fügt eine Person ohne Konto hinzu. Konten legt der Administrator an."),
                ("Stift", "Ändert Name, Geburtsdatum, Anschrift und Notiz. Die Anschrift dient als Absender in Briefen."),
                ("Papierkorb-Symbol", "Entfernt die Person. Personen mit Konto kann nur ein Administrator entfernen."),
            ]),

        new("aufraeumen", "Aufräumen",
            "Dokumente, deren Aufbewahrungsfrist abgelaufen ist. myDocs löscht nie von selbst.",
            [
                ("Herunterladen", "Holt das Dokument, bevor du entscheidest."),
                ("1 Jahr länger", "Verschiebt die Entscheidung um ein Jahr."),
                ("Dauerhaft behalten", "Das Dokument erscheint hier nicht mehr."),
                ("In den Papierkorb", "Legt das Dokument mit allen Versionen 30 Tage in den Papierkorb, auch bei anderen Einträgen."),
                ("Auswählen", "Mehrere Dokumente auf einmal entscheiden."),
            ]),

        new("einstellungen", "Einstellungen",
            "Protokoll und Papierkorb für alle; Administratoren richten hier außerdem die ganze Instanz ein. Die Hilfe folgt dem gewählten Reiter.",
            [
                ("Reiter", "Jeder Reiter hat eigene Einstellungen und seinen eigenen Knopf zum Speichern."),
            ]),

        new("einstellungen-allgemein", "Allgemein",
            "Grundlegende Angaben zur Instanz.",
            [
                ("Adresse von myDocs", "Wird für Links in Mails und Push-Nachrichten gebraucht."),
                ("Größte Datei (MB)", "Größere Dateien lehnt myDocs beim Hochladen ab."),
                ("Alte Versionen ausdünnen", "Löscht nach den eingestellten Fristen Zwischenstände. Erste und aktuelle Version, freigegebene Fassungen und Versionen mit Änderungsnotiz bleiben immer."),
                ("Vorschau", "Zeigt vorher, wie viele Versionen wegfielen."),
            ]),

        new("einstellungen-dateinamen", "Dateinamen",
            "Legt fest, wie myDocs Dateien benennt.",
            [
                ("Name beim Herunterladen", "Gilt auch beim Öffnen und Bearbeiten, im Steuer-ZIP und in myLife. Vorgabe: Objekt, Titel, Datum."),
                ("Interner Name", "Steht in den Listen. Objekt, Objektart und Bereich gehen hier nicht."),
                ("Beispiel", "Zeigt sofort, wie ein Name mit diesem Format aussieht."),
                ("Platzhalter, Formatierungen", "Alles, was im Format stehen darf, jeweils mit Beispiel."),
                ("Vorgabe wiederherstellen", "Setzt beide Formate zurück; gilt erst nach dem Speichern."),
                ("Speichern", "Benennt bei geändertem internen Namen alle vorhandenen Dokumente um."),
            ]),

        new("einstellungen-mail", "E-Mail",
            "Das Postfach, über das myDocs Mails verschickt.",
            [
                ("SMTP-Server, Port, Verschlüsselung", "Zugangsdaten deines Mailanbieters."),
                ("Passwort", "Bleibt das Feld leer, gilt das gespeicherte weiter."),
                ("Speichern und Testmail an mich", "Speichert und prüft sofort, ob der Versand klappt."),
            ]),

        new("einstellungen-mail-eingang", "Mail-Eingang",
            "Ein eigenes Postfach, an das Mitglieder Rechnungen und Briefe weiterleiten.",
            [
                ("IMAP-Server, Benutzername, Ordner", "Woher myDocs die Mails abholt."),
                ("Prüfender Mailserver", "Sagt myDocs, wessen Absenderprüfung es vertraut. Leer gilt der oberste Eintrag der Mail."),
                ("Speichern und Postfach testen", "Speichert und zeigt, wie viele Mails warten."),
            ]),

        new("einstellungen-posteingangsregeln", "Posteingangsregeln",
            "Regeln bearbeiten neue Dokumente von selbst, beim Eingang und noch einmal nach der Texterkennung.",
            [
                ("Neu", "Legt eine Regel an: Bedingungen unter **Wenn**, Wirkung unter **Dann**."),
                ("Reihenfolge", "Regeln gelten von oben nach unten; mit den Pfeilen verschiebst du sie."),
                ("Aktivieren / Deaktivieren", "Schaltet eine Regel ab, ohne sie zu löschen."),
                ("Jetzt auf den Posteingang anwenden", "Wendet alle Regeln auf deinen Posteingang und den des Haushalts an."),
            ]),

        new("einstellungen-ntfy", "ntfy",
            "Push-Nachrichten aufs Handy über einen ntfy-Server, freiwillig.",
            [
                ("ntfy-Server und Zugangstoken", "Adresse und, falls nötig, Zugang des Servers. Ihr Thema wählt jede Person selbst."),
                ("Speichern und testen", "Schickt eine Nachricht an das Testthema."),
            ]),

        new("einstellungen-verarbeitung", "Verarbeitung",
            "Zustand des Workers, der Text erkennt und Vorschauen erzeugt.",
            [
                ("Worker und Scan-Ordner", "Ob beide bereit sind."),
                ("Warten, fertig, fehlgeschlagen", "Wie viele Dateien in welchem Schritt sind."),
                ("Fehlgeschlagene erneut verarbeiten", "Versucht es noch einmal, etwa nach einem Ausfall."),
            ]),

        new("einstellungen-formate", "Formate",
            "Welche Formate beim Anlegen eines neuen Dokuments zur Wahl stehen.",
            [
                ("Schalter", "Blendet ein Format in der Auswahl ein oder aus."),
                ("Format hinzufügen", "Nimmt ein eigenes Format mit Endung und Name auf; bearbeitet wird es im Desktop-Client."),
            ]),

        new("einstellungen-dokumentarten", "Dokumentarten",
            "Namen, Aufbewahrungsfristen und Auswahl der Dokumentarten für alle im Haushalt.",
            [
                ("Neu", "Legt eine eigene Dokumentart an."),
                ("Zeile anklicken", "Ändert Name und Aufbewahrungsfrist."),
                ("Deaktivieren", "Nimmt die Art aus den Auswahllisten; vorhandene Dokumente behalten sie."),
                ("Zurücksetzen", "Stellt bei eingebauten Arten Name und Frist wieder her."),
            ]),

        new("einstellungen-pdf", "PDF",
            "Grundeinstellungen für PDFs aus Kapiteldokumenten.",
            [
                ("Standard-Layoutvorlage", "Gilt, wenn Vorlage oder Dokument kein eigenes Layout nennen."),
                ("Weitere Angaben", "Vorlagen und einzelne Dokumente können sie überschreiben."),
            ]),

        new("einstellungen-sicherung", "Sicherung",
            "myDocs sichert täglich Datenbank, Dateien und Schlüssel, verschlüsselt.",
            [
                ("Uhrzeit", "Wann die tägliche Sicherung läuft."),
                ("Tage, Wochen, Monate aufbewahren", "Wie viele ältere Sicherungen bleiben."),
                ("Dokumente mitsichern", "Ohne diesen Schalter enthält die Sicherung die Dateien nicht."),
                ("Jetzt sichern", "Erstellt sofort eine Sicherung, etwa vor einem Update."),
                ("Hauptschlüssel anzeigen", "Zeigt nach Eingabe eines Codes 24 Wörter zum Ausdrucken. Ohne sie oder den Schlüssel auf dem Server sind die Dateien nicht lesbar."),
            ]),

        new("einstellungen-benutzer", "Benutzer",
            "Die Konten im Haushalt.",
            [
                ("Neu", "Legt ein Konto an und erzeugt einen Aktivierungslink zum Weitergeben."),
                ("Menü: Bearbeiten", "Ändert Name, Rolle im Haushalt und Administratorrechte."),
                ("Menü: Sperren", "Verhindert die Anmeldung; Einträge bleiben erhalten."),
                ("Menü: Zugang zurücksetzen", "Für vergessene Passwörter: erzeugt einen neuen Aktivierungslink."),
            ]),

        new("einstellungen-protokoll", "Protokoll",
            "Was du getan hast und was andere mit deinen privaten Einträgen getan haben.",
            [
                ("Filtern", "Zeigt nur Zeilen, in denen der Text vorkommt."),
                ("Spaltenkopf", "Sortiert nach Zeitpunkt oder Person."),
                ("Verweis in der Zeile", "Öffnet den betroffenen Eintrag."),
            ]),

        new("einstellungen-papierkorb", "Papierkorb",
            "Gelöschte Einträge und Dokumente, 30 Tage lang.",
            [
                ("Wiederherstellen", "Holt den Eintrag oder das Dokument an seinen alten Platz zurück."),
                ("Auswählen", "Mehrere auf einmal zurückholen."),
            ]),

        new("einstellungen-gesamtes-protokoll", "Gesamtes Protokoll",
            "Alle protokollierten Handlungen der Instanz, nur für Administratoren.",
            [
                ("Filtern", "Sucht nach Person, Handlung oder Eintrag."),
                ("IP", "Adresse, von der die Handlung kam."),
            ]),

        new("benachrichtigungen", "Benachrichtigungen",
            "Wann und wie myDocs dich an fällige Vorgänge erinnert.",
            [
                ("Tägliche Zusammenfassung", "Eine Mail am Tag mit dem, was überfällig ist oder ansteht. Uhrzeit und Sprache wählst du darunter."),
                ("Thema", "Dein Thema für Push-Nachrichten. Wer den Namen kennt, kann mitlesen; **Zufällig** schlägt einen sicheren vor."),
                ("Mail-Eingang", "Die Adresse, an die du Rechnungen weiterleitest, und deine erlaubten Absenderadressen."),
                ("Speichern und testen", "Speichert und schickt dir eine Testnachricht."),
            ]),

        new("kalender", "Kalender-Abo",
            "Zeigt Vertragstermine und Wiedervorlagen in deiner Kalender-App.",
            [
                ("Kalender-Abo einschalten", "Erzeugt eine geheime Adresse. Sie erscheint nur einmal; füge sie in der Kalender-App als Abo hinzu."),
                ("Auswahl der Termine", "Kündigungstage, Vertragsenden, Abbuchungen und Wiedervorlagen einzeln ein- oder ausschalten."),
                ("Neue Adresse", "Macht die alte ungültig, etwa wenn sie jemand anderes kennt."),
                ("Abschalten", "Beendet das Abo."),
            ]),

        new("sicherheit", "Sicherheit",
            "Passwort, Passkeys und Wiederherstellungscodes deines Kontos.",
            [
                ("Passwort ändern", "Andere Browser und Desktop-Clients werden dabei abgemeldet."),
                ("Passkey hinzufügen", "Danach genügen nach dem Passwort Fingerabdruck, Gesicht oder PIN statt des Codes aus der App."),
                ("Zuletzt verwendet", "Zeigt, welcher Passkey noch im Einsatz ist. Nicht mehr gebrauchte löschst du."),
                ("Wiederherstellungscodes", "Wie viele noch übrig sind. Jeder gilt einmal, wenn die Authenticator-App fehlt."),
            ]),

        new("details", "Details",
            "Dein Name, dein Bild und die Vorgabe für Listen.",
            [
                ("Bild wählen", "Erscheint oben rechts statt des Kontosymbols, JPEG oder PNG."),
                ("Name und Vorname", "Ändern und mit **Speichern** übernehmen. Die E-Mail-Adresse ändert der Administrator."),
                ("Zeilen je Seite", "Wie viele Zeilen Listen zeigen, auch **Alle**. Gilt sofort für alle Listen; was du danach in einer Liste wählst, merkt sich diese Liste."),
            ]),

        new("geraete", "Geräte",
            "Die Desktop-Clients, die mit deinem Konto angemeldet sind.",
            [
                ("Widerrufen", "Das Gerät verliert sofort den Zugriff, etwa nach einem Verlust."),
                ("Zuletzt aktiv", "Hilft, alte Geräte zu erkennen."),
                ("Desktop-Client herunterladen", "Pakete für Windows, macOS und Linux, mit Hinweisen zum ersten Start."),
            ]),

        new("mylife", "myLife",
            "Verbindet myDocs mit myLife. Übernommen wird erst, wenn du es in myLife bestätigst.",
            [
                ("Mit myLife verbinden", "Erzeugt ein Token, das nur lesen darf, und öffnet myLife."),
                ("Neues Token", "Ersetzt das alte, das danach nicht mehr gilt."),
                ("Was an myLife geht", "Alle Einträge, die beim nächsten Abgleich mitgehen. Am Eintrag schaltest du **In myLife führen** aus."),
                ("Verbindung trennen", "myLife bekommt nichts Neues mehr; Übernommenes bleibt dort."),
            ]),

        new("geraet-anmelden", "Gerät anmelden",
            "Ein Desktop-Client möchte sich mit deinem Konto anmelden.",
            [
                ("Erlauben", "Nur wählen, wenn du den Client gerade selbst gestartet hast."),
                ("Ablehnen", "Das Gerät bekommt keinen Zugriff."),
            ]),

        new("anleitungen", "Anleitungen",
            "Alle Anleitungen auf einer Seite, nach Themen gegliedert.",
            [
                ("Anleitungen durchsuchen", "Zeigt nur Anleitungen, in denen alle Wörter vorkommen."),
                ("Rechts im Fenster öffnen", "Holt die Anleitung ins Hilfefenster, damit sie beim Arbeiten stehen bleibt."),
            ]),

        new("dialog-preis", "Preis",
            "Trägt einen geänderten Betrag ein.",
            [
                ("Neuer Preis", "Gilt ab dem Datum; der bisherige bleibt im Verlauf."),
                ("Nur korrigieren", "Berichtigt einen Tippfehler, ohne einen Verlauf anzulegen."),
            ]),

        new("dialog-dokumentart", "Dokumentart",
            "Name und Aufbewahrungsfrist einer Dokumentart.",
            [
                ("Name", "Bei eingebauten Arten leer lassen, dann gilt der übersetzte Name."),
                ("Aufbewahrung", "In Jahren; 0 heißt bis zum Ende des Eintrags. Danach erscheint das Dokument unter **Aufräumen**."),
                ("Aktiv", "Ob die Art in Auswahllisten angeboten wird."),
            ]),

        new("dialog-zuordnen", "Einträge des Dokuments",
            "Legt fest, zu welchen Einträgen ein Dokument gehört. Gespeichert ist es nur einmal.",
            [
                ("Eintrag hinzufügen", "Sucht und ergänzt weitere Einträge."),
                ("Verschieben: Von / Nach", "Nimmt das Dokument von einem Eintrag und legt es zu einem anderen."),
            ]),

        new("dialog-vorgang", "Vorgang",
            "Ein Vorgang mit Fälligkeit, zuständiger Person und Notiz. Die Knöpfe zum Erledigen und Zurückstellen erscheinen, sobald er angelegt ist.",
            [
                ("Zuständig und Fällig", "Wer den Vorgang bekommt und bis wann. Vor der Fälligkeit erinnert myDocs."),
                ("Wichtig", "Hebt den Vorgang in den Listen hervor."),
                ("Betrifft", "Die Einträge, um die es geht."),
                ("Erledigen", "Schließt den Vorgang ab. Prüfungen und Fristen brauchen ein Ergebnis."),
                ("In Arbeit / Wartet auf Dritte", "Zeigt den anderen, wie weit es ist."),
                ("Zurückstellen", "Verschiebt die Fälligkeit mit Begründung, höchstens 30 Tage."),
                ("Verwerfen", "Beendet den Vorgang ohne Ergebnis."),
            ]),

        new("dialog-pdf", "PDF-Einstellungen",
            "Aussehen des PDF und bei Briefen die Anschriften.",
            [
                ("Layoutvorlage", "Das Design; leer gilt die Standard-Layoutvorlage."),
                ("Absender und Empfänger", "Stehen im Briefkopf, jeweils mit Anschrift."),
                ("Betreff", "Leer wird der Titel verwendet; Platzhalter sind erlaubt."),
            ]),

        new("dialog-zustand", "Zustand ändern",
            "Hält fest, dass sich am Eintrag etwas Grundlegendes geändert hat.",
            [
                ("Neuer Zustand", "Davon hängt ab, welche Vorgänge myDocs anlegt."),
                ("Ersetzt durch", "Verweist auf den Nachfolger, etwa den neuen Vertrag."),
            ]),

        new("dialog-aktivierungslink", "Aktivierungslink",
            "Mit diesem Link richtet die Person Passwort und zweiten Faktor selbst ein.",
            [
                ("Link kopieren", "Gib ihn nur auf sicherem Weg weiter: Wer ihn hat, kann das Konto aktivieren."),
            ]),

        new("dialog-dokument", "Angaben des Dokuments",
            "Ändert die Angaben, nicht den Inhalt der Datei.",
            [
                ("Bezeichnung und Dokumentart", "Die Art bestimmt auch, wie lange das Dokument aufbewahrt werden soll."),
                ("Steuerlich relevant", "Nimmt das Dokument unter **Steuern** auf, mit Jahr und Kategorie."),
                ("Notiz", "Freier Text, den auch die Suche findet."),
            ]),

        new("dialog-person", "Person",
            "Angaben zu einer Person im Haushalt.",
            [
                ("Anschrift", "Mehrzeilig; steht als Absender in Briefen."),
                ("Name", "Hat die Person ein Konto, ändert sich ihr Name auch dort."),
            ]),

        new("dialog-wiedervorlage", "Wiedervorlage",
            "Legt eine Datei an einem bestimmten Tag wieder vor. Daraus wird dann ein Vorgang.",
            [
                ("Datum und Intervall", "Einmalig oder wiederkehrend alle paar Monate."),
                ("Zuständig und Hinweis", "Wer den Vorgang bekommt und was zu tun ist."),
                ("Wiedervorlage entfernen", "Löscht sie, die Datei bleibt."),
            ]),

        new("dialog-vorlage", "Angaben der Vorlage",
            "Wie die Vorlage heißt und was sie neuen Dokumenten mitgibt.",
            [
                ("Dokumentart beim Anlegen", "Bekommen neue Dokumente von selbst."),
                ("Für den ganzen Haushalt", "Ausgeschaltet siehst nur du die Vorlage."),
                ("Layoutvorlage", "Design für das PDF."),
            ]),

        new("dialog-regel", "Posteingangsregel",
            "Sagt, welche Dokumente gemeint sind und was mit ihnen geschieht.",
            [
                ("Eingangskanal", "Beschränkt die Regel etwa auf Mail oder Scanner."),
                ("Stichwörter", "Durch Komma getrennt; gesucht wird in Titel, Betreff, Dateinamen und erkanntem Text."),
                ("Titel setzen", "Platzhalter wie {JJJJ} füllt das Eingangsdatum."),
                ("Einträge vorschlagen", "Beim Zuordnen schon ausgewählt."),
                ("Automatisch zuordnen", "Legt passende Dokumente ohne Rückfrage ab. Zu sehen unter **Posteingang → Automatisch zugeordnet**."),
            ]),

        new("dialog-mehrere-eintraege", "Mehrere Einträge bearbeiten",
            "Ändert alle ausgewählten Einträge auf einmal.",
            [
                ("Kästchen vor dem Feld", "Nur angekreuzte Felder ändern sich. Ein angekreuztes, leeres Feld wird geleert."),
            ]),

        new("dialog-mehrere-vorgaenge", "Mehrere Vorgänge bearbeiten",
            "Ändert alle ausgewählten Vorgänge auf einmal.",
            [
                ("Kästchen vor dem Feld", "Nur angekreuzte Felder ändern sich. Ein angekreuztes, leeres Feld wird geleert."),
            ]),

        new("dialog-mehrere-dokumente", "Mehrere Dokumente bearbeiten",
            "Ändert alle ausgewählten Dokumente auf einmal.",
            [
                ("Kästchen vor dem Feld", "Nur angekreuzte Felder ändern sich. Ein angekreuztes, leeres Feld wird geleert."),
                ("Einträgen zuordnen", "Legt alle ausgewählten Dokumente an die gewählten Einträge."),
            ]),

        new("dialog-benutzer", "Benutzer",
            "Angaben und Rechte eines Kontos.",
            [
                ("Rolle im Haushalt", "Mitglieder ändern den gemeinsamen Bestand, Gäste lesen nur."),
                ("Administrator", "Darf Konten anlegen und die Instanz einrichten. Private Einträge anderer sieht er nur über die protokollierte Admin-Einsicht."),
            ]),

        new("dialog-verweis", "Verweis einfügen",
            "Setzt einen Verweis, eine Textmarke oder einen Platzhalter in den Text.",
            [
                ("Suchen", "Findet Kapitel, Abbildungen und Textmarken."),
                ("Nummer und Titel", "Wie der Verweis im Text erscheint."),
                ("Platzhalter", "Im PDF steht dort der Wert, etwa der Titel."),
            ]),

        new("dialog-bild", "Bild einfügen",
            "Fügt ein Bild in das Kapitel ein.",
            [
                ("Bild wählen", "PNG oder JPEG."),
                ("Beschriftung", "Steht unter dem Bild; die Nummer vergibt myDocs."),
            ]),

        new("dialog-neues-dokument", "Neues Dokument",
            "Legt ein Dokument aus einer Vorlage an.",
            [
                ("Vorlage", "Bestimmt Format und Inhalt."),
                ("Brief: Absender und Empfänger", "Absender sind Personen im Haushalt, Empfänger wählst du aus den Kontakten."),
                ("Anlegen", "Erstellt das Dokument mit ausgefüllten Platzhaltern."),
            ]),

        new("dialog-schon-vorhanden", "Schon vorhanden",
            "Die Datei, die du hochlädst, gibt es vermutlich schon.",
            [
                ("Gleicher Inhalt", "Es ist sicher dieselbe Datei."),
                ("Gleicher Dateiname", "Nur der Name stimmt überein, der Inhalt ist anders."),
                ("Als neue Version ablegen", "Legt die Datei als neue Version des gefundenen Dokuments ab."),
                ("Trotzdem hochladen", "Legt ein eigenes Dokument an."),
                ("Nicht hochladen", "Lässt diese Datei weg; weitere gewählte Dateien folgen."),
            ]),

        new("dialog-vorlagenversionen", "Versionen der Vorlage",
            "Alle gespeicherten Stände einer Vorlage.",
            [
                ("Herunterladen", "Holt genau diese Version."),
                ("Wiederherstellen", "Macht eine frühere Version wieder zur aktuellen."),
            ]),

        new("dialog-freigabe", "Freigeben",
            "Macht eine Fassung fest. Danach lässt sie sich nur noch lesen.",
            [
                ("Was hat sich geändert?", "Freiwillige Notiz für die Historie, bei Kapiteldokumenten auch für das Änderungsverzeichnis im PDF."),
                ("Freigeben", "Setzt den Status auf **Freigegeben** und nimmt den Stempel „ENTWURF“ aus dem PDF."),
            ]),

        new("dialog-historie", "Historie",
            "Alle Fassungen eines Dokuments, die neueste oben.",
            [
                ("Status", "Ob die Fassung freigegeben ist, von wem und wann. Scans und PDFs haben keinen Status."),
                ("Ansehen", "Zeigt genau diese Fassung."),
                ("Herunterladen", "Holt genau diese Fassung als Originaldatei."),
            ]),
    ];
}
