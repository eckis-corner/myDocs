using MudBlazor;
using MyDocs.Shared.Household;

namespace MyDocs.UI.Help;

/// <summary>Erste Schritte und Anleitung auf Deutsch.</summary>
public static partial class HelpContent
{
    private static HelpTexts German() => new(GermanTutorial(), GermanGuide());

    private static TutorialChapter[] GermanTutorial() =>
    [
        new(WelcomeChapter, "myDocs in fünf Minuten", Icons.Material.Outlined.RocketLaunch,
            """
            myDocs verwaltet die Unterlagen eures Haushalts: Versicherungen, Konten, Verträge, Abos, Urkunden, Anschaffungen, Technik und Arztrechnungen. Statt in Ordnern liegt alles an **Einträgen** mit ihren Dokumenten, und eine **Wiedervorlage** sorgt dafür, dass nichts liegen bleibt.
            """,
            [
                new("So funktioniert es",
                    """
                    1. Ein Administrator richtet myDocs ein und legt Konten für den Haushalt an.
                    2. Je Bereich legt ihr **Einträge** an, etwa „Privathaftpflicht“ oder „Girokonto“, mit einem Datenblatt aus passenden Feldern.
                    3. Briefe, Rechnungen und Scans kommen in den **Posteingang** und werden dort einem oder mehreren Einträgen zugeordnet. Texte in Scans und Fotos werden erkannt und sind durchsuchbar.
                    4. Aus Prüfregeln, Kündigungsfristen und Ablaufdaten entstehen **Vorgänge**. Jeder Vorgang hat eine zuständige Person; myDocs erinnert per Mail und, wenn nötig, den ganzen Haushalt.
                    5. Was im Ernstfall gebraucht wird, holt sich **myLife** verschlüsselt aus myDocs.
                    """),
                new("Die Seitenleiste",
                    """
                    | Menüeintrag | Wofür |
                    | --- | --- |
                    | Übersicht | Was fällig ist, Fristen, Zahlungen, Posteingang und Zustand des Bestands |
                    | Suche | Volltextsuche über Einträge und Dokumente, auch im Text von Scans |
                    | Vorgänge | Prüfungen, Fristen und Aufgaben |
                    | Zahlungen | Was regelmäßig abgeht, je Monat und je Jahr |
                    | Steuern | Alle steuerlich relevanten Dokumente eines Jahres |
                    | Posteingang | Was hereinkommt und noch zugeordnet werden muss (nur Mitglieder) |
                    | Bereiche | Eure Einträge, von „Über mich“ bis „Ablageorte“ |
                    | Vorlagen | Vorlagen für Briefe, Kapiteldokumente und das PDF-Design (nur Mitglieder) |
                    | Haushalt | Alle Personen des Haushalts |
                    | Aufräumen | Dokumente, deren Aufbewahrungsfrist abgelaufen ist |
                    | Verwaltung | Eine Seite mit Reitern: Protokoll und Papierkorb; für Administratoren auch die Einstellungen von Allgemein bis Sicherung, Benutzer und gesamtes Protokoll |
                    | Erste Schritte, Anleitung | Diese Hilfe |
                    | Konto | Benachrichtigungen, Sicherheit, Details, Geräte, myLife, Abmelden |

                    > Oben rechts stehen die Suche, die Sprache, das Konto-Menü, das Fragezeichen für die Hilfe und der Schalter für hell und dunkel. Im Desktop-Client kommt in der Seitenleiste **In Bearbeitung** dazu.
                    """),
                new("Die Hilfe zur Seite",
                    """
                    Klicke oben in der Leiste auf das **Fragezeichen** oder hier oben auf **Hilfe**. Das Fenster zeigt dann die Abläufe zur Seite, auf der du stehst, und folgt dir auf andere Seiten und in Dialoge, solange es offen ist. Viele Dialoge haben ein eigenes Fragezeichen in der Titelzeile.
                    """, StepCheck.HelpOpened),
                new("Die ganze Anleitung",
                    """
                    Klicke unten in der Seitenleiste auf **Anleitung**. Dort stehen alle Abläufe zum Nachschlagen, mit Suche. Diese Module findest du jederzeit wieder unter **Erste Schritte**.
                    """, StepCheck.PageOpened, "guide"),
            ],
            ["anmelden", "rollen", "uebersicht"]),

        new("einrichten", "Einrichten", Icons.Material.Outlined.Key,
            """
            Wie du zu deinem Konto kommst, hängt davon ab, ob myDocs schon läuft: Die **erste Person** richtet die Instanz mit dem Einrichtungsassistenten ein und wird Administrator. **Alle anderen** bekommen vom Administrator einen **Aktivierungslink**.
            """,
            [
                new("Was du bereithalten solltest",
                    """
                    - etwa fünf Minuten Zeit,
                    - eine **Authenticator-App** auf dem Smartphone, etwa Microsoft Authenticator, Aegis oder 1Password,
                    - einen Drucker oder deinen Passwortmanager für die **10 Wiederherstellungscodes**.
                    """),
                new("Die erste Person (Administrator)",
                    """
                    1. myDocs ist installiert (siehe Anleitung, Teil „Verwaltung“). Beim ersten Aufruf startet die **Einrichtung**.
                    2. Den **Einrichtungscode** aus dem Protokoll des Containers eingeben.
                    3. Name, E-Mail-Adresse und ein Passwort mit mindestens 12 Zeichen wählen.
                    4. Den QR-Code mit der Authenticator-App scannen und den Code eingeben.
                    5. Die **Wiederherstellungscodes** drucken oder im Passwortmanager speichern und **Konto anlegen**.
                    """),
                new("Alle anderen (Aktivierungslink)",
                    """
                    1. Den Link öffnen, den du vom Administrator per Messenger oder Mail bekommen hast.
                    2. Passwort festlegen, Authenticator-App einrichten, Wiederherstellungscodes sichern, fertig.

                    > Der Aktivierungslink gilt einmal und 7 Tage lang. Ist er abgelaufen, bitte den Administrator um einen neuen.
                    """),
            ],
            ["einrichtungsassistent", "konto-aktivieren", "installation"]),

        new("anmelden", "Anmelden und sicher bleiben", Icons.Material.Outlined.Login,
            """
            Zur Anmeldung brauchst du deine **E-Mail-Adresse**, dein **Passwort** und einen **zweiten Faktor**: den Code aus der Authenticator-App oder einen Passkey.
            """,
            [
                new("Im Alltag",
                    """
                    - Nach dem Passwort fragt myDocs nach dem sechsstelligen Code. Hast du einen **Passkey** eingerichtet, genügt stattdessen **Mit Passkey bestätigen**: Fingerabdruck, Gesicht oder PIN des Geräts.
                    - Unter **Konto → Sicherheit** änderst du dein Passwort, richtest Passkeys ein und siehst, wann du einen Passkey zuletzt verwendet hast und wie viele Wiederherstellungscodes noch übrig sind.
                    - Unter **Konto → Details** änderst du Name und Vorname und hinterlegst ein Bild; es steht dann oben rechts statt des Kontosymbols.
                    - Abmelden geht oben rechts im Konto-Menü oder in der Seitenleiste unter **Konto → Abmelden**.
                    """, StepCheck.PageOpened, "account/security"),
                new("Smartphone verloren?",
                    """
                    Auf der Anmeldeseite **Kein Zugriff auf die App? Wiederherstellungscode verwenden** wählen. Jeder der 10 Codes gilt nur einmal. Sind alle verbraucht, setzt der Administrator deinen Zugang zurück, und du bekommst einen neuen Aktivierungslink.

                    > Nach fünf falschen Passwörtern ist das Konto für 15 Minuten gesperrt.
                    """),
            ],
            ["anmelden", "wiederherstellungscode", "passkeys", "profilbild"]),

        new("haushalt", "Haushalt, Rollen und Privates", Icons.Material.Outlined.Diversity3,
            """
            myDocs kennt einen **gemeinsamen Bestand** des Haushalts und **private** Einträge. Wer was darf, regelt die Rolle: **Mitglieder** lesen und ändern den gemeinsamen Bestand, **Gäste** lesen nur.
            """,
            [
                new("Der Haushalt",
                    """
                    Unter **Haushalt** stehen alle Personen: die mit eigenem Konto und die ohne, etwa Kinder als versicherte Personen. Personen kann man an Einträgen auswählen, zum Beispiel als Versicherte oder Kontoinhaber. Die **Anschrift** einer Person dient als Absender in Briefen.
                    """, StepCheck.PageOpened, "household"),
                new("Haushalt oder privat",
                    """
                    | Gehört | Wer sieht es | Wer ändert es |
                    | --- | --- | --- |
                    | Haushalt | alle im Haushalt | alle Mitglieder |
                    | Mir (privat) | nur du und wem du es freigibst | du und wem du „Darf bearbeiten“ gibst |
                    """),
                new("Zuständig",
                    """
                    Jeder Eintrag hat eine zuständige Person. Sie bekommt die Vorgänge dazu, etwa die regelmäßige Prüfung. Zuständig kann nur jemand mit Konto sein.

                    > Unter **Verwaltung → Protokoll** siehst du, was du getan hast und was andere mit deinen privaten Einträgen getan haben, auch jede Einsicht durch den Administrator.
                    """),
            ],
            ["rollen", "personen", "privat-freigeben", "protokoll"]),

        new("erfassen", "Die ersten Einträge", Icons.Material.Outlined.Inventory2,
            """
            Der Bestand ist in **Bereiche** gegliedert, von „Über mich“ über Versicherungen und Verträge bis zu Anschaffungen, Gesundheit und Technik. In jedem Bereich legst du **Einträge** an. Jeder Eintrag hat ein Datenblatt mit passenden Feldern und beliebig viele **Dokumente** mit Versionen.
            """,
            [
                new("Ein Beispiel: die Privathaftpflicht",
                    """
                    1. In der Seitenleiste unter **Bereiche** auf **Versicherungen** klicken.
                    2. **Neu: Versicherung** wählen.
                    3. Titel, Art „Privathaftpflicht“, Versicherer, Policennummer, Beitrag mit Rhythmus, Hauptfälligkeit und Kündigungsfrist eintragen. Pflichtfelder sind markiert.
                    4. Unter **Gehört** wählen, ob der Eintrag dem Haushalt gehört oder privat ist, und unter **Zuständig**, wer sich kümmert.
                    5. **Speichern**. Danach unter **Dokumente** die Police hochladen und als Dokumentart **Police / Versicherungsschein** wählen.

                    Aus Hauptfälligkeit und Kündigungsfrist berechnet myDocs den letzten Kündigungstermin und legt rechtzeitig den Vorgang **Kündigen oder verlängern?** an.
                    """, StepCheck.PageOpened, "object/*"),
                new("Gute Reihenfolge für den Anfang",
                    """
                    - **Ablageorte**: wo die Papiere liegen, etwa „Ordner Versicherungen im Arbeitszimmer“. Jeder Eintrag wählt seinen Ablageort aus dieser Liste.
                    - **Wichtige Kontakte**: Versicherer, Banken, Ärzte, Handwerker. Sie sind die Empfänger in Briefen.
                    - **Bankkonten & Depots**: vor allem das Girokonto, von dem die Beiträge abgehen.
                    - **Versicherungen** und **Verträge & Abos**: alles mit Beitrag und Kündigungsfrist.
                    - **Urkunden & Dokumente**: Ausweise mit Ablaufdatum, Urkunden, Vollmachten.

                    > Neue Versionen ersetzen nichts: Lädst du dieselbe Datei neu hoch, bleiben die alten Versionen erhalten und lassen sich herunterladen.

                    > Gehört ein Dokument zu mehreren Einträgen, etwa die Hausrat-Police zur Versicherung und zur Wohnung, legst du es nur einmal ab und wählst im Menü am Dokument **Einträge zuordnen …**. Was am falschen Eintrag liegt, holst du mit **Verschieben …** an die richtige Stelle.
                    """),
            ],
            ["eintrag-anlegen", "bearbeiten", "dokumente", "dokument-eintraege", "ablageorte", "zustand"]),

        new("posteingang", "Der Posteingang", Icons.Material.Outlined.Inbox,
            """
            Was hereinkommt, landet zuerst im **Posteingang**: hochgeladene Dateien, Fotos mit der Kamera, Scans vom Scanner und weitergeleitete Mails. Dort wartet es, bis du es einem Eintrag zuordnest.
            """,
            [
                new("Vier Wege hinein",
                    """
                    | Weg | So geht's |
                    | --- | --- |
                    | Hochladen | **Posteingang → Hochladen**, mehrere Dateien auf einmal |
                    | Kamera | **Posteingang → Kamera**: Seiten fotografieren, sortieren, drehen, zuschneiden, als ein PDF ablegen |
                    | Scanner | Der Scanner legt in einen Ordner der Synology; myDocs holt die Scans alle 30 Sekunden ab |
                    | Mail | Rechnungen und Briefe an die Adresse des Mail-Eingangs weiterleiten; myDocs holt sie alle 2 Minuten ab |
                    """, StepCheck.PageOpened, "inbox"),
                new("Zuordnen",
                    """
                    1. Ein Dokument links in der Liste anklicken. Rechts erscheinen Vorschau und Angaben.
                    2. Titel, **Dokumentart** und **Datum des Dokuments** prüfen.
                    3. Unter **Einträge** einen oder mehrere Einträge wählen: einen Teil des Namens eintippen und in der Liste ankreuzen, die nach Art gruppiert ist. Erkennt myDocs eine Policennummer oder IBAN aus dem Text, stehen passende Einträge unter **Vorschläge:**; ein Klick übernimmt sie.
                    4. Bei Bedarf **Vorgang dazu anlegen**, etwa „Rechnung bezahlen“ mit Fälligkeit.
                    5. **Zuordnen**. Das Dokument steht jetzt an allen gewählten Einträgen.

                    > Hat der Administrator unter **Verwaltung → Posteingangsregeln** Regeln angelegt, setzen sie Titel und Dokumentart schon beim Eingang, geben Scans aus dem Haushalt an die richtige Person und wählen passende Einträge und die Steuerkategorie vor. Im Titel einer Regel stehen Platzhalter wie {JJJJ} für das aktuelle Jahr oder {VORJAHR} für das Jahr davor. Datumsangaben aus dem Text bietet myDocs unter dem Dokumentdatum unter **Im Text:** zur Auswahl an. Prüfen und **Zuordnen** bleibt bei dir, außer eine Regel ordnet automatisch zu.

                    > Was du hochlädst oder per Mail schickst, ist zuerst **privat**. Mit **An den Haushalt geben** sehen es die anderen Mitglieder, und jemand kann es **Selbst übernehmen**. Liegt etwas länger als eine Woche, entsteht der Vorgang **Posteingang abarbeiten**.
                    """),
            ],
            ["posteingang", "zuordnen", "analysieren", "kamera", "scanner", "mail-eingang", "posteingangsregeln"], HouseholdRoles.Member),

        new("wiedervorlage", "Vorgänge und Wiedervorlage", Icons.Material.Outlined.EventRepeat,
            """
            Das Herz von myDocs sind die **Vorgänge**: Prüfungen, Fristen und Aufgaben. Viele entstehen von selbst aus Regeln, andere legst du von Hand an. Ein Vorgang ist erst erledigt, wenn ein **Ergebnis** dazu feststeht.
            """,
            [
                new("Wo Vorgänge herkommen",
                    """
                    | Art | Entsteht durch |
                    | --- | --- |
                    | Prüfung | die Prüfregel der Art, etwa alle 12 Monate, oder **Jetzt prüfen** am Eintrag |
                    | Frist | letzter Kündigungstermin, Ablaufdatum, Ende von Garantie oder Kredit, Abgabe der Steuererklärung |
                    | Aufgabe | von Hand, am Eintrag, unter **Vorgänge** oder beim Zuordnen im Posteingang |
                    | Folgevorgang | einen Wechsel des Zustands, etwa „gekündigt“: dann „Kündigungsbestätigung ablegen“ |
                    """, StepCheck.PageOpened, "tasks"),
                new("Einen Vorgang abschließen",
                    """
                    1. Den Vorgang unter **Vorgänge**, auf der Übersicht oder am Eintrag öffnen.
                    2. Bei einer Prüfung das Datenblatt durchsehen und bei Bedarf ändern.
                    3. **Erledigen** und das Ergebnis wählen, etwa **geprüft, unverändert** oder **gekündigt**. Am Eintrag steht danach „Zuletzt geprüft“ mit dem heutigen Datum.

                    Geht es gerade nicht, stellst du den Vorgang mit Begründung höchstens 30 Tage **zurück** oder setzt ihn auf **Wartet auf Dritte** mit einem Datum, an dem er wieder vorgelegt wird.
                    """),
                new("Wenn etwas liegen bleibt",
                    """
                    - Nach 7 Tagen steht am Vorgang „seit 7 Tagen fällig“.
                    - Nach 14 Tagen geht eine Mail an alle Mitglieder, die ihn sehen dürfen.
                    - Unter **Konto → Benachrichtigungen** stellst du ein, wann deine **tägliche Zusammenfassung** kommt.
                    """, StepCheck.PageOpened, "account/notifications"),
            ],
            ["vorgaenge", "pruefung", "fristen", "wiedervorlage-datei", "zurueckstellen", "benachrichtigungen"]),

        new("ueberblick", "Den Überblick behalten", Icons.Material.Outlined.Dashboard,
            """
            Die **Übersicht** zeigt auf einen Blick, was ansteht. **Suche**, **Zahlungen**, **Steuern** und **Aufräumen** helfen, den Bestand zu nutzen und klein zu halten.
            """,
            [
                new("Auf der Übersicht",
                    """
                    - **Überfällig und diese Woche**: deine fälligen Vorgänge.
                    - **Fristen in den nächsten 90 Tagen**: Ablaufdaten, Kündigungstermine, Vertragsenden.
                    - **Regelmäßige Zahlungen** je Monat, je Bereich.
                    - **Posteingang** und **Zustand des Bestands**: Einträge mit fehlenden Angaben oder lange nicht geprüft.

                    Oben schaltest du zwischen **Meine** und **Haushalt** um.
                    """, StepCheck.PageOpened, ""),
                new("Finden",
                    """
                    Die **Suche** oben rechts durchsucht Titel, alle Felder, Notizen, Dokumentnamen und den erkannten Text von Scans, auch mit Tippfehlern und nach Teilen von Nummern.
                    """, StepCheck.PageOpened, "search"),
                new("Zahlungen, Steuern, Aufräumen",
                    """
                    - **Zahlungen** summiert alle laufenden Beiträge, gruppiert nach Bereich, Konto oder Zuständigkeit, und zeigt, was nach Kündigungen wegfällt.
                    - **Steuern** sammelt je Jahr alle steuerlich relevanten Dokumente nach Kategorie, für die Steuerberatung auch als ZIP.
                    - **Aufräumen** listet Dokumente, deren Aufbewahrungsfrist abgelaufen ist. myDocs löscht nie selbst.
                    """, StepCheck.PageOpened, "payments|taxes|cleanup"),
            ],
            ["uebersicht", "suche", "zahlungen", "steuern", "aufraeumen"]),

        new("schreiben", "Dokumente schreiben", Icons.Material.Outlined.EditNote,
            """
            myDocs legt neue Dokumente aus **Vorlagen** an: einen Kündigungsbrief in Word, eine leere Excel-Liste oder ein **Kapiteldokument**, das du im Browser schreibst und als PDF im eigenen Design ausgibst.
            """,
            [
                new("Ein Kündigungsbrief",
                    """
                    1. Am Eintrag, etwa der Privathaftpflicht, unter **Dokumente** **Neues Dokument** wählen.
                    2. Die **Vorlage** wählen, etwa „Kündigung (Brief)“ oder eine eigene Word-Vorlage.
                    3. **Absender** und **Empfänger aus den Kontakten** wählen, den **Betreff** bei Bedarf anpassen.
                    4. **Anlegen**. Platzhalter wie Versicherungsnummer und Anschrift sind schon ausgefüllt.
                    """),
                new("Kapiteldokumente",
                    """
                    Ein Kapiteldokument hat eine **Gliederung** aus Kapiteln, dazu Tabellen, Bilder, Fußnoten und Verweise. Du bearbeitest es mit **Im Editor bearbeiten**; der Arbeitsstand wird laufend gesichert. **Fassung speichern** macht daraus eine neue Version mit Änderungsnotiz. **Als PDF herunterladen** liefert Deckblatt, Inhaltsverzeichnis, Kopf- und Fußzeile im Design der Layoutvorlage.
                    """, StepCheck.PageOpened, "documents/*/edit"),
                new("Vorlagen",
                    """
                    Unter **Vorlagen** stehen drei Arten: **Dateivorlagen** für Word, Excel und andere Formate, **Kapitelvorlagen** als Gerüst für Kapiteldokumente und **Layoutvorlagen** für das Design des PDF. Eigene lädst du mit **Vorlage hochladen** hoch.

                    > Word- und Excel-Dateien bearbeitest du am besten im Desktop-Client: Er öffnet sie direkt in Office, und jede Speicherung wird eine Version. Im Browser geht es mit **In Word bearbeiten** am Dokument: Word speichert direkt zurück nach myDocs.
                    """, StepCheck.PageOpened, "templates"),
            ],
            ["neues-dokument", "office-im-browser", "kapiteldokument", "pdf", "vorlagen", "layoutvorlage", "markdown"], HouseholdRoles.Member),

        new("desktop", "Der Desktop-Client", Icons.Material.Outlined.Computer,
            """
            Der Desktop-Client für Windows, macOS und Linux zeigt dieselbe Oberfläche wie der Browser und kann zusätzlich Office-Dateien **bearbeiten** und einen **Eingangsordner** beobachten.
            """,
            [
                new("Verbinden",
                    """
                    1. Den Client aus dem Release herunterladen und starten.
                    2. Die Adresse eurer Instanz eingeben und **Im Browser anmelden**.
                    3. Im Browser wie gewohnt anmelden und bei **Gerät anmelden** **Erlauben**.
                    """),
                new("Office-Dateien bearbeiten",
                    """
                    - An einem Dokument **Bearbeiten** wählen: Die Datei wird ausgecheckt und in der Standard-App geöffnet. Andere sehen „In Bearbeitung von …“.
                    - **Jedes Speichern** wird eine neue Version. Ohne Netz geht es weiter; hochgeladen wird, sobald myDocs erreichbar ist.
                    - **Fertig: einchecken** lädt die letzte Fassung hoch und gibt das Dokument frei.
                    """),
                new("Eingangsordner",
                    """
                    Unter **Posteingang → Ordner wählen** einen Ordner bestimmen. Was dort abgelegt wird, geht in deinen Posteingang.
                    """),
                new("Offline lesen",
                    """
                    Am Eintrag oben **Offline verfügbar** anklicken. Datenblatt und Dokumente liegen dann verschlüsselt auf dem Rechner und werden stündlich abgeglichen. Ist die Synology nicht erreichbar, zeigt der Client diese Einträge zum Lesen; **Abmelden** löscht die Kopien.

                    > Unter **Konto → Geräte** siehst du alle angemeldeten Clients und kannst einen verlorenen Rechner sofort widerrufen.
                    """),
            ],
            ["desktop-verbinden", "office-bearbeiten", "eingangsordner", "offline-lesen", "geraete"]),

        new("mylife", "Zusammen mit myLife", Icons.Material.Outlined.Shield,
            """
            myDocs ist der Alltag, myLife der Notfall. Was deine Angehörigen im Ernstfall brauchen, holt sich **myLife** aus myDocs und verschlüsselt es im Browser. myDocs liefert nur; der Server von myLife sieht nichts im Klartext.
            """,
            [
                new("Einmal verbinden",
                    """
                    1. **Konto → myLife → Mit myLife verbinden**. Das Token erscheint nur jetzt.
                    2. **In myLife öffnen**. myLife fragt nach dem Entsperren, ob es sich mit myDocs verbinden soll.
                    3. In myLife unter **Abgleich mit myDocs** **Verschlüsselt übernehmen**.
                    """, StepCheck.PageOpened, "account/mylife"),
                new("Was übertragen wird",
                    """
                    - deine eigenen Einträge und die des Haushalts, für die du zuständig bist, solange am Eintrag **In myLife führen** an ist,
                    - Dokumente nur, wenn du sie im Menü am Dokument mit **Nach myLife übernehmen** markierst, höchstens 25 MB je Datei.

                    Anschaffungen, Rechnungen, Gesundheit sowie Technik und Netzwerk bleiben immer in myDocs.

                    > Liegen Änderungen 30 Tage, ohne dass du sie in myLife übernimmst, bekommst du den Vorgang **myLife abgleichen**.
                    """),
            ],
            ["mylife-verbinden", "mylife-umfang", "mylife-trennen"]),

        new(AdministrationChapter, "Für Administratoren", Icons.Material.Outlined.AdminPanelSettings,
            """
            Als Administrator legst du Konten an, richtest Mail, Mail-Eingang und Scanner ein und kümmerst dich um **Sicherung und Hauptschlüssel**. Alle Seiten dazu stehen unter **Verwaltung**.
            """,
            [
                new("Nach der Installation",
                    """
                    1. **Verwaltung → Allgemein** und **E-Mail**: Adresse von myDocs und Mailversand eintragen, **Speichern und Testmail an mich**.
                    2. **Verwaltung → Benutzer**: Konten für den Haushalt anlegen und die Aktivierungslinks weitergeben.
                    3. **Verwaltung → Sicherung**: **Hauptschlüssel anzeigen**, ausdrucken und getrennt von der NAS aufbewahren.
                    4. Optional: Mail-Eingang, Scan-Ordner und ntfy einrichten, Formate und Standard-Layoutvorlage wählen.
                    5. Optional: unter **Verwaltung → Dokumentarten** Namen und Aufbewahrungsfristen anpassen, eigene Arten anlegen und überflüssige deaktivieren.
                    """, StepCheck.PageOpened, "admin"),
                new("Den Posteingang entlasten",
                    """
                    Was regelmäßig kommt, etwa Gehaltsabrechnung, Kontoauszug oder Lohnsteuerbescheinigung, erkennen **Posteingangsregeln** unter **Verwaltung → Posteingangsregeln** an Eingangskanal und Stichwörtern. Sie setzen Titel und Dokumentart, legen Scans des Haushalts in den Posteingang der richtigen Person und schlagen Einträge und Steuerkategorie vor.
                    """),
                new("Regelmäßig, etwa einmal im Monat",
                    """
                    - Die letzte Sicherung ist von heute oder gestern, ohne Fehler.
                    - Unter **Verwaltung → Verarbeitung** steht „Der Worker ist bereit.“ und nichts ist fehlgeschlagen.
                    - Updates einspielen, am einfachsten mit `tools/update.sh`; es sichert vorher selbst.

                    > Mit der **Admin-Einsicht** im Konto-Menü siehst du auch private Einträge der anderen, nur zum Lesen. Jeder Zugriff steht im Protokoll der Person.
                    """),
            ],
            ["installation", "benutzer", "einstellungen", "posteingangsregeln", "dokumentarten", "sicherung", "meldungen", "versionen-ausduennen", "hauptschluessel", "admin-einsicht", "update"], HouseholdRoles.Admin),
    ];

    private static GuidePart[] GermanGuide() =>
    [
        new("einrichten", "Einrichten",
            "Vom ersten Aufruf bis zum eigenen Konto.",
        [
            new("einrichtungsassistent", "Die Einrichtung durchlaufen", Icons.Material.Outlined.Key,
                "Die erste Person einer neuen Instanz",
                "Solange es noch kein Konto gibt, startet beim Aufruf von myDocs die **Einrichtung**. Das erste Konto wird Administrator. Weitere Konten legst du danach unter **Verwaltung → Benutzer** an.",
                [
                    "myDocs im Browser öffnen. Die Einrichtung beginnt mit dem **Einrichtungscode**.",
                    "Den Code aus dem Protokoll des Containers eingeben, etwa im Container Manager unter `mydocs-app-1` → **Protokoll**, Zeile „Einrichtungscode für den Assistenten“.",
                    "Name, E-Mail-Adresse und ein Passwort mit mindestens 12 Zeichen eingeben. Ein Satz aus mehreren Wörtern ist leicht zu merken und sicher.",
                    "Den QR-Code mit der Authenticator-App scannen und den sechsstelligen Code eingeben. Ohne Kamera den angezeigten Schlüssel abtippen.",
                    "Die 10 **Wiederherstellungscodes** drucken oder im Passwortmanager speichern, **Ich habe die Codes sicher aufbewahrt.** bestätigen und **Konto anlegen**.",
                ],
                [
                    "Nach jedem Neustart des Containers gilt ein neuer Einrichtungscode. Sobald das erste Konto angelegt ist, gibt es keinen Code mehr, und `/setup` leitet zur Anmeldung.",
                    "Einen Passkey richtest du danach unter **Konto → Sicherheit** zusätzlich ein.",
                ],
                "setup", "Einrichtung"),

            new("konto-aktivieren", "Ein Konto aktivieren", Icons.Material.Outlined.MarkEmailRead,
                "Neue Konten",
                "Der Administrator legt dein Konto an und gibt dir einen **Aktivierungslink**, per Messenger oder per Mail. Mit ihm legst du Passwort und zweiten Faktor selbst fest.",
                [
                    "Den Aktivierungslink öffnen. Die Seite begrüßt dich mit deinem Namen.",
                    "Ein Passwort mit mindestens 12 Zeichen wählen.",
                    "Die Authenticator-App einrichten: QR-Code scannen, Code eingeben.",
                    "Die Wiederherstellungscodes sichern und **Konto aktivieren**.",
                ],
                [
                    "Der Link gilt einmal und 7 Tage lang. Ein zweites Öffnen sagt „ungültig“; dann hilft nur ein neuer Link vom Administrator.",
                    "Wer den Link hat, kann das Konto aktivieren. Er gehört deshalb nur auf sicherem Weg zu dir.",
                ]),
        ]),

        new("anmelden", "Anmelden und Sicherheit",
            "Anmeldung, zweiter Faktor, Passkeys und Wiederherstellungscodes.",
        [
            new("anmelden", "Anmelden und abmelden", Icons.Material.Outlined.Login,
                "Alle",
                "Die Anmeldung hat zwei Schritte: erst E-Mail-Adresse und Passwort, dann der zweite Faktor.",
                [
                    "E-Mail-Adresse und Passwort eingeben und **Weiter**.",
                    "Den sechsstelligen Code aus der Authenticator-App eingeben und **Anmelden**, oder **Mit Passkey bestätigen**.",
                    "Zum Abmelden oben rechts das Kontosymbol anklicken und **Abmelden** wählen, oder in der Seitenleiste **Konto → Abmelden**.",
                ],
                [
                    "Nach fünf Fehlversuchen ist das Konto für 15 Minuten gesperrt.",
                    "Jeder Code der Authenticator-App gilt nur einmal.",
                    "Hat der Administrator dein Konto gesperrt, sagt die Anmeldung „gesperrt“.",
                ],
                "login", "Anmelden"),

            new("wiederherstellungscode", "Mit einem Wiederherstellungscode anmelden", Icons.Material.Outlined.Restore,
                "Alle, die keinen Zugriff auf die Authenticator-App haben",
                "Ist das Smartphone mit der Authenticator-App weg, kommst du mit einem der 10 Wiederherstellungscodes aus der Einrichtung in dein Konto.",
                [
                    "E-Mail-Adresse und Passwort eingeben und **Weiter**.",
                    "**Kein Zugriff auf die App? Wiederherstellungscode verwenden** wählen.",
                    "Einen der Codes eingeben und **Anmelden**.",
                    "Unter **Konto → Sicherheit** einen Passkey einrichten, damit du nicht auf die übrigen Codes angewiesen bist.",
                ],
                [
                    "Jeder Code gilt nur einmal. Unter **Konto → Sicherheit** steht, wie viele noch übrig sind.",
                    "Sind alle verbraucht oder ist das Passwort vergessen, setzt der Administrator den Zugang zurück. Du bekommst einen neuen Aktivierungslink und richtest alles neu ein; deine Einträge bleiben.",
                ]),

            new("passkeys", "Passkeys einrichten", Icons.Material.Outlined.Fingerprint,
                "Alle",
                "Ein Passkey ersetzt nach dem Passwort den Code der Authenticator-App: Fingerabdruck, Gesicht oder PIN des Geräts genügen. Die Authenticator-App bleibt als Rückfall.",
                [
                    "**Konto → Sicherheit** öffnen.",
                    "Unter **Passkeys** eine **Bezeichnung** eingeben, etwa „MacBook“ oder „Smartphone“.",
                    "**Passkey hinzufügen** und am Gerät bestätigen.",
                    "Bei der nächsten Anmeldung nach dem Passwort **Mit Passkey bestätigen** wählen.",
                ],
                [
                    "Nicht jeder Browser kann Passkeys; myDocs sagt es dann.",
                    "Einen Passkey für ein verlorenes Gerät entfernst du mit dem Papierkorb-Symbol daneben. **Zuletzt verwendet** zeigt, welcher Passkey noch im Einsatz ist.",
                ],
                "account/security", "Sicherheit"),

            new("passwort-aendern", "Das Passwort ändern", Icons.Material.Outlined.Password,
                "Alle",
                "Dein Passwort änderst du selbst, solange du das aktuelle kennst. Ist es vergessen, setzt der Administrator den Zugang zurück.",
                [
                    "**Konto → Sicherheit** öffnen.",
                    "Unter **Passwort ändern** das **aktuelle Passwort** eingeben.",
                    "Das **neue Passwort** mit mindestens 12 Zeichen eingeben und wiederholen; die Stärke steht darunter.",
                    "**Passwort ändern** wählen.",
                ],
                [
                    "Andere angemeldete Browser und die Desktop-Clients werden dabei abgemeldet; die Desktop-Clients meldest du danach neu an. Der Browser, in dem du das Passwort änderst, bleibt angemeldet.",
                    "Ein falsches aktuelles Passwort zählt wie ein Fehlversuch bei der Anmeldung; nach fünf ist das Konto 15 Minuten gesperrt.",
                ],
                "account/security", "Sicherheit"),

            new("profilbild", "Ein Profilbild hinterlegen", Icons.Material.Outlined.Badge,
                "Alle",
                "Ein eigenes Bild erscheint oben rechts in der Kopfzeile statt des Kontosymbols, so siehst du auf einen Blick, mit welchem Konto du angemeldet bist.",
                [
                    "**Konto → Details** öffnen, oder oben rechts im Konto-Menü **Details** wählen.",
                    "**Bild wählen** und ein Foto im Format JPEG oder PNG mit höchstens 5 MB auswählen.",
                    "Zum Löschen **Bild entfernen** und bestätigen; dann steht wieder das Kontosymbol da.",
                ],
                [
                    "Das Bild liegt verschlüsselt auf dem Server, wie deine Dokumente. Ein neues Bild ersetzt das alte.",
                    "Name und Vorname änderst du auf derselben Seite und speicherst mit **Speichern**; die E-Mail-Adresse steht fest.",
                ],
                "account/profile", "Details"),
        ]),

        new("haushalt", "Haushalt, Rechte und Protokoll",
            "Personen, Rollen, private Einträge, Freigaben und wer was gesehen hat.",
        [
            new("rollen", "Rollen und Rechte", Icons.Material.Outlined.Badge,
                "Alle",
                "Jedes Konto hat eine **Rolle im Haushalt**. Unabhängig davon kann ein Mitglied **Administrator** sein.",
                [
                    "**Mitglied**: liest und ändert den gemeinsamen Bestand, hat einen Posteingang, lädt Vorlagen hoch und legt private Einträge an.",
                    "**Gast**: liest den gemeinsamen Bestand und was ihm freigegeben ist, ändert nichts und hat keinen Posteingang.",
                    "**Administrator**: zusätzlich Benutzer, Einstellungen, gesamtes Protokoll, Sicherung und Admin-Einsicht.",
                ],
                [
                    "Die Rolle legt der Administrator unter **Verwaltung → Benutzer** fest. Administratoren sind immer Mitglied.",
                ]),

            new("personen", "Personen im Haushalt", Icons.Material.Outlined.Diversity3,
                "Mitglieder",
                "Unter **Haushalt** stehen alle Personen, auch solche ohne eigenes Konto, etwa Kinder. Personen wählst du an Einträgen aus, etwa als versicherte Person, und ihre Anschrift dient als Absender in Briefen.",
                [
                    "**Haushalt** öffnen.",
                    "**Person hinzufügen**, Name und Geburtsdatum eingeben.",
                    "Bei Bedarf die **Anschrift** eintragen, mehrzeilig. Sie steht dann als Absender in Briefen.",
                    "**Speichern**.",
                ],
                [
                    "Mit dem Stift änderst du jede Person, auch Name und Vorname von Personen mit Konto; das Konto heißt dann ebenso. Der Papierkorb entfernt eine Person.",
                    "Personen mit Konto erscheinen von selbst. Entfernen kann sie nur der Administrator: Das Konto wird dabei gesperrt, private Einträge und Dokumente bleiben erhalten. Entsperrt er das Konto wieder, ist die Person zurück.",
                    "Gäste sehen den Haushalt nur.",
                ],
                "household", "Haushalt"),

            new("privat-freigeben", "Privat führen und freigeben", Icons.Material.Outlined.Lock,
                "Mitglieder",
                "Ein Eintrag gehört dem **Haushalt** oder **dir (privat)**. Private Einträge sehen die anderen nicht, auch nicht in Suche, Zahlungen oder Steuern, bis du sie freigibst.",
                [
                    "Den Eintrag öffnen und **Bearbeiten**.",
                    "Unter **Gehört** **Mir (privat)** wählen und **Speichern**.",
                    "Unter **Freigaben** je Person **Darf lesen** oder **Darf bearbeiten** wählen.",
                ],
                [
                    "Jede Ansicht über eine Freigabe steht in deinem Protokoll als „Eintrag angesehen (Freigabe)“.",
                    "Dokumente an einem privaten Eintrag sind ebenfalls privat, auch für die Suche im Text.",
                    "Der Administrator kann private Einträge mit der Admin-Einsicht lesen; auch das steht in deinem Protokoll.",
                ]),

            new("protokoll", "Das Protokoll ansehen", Icons.Material.Outlined.History,
                "Alle",
                "Das Protokoll zeigt, was du getan hast und was andere mit deinen privaten Einträgen und Dokumenten getan haben, auch jede Einsicht durch den Administrator.",
                [
                    "**Verwaltung → Protokoll** öffnen.",
                    "Je Zeile stehen Zeitpunkt, wer, was und welchen Eintrag oder welches Dokument es betrifft.",
                ],
                [
                    "Abgelehnte Mails an den Mail-Eingang stehen hier mit dem Grund.",
                    "Das Protokoll der ganzen Instanz sehen nur Administratoren unter **Verwaltung → Gesamtes Protokoll**.",
                ],
                "admin?tab=audit", "Protokoll"),
        ]),

        new("bestand", "Einträge und Dokumente",
            "Einträge anlegen, ändern, ihren Zustand pflegen und Dokumente ablegen.",
        [
            new("eintrag-anlegen", "Einen Eintrag anlegen", Icons.Material.Outlined.NoteAdd,
                "Mitglieder",
                "Ein Eintrag steht für eine Sache des Haushalts: eine Versicherung, ein Konto, einen Vertrag, einen Ausweis, eine Anschaffung. Welche Felder er hat, hängt von seiner **Art** ab.",
                [
                    "In der Seitenleiste unter **Bereiche** den Bereich öffnen, etwa **Verträge & Abos**.",
                    "**Neu** wählen. Gibt es im Bereich mehrere Arten, die Art aus der Liste wählen, etwa **Vertrag / Abo**.",
                    "**Titel** und die Felder ausfüllen. Pflichtfelder sind markiert; ein Fehler steht direkt am Feld.",
                    "**Gehört** und **Zuständig** wählen, bei Bedarf den **Aufbewahrungsort** der Papiere.",
                    "**Speichern**.",
                ],
                [
                    "Der Bereich zeigt alle Einträge mit Art, Angaben, Zuständigkeit und Ablaufdatum; **Filtern** sucht in der Liste.",
                    "Personen-, Konto- und Kontaktfelder verweisen auf andere Einträge. Am Ziel steht dann **Verweise von**.",
                    "Gäste sehen keinen Knopf **Neu**.",
                ]),

            new("vertraege-importieren", "Verträge und Abos importieren", Icons.Material.Outlined.Upload,
                "Mitglieder",
                "Eine Abo-Liste als CSV-Datei wird zu Einträgen im Bereich **Verträge & Abos**. Vor dem Speichern kontrollierst du jede Zeile.",
                [
                    "Im Bereich **Verträge & Abos** **Importieren** wählen und die CSV-Datei ablegen.",
                    "Die Angaben, die nicht in der Datei stehen, einmal für alle ausfüllen und Kategorien und Zahlungskonten zuordnen.",
                    "**Weiter zur Kontrolle**: Zeilen abwählen, die nicht mitkommen sollen, und mit dem Stift einzelne ändern.",
                    "**Importieren**. Danach führt ein Klick auf den Titel zum neuen Eintrag.",
                ],
                [
                    "Verträge, die es mit demselben Titel schon gibt, sind nicht angekreuzt.",
                    "Liegt das Ende in der Vergangenheit, kommt der Vertrag als beendet an. Läuft er weiter, nimm den Haken weg.",
                ],
                "import/contracts", "Verträge & Abos importieren"),

            new("vertraege-termine", "Verträge rechtzeitig kündigen", Icons.Material.Outlined.EventRepeat,
                "Mitglieder",
                "myDocs rechnet für jeden Vertrag aus, wann er das nächste Mal abgebucht wird und bis wann du kündigen kannst.",
                [
                    "Am Vertrag **Beginn**, **Zahlungsrhythmus**, **Danach** und **Kündigungsfrist** auswählen; bei einer Mindestlaufzeit auch deren Ende.",
                    "Unter **An Kündigung erinnern** wählen, wie viele Wochen vorher ein Vorgang kommen soll.",
                    "Ändert sich der Preis, den neuen Betrag eintragen und beim Speichern **Neuer Preis** mit dem Tag wählen, ab dem er gilt.",
                ],
                [
                    "Fehlen „Danach“ oder die Frist, rechnet myDocs vorsichtig weiter und schreibt **angenommen** dazu.",
                    "Für mehrere Verträge zugleich stellst du die Erinnerung über **Auswählen** und **Bearbeiten** ein.",
                    "Gekündigte und von selbst endende Verträge werden nach ihrem Ende automatisch beendet.",
                    "Unter **Kosten** trägst du auch frühere Preise und angekündigte Erhöhungen ein.",
                ]),

            new("kalender", "Vertragstermine im Kalender", Icons.Material.Outlined.EditCalendar,
                "Alle",
                "Deine Kalender-App kann die Termine deiner Verträge & Abos als Abo anzeigen, auf Wunsch auch deine Wiedervorlagen von Dateien.",
                [
                    "**Konto → Kalender-Abo** öffnen und **Kalender-Abo einschalten**.",
                    "Die Adresse kopieren und in der Kalender-App als Abo hinzufügen. Sie erscheint nur jetzt.",
                    "Wählen, was im Kalender steht: Kündigungstage, Vertragsenden, Abbuchungen, Wiedervorlagen von Dateien.",
                ],
                [
                    "Wer die Adresse kennt, sieht diese Termine. **Neue Adresse** macht die alte ungültig.",
                    "Die Kalender-App muss myDocs erreichen können. Wie oft sie nachsieht, bestimmt sie selbst.",
                ],
                "account/calendar", "Kalender-Abo"),

            new("bearbeiten", "Einen Eintrag ändern und löschen", Icons.Material.Outlined.Edit,
                "Mitglieder",
                "Jede Änderung wird mit Name, Zeit und altem und neuem Wert festgehalten.",
                [
                    "Den Eintrag öffnen und **Bearbeiten**.",
                    "Die Felder ändern und **Speichern**.",
                    "Unter **Änderungen** steht, wer wann was geändert hat.",
                    "Zum Löschen **Löschen** wählen und bestätigen. Der Eintrag kommt in den Papierkorb.",
                ],
                [
                    "Haben zwei Personen denselben Eintrag gleichzeitig geändert, bekommt die zweite beim Speichern einen Hinweis. Dann neu laden und die Änderung noch einmal machen.",
                    "Gelöschte Einträge holst du unter **Verwaltung → Papierkorb** mit **Wiederherstellen** zurück.",
                ],
                "admin?tab=trash", "Papierkorb"),

            new("mehrfachauswahl", "Mehrere auf einmal bearbeiten oder löschen", Icons.Material.Outlined.Checklist,
                "Mitglieder",
                "In den Listen lassen sich mehrere Zeilen ankreuzen und gemeinsam ändern oder löschen: Einträge, Dokumente, Vorgänge, Posteingang, Suche, Zahlungen, Steuern und Aufräumen.",
                [
                    "Über der Liste **Auswählen** einschalten.",
                    "Die Zeilen ankreuzen oder mit **Alle** alle sichtbaren.",
                    "**Bearbeiten** wählen, die Felder ankreuzen, die sich ändern sollen, und ausfüllen, etwa **Dokumentart** oder **Zuständig**. Dann **Speichern**.",
                    "Zum Löschen **Löschen** wählen und bestätigen.",
                ],
                [
                    "Nicht angekreuzte Felder bleiben, wie sie sind. Ein angekreuztes, leeres Feld wird geleert.",
                    "Vorgänge und Dokumente im Posteingang werden nicht gelöscht, sondern verworfen.",
                    "Was ein Filter ausblendet, ist nie mit betroffen.",
                ]),

            new("zustand", "Den Zustand eines Eintrags ändern", Icons.Material.Outlined.Sync,
                "Mitglieder",
                "Jeder Eintrag hat einen **Zustand**: Verträge sind etwa aktiv, gekündigt oder beendet, Ausweise gültig oder abgelaufen, Anschaffungen vorhanden oder abgegeben. Ein Wechsel kann Folgevorgänge auslösen.",
                [
                    "Den Eintrag öffnen und **Zustand ändern** wählen.",
                    "Den **Neuen Zustand** wählen und, wo verlangt, das Datum, etwa **Gekündigt zum**.",
                    "Bei „ersetzt“ unter **Ersetzt durch** den Nachfolger derselben Art wählen.",
                    "Bestätigen. Der Dialog nennt vorher, welche Vorgänge myDocs dazu anlegt.",
                ],
                [
                    "Gekündigt: Vorgang „Kündigungsbestätigung ablegen“, fällig in 14 Tagen. Beendet: „Letzte Abrechnung prüfen“ und „Lastschrift prüfen“. Abgegeben: „Zugehörige Verträge prüfen“.",
                    "Gekündigte Verträge laufen bis zu ihrem Datum in den Zahlungen mit.",
                    "**archiviert** nimmt einen Eintrag aus den Listen; die Suche findet ihn weiterhin.",
                ]),

            new("archiv", "Archiv und Papierkorb", Icons.Material.Outlined.Archive,
                "Alle; ändern können Mitglieder",
                "Über jeder Liste wechselst du zwischen **Aktuell**, **Archiv** und **Papierkorb**. Im Archiv liegen Dokumente, die nicht mehr aktuell sind, im Papierkorb Gelöschtes.",
                [
                    "Den Eintrag öffnen und im Menü am Dokument (⋮) **Ins Archiv** wählen. Für mehrere zugleich **Auswählen** einschalten.",
                    "Über der Liste **Archiv** wählen, um archivierte Dokumente zu sehen. **Aus dem Archiv holen** macht ein Dokument wieder aktuell.",
                    "Unter **Papierkorb** holt **Wiederherstellen** Gelöschtes 30 Tage lang zurück.",
                ],
                [
                    "Sind alle Einträge eines Dokuments beendet, ersetzt, abgegeben, erledigt oder archiviert, liegt es von selbst im Archiv. Läuft einer wieder, ist auch das Dokument wieder aktuell.",
                    "**Suche**, **Steuern** und **Aufräumen** zeigen unter **Alle** auch archivierte Dokumente, damit nichts fehlt.",
                    "Bei Vorgängen stehen im Archiv die erledigten, bei Vorlagen die ausgeblendeten.",
                ]),

            new("ablageorte", "Ablageorte pflegen", Icons.Material.Outlined.Place,
                "Mitglieder",
                "Ablageorte sagen, wo die Papiere liegen: ein Ordner, eine Schublade, ein Schließfach. Jeder Eintrag wählt seinen Ablageort aus dieser Liste.",
                [
                    "In der Seitenleiste **Ablageorte** öffnen, den letzten Bereich.",
                    "**Neu: Ablageort** wählen, Titel und Beschreibung eintragen, etwa „Ordner Versicherungen im Arbeitszimmer“.",
                    "Bei einem Schließfach (Bereich „Bankkonten & Depots“) den Ablageort des Schlüssels wählen.",
                    "Am Eintrag im Feld **Aufbewahrungsort** den Ort wählen.",
                ],
                [
                    "Das Datenblatt eines Ablageorts zeigt unter **Verweise von** alles, was dort liegt.",
                    "Ablageorte gehen mit nach myLife, damit die Familie die Originale findet.",
                ],
                "area/14", "Ablageorte"),

            new("dokumente", "Dokumente hochladen und Versionen", Icons.Material.Outlined.AttachFile,
                "Mitglieder",
                "An jedem Eintrag liegen beliebig viele Dokumente: Policen, Verträge, Schreiben, Fotos und Office-Dateien bis 100 MB. Der Worker erkennt den Text in Scans und Fotos und erzeugt Vorschauen.",
                [
                    "Den Eintrag öffnen und unter **Dokumente** **Hochladen** wählen oder Dateien in die Ablagefläche ziehen.",
                    "Kurz steht „Wird verarbeitet …“, danach erscheint das Vorschaubild.",
                    "Mit einem Klick auf das Dokument öffnet sich die **Vorschau**; **Herunterladen** liefert immer die Originaldatei.",
                    "Im Menü am Dokument (⋮) **Neue Version hochladen**. Die Spalte **Versionen** zeigt dann „2 Versionen“; ältere lassen sich herunterladen.",
                ],
                [
                    "Office-Dateien haben als Vorschau ein PDF, die Originaldatei bleibt unverändert.",
                    "Excel- und Word-Dateien mit Makros tragen den Hinweis „Enthält Makros“.",
                    "Ein Dokument kann an mehreren Einträgen hängen, etwa eine Rechnung an Anschaffung und Versicherung; siehe „Ein Dokument an mehreren Einträgen und verschieben“.",
                    "Ein Klick auf eine Spaltenüberschrift sortiert die Liste, ein zweiter dreht die Reihenfolge um. Das Filtersymbol rechts blendet unter den Überschriften Filter für Typ, Titel, Dokumentart und Datum ein, für Größe (in MB) und Versionen jeweils von–bis.",
                    "Gelöschte Dokumente kommen mit allen Versionen in den Papierkorb.",
                ]),

            new("dokument-eintraege", "Ein Dokument an mehreren Einträgen und verschieben", Icons.Material.Outlined.Link,
                "Mitglieder",
                "Ein Dokument kann zu mehreren Einträgen gehören, etwa die Hausrat-Police zur Versicherung und zur Wohnung. Es ist dann **ein und dasselbe Dokument**, keiner der Einträge ist der Haupteintrag: Neue Versionen und geänderte Angaben gelten überall. Liegt ein Dokument am falschen Eintrag, verschiebst du es, auch in einen anderen Bereich.",
                [
                    "Den Eintrag öffnen, bei dem das Dokument liegt.",
                    "Im Menü am Dokument (⋮) **Einträge zuordnen …** wählen, unter **Eintrag hinzufügen** weitere Einträge suchen und ankreuzen, dann **Speichern**. Mit dem Kreuz an einem Eintrag löst du das Dokument von ihm; einer muss bleiben.",
                    "Zum Verschieben im Menü (⋮) **Verschieben …** wählen, unter **Nach** den richtigen Eintrag suchen und bestätigen. Das Dokument verschwindet hier und liegt mit allen Versionen dort.",
                    "Beim **Löschen** eines Dokuments, das auch zu anderen Einträgen gehört, nennt die Abfrage diese Einträge. **Überall löschen** nimmt es bei allen weg, **Nur hier entfernen** löst es nur von diesem Eintrag.",
                ],
                [
                    "In der Liste steht unter dem Dateinamen **Auch bei:** mit den anderen Einträgen; ein Klick öffnet sie.",
                    "Zuordnen, lösen und verschieben stehen im **Protokoll** („Dokument zugeordnet“, „Dokument vom Eintrag gelöst“).",
                    "Du brauchst Bearbeitungsrechte am Eintrag, von dem du löst, und an dem, dem du zuordnest. Private Einträge anderer, die du nicht siehst, bleiben unberührt.",
                ]),

            new("dokument-angaben", "Angaben eines Dokuments ändern", Icons.Material.Outlined.Description,
                "Mitglieder",
                "Jedes Dokument hat eine Bezeichnung, eine **Dokumentart**, ein **Datum des Dokuments** und auf Wunsch ein Steuerjahr. Dokumentart und Datum bestimmen, wie lange es aufbewahrt werden soll.",
                [
                    "Im Menü am Dokument (⋮) **Bearbeiten** wählen.",
                    "Bezeichnung, Dokumentart und Datum des Dokuments prüfen.",
                    "Bei Bedarf **Steuerlich relevant** einschalten, Steuerjahr und **Steuerkategorie** wählen.",
                    "**Speichern**.",
                ],
                [
                    "An der Liste steht danach „aufbewahren bis …“ oder „dauerhaft aufbewahren“.",
                    "Rechnungen und Belege an einer Anschaffung bleiben, solange es den Gegenstand gibt.",
                    "Jedes Dokument hat eine feste **Dokumentnummer** wie D-000123. Sie steht in der Liste vor dem Dateinamen und oben in **Bearbeiten**; sie ändert sich nie und wird nach dem Löschen nicht neu vergeben.",
                ]),

            new("korrespondenz-ausbildung", "Korrespondenz und Schule / Ausbildung", Icons.Material.Outlined.MarkEmailRead,
                "Mitglieder",
                "Für Schreiben, die zu keinem Eintrag passen, gibt es **Korrespondenz**: ein Eintrag je Angelegenheit, etwa „Nebenkosten 2025 – Hausverwaltung“. Zeugnisse und Bescheinigungen sammelt **Schule / Ausbildung**: ein Eintrag je Person und Station, etwa Schule, Studium oder Weiterbildung. Beide gibt es nur in myDocs.",
                [
                    "Unter **Urkunden & Dokumente** **Neu** und **Korrespondenz** wählen: Gegenüber (Kontakt), **Aktenzeichen / Zeichen** der Gegenseite, begonnen am, auf Wunsch der Bezug zu einem Vertrag oder einer Versicherung.",
                    "Die Briefe hin und her als Dokumente anhängen, auch aus dem Posteingang.",
                    "Ist die Sache durch, den Zustand auf **erledigt** setzen, mit Datum.",
                    "Unter **Über mich** **Neu** und **Schule / Ausbildung** wählen: Art, Person, Einrichtung, Beginn, Ende und Abschluss. Zeugnisse mit der Dokumentart **Urkunde / Nachweis** anhängen; sie bleiben dauerhaft.",
                ],
                [
                    "Steht das Aktenzeichen in einem Scan, schlägt der Posteingang die Angelegenheit vor.",
                    "Kommt nach „erledigt“ doch noch ein Brief, die Angelegenheit wieder auf **offen** setzen.",
                    "Gehört ein Brief auch zu einem Vertrag, ordne ihn beiden zu (**Einträge zuordnen …**).",
                ]),

            new("technik-netzwerk", "Technik und Netzwerk", Icons.Material.Outlined.DevicesOther,
                "Mitglieder",
                "Unter **Technik & Netzwerk** steht alles mit Strom und Netz: Fernseher, HiFi, Smart Speaker, Rechner, Router und Server. Ein **Technikgerät** ist ein Eintrag je Gerät mit Standort, Adressen im Netz, Installationen und den Kaufdaten samt Garantie. Ein **Netzwerk** beschreibt ein Netz wie das Heimnetz oder das Gastnetz. Beides gibt es nur in myDocs.",
                [
                    "Zuerst das Netz anlegen: **Technik & Netzwerk**, **Neu**, **Netzwerk**. Eintragen: Art, Internetanschluss (Vertrag), WLAN-Name, IP-Bereich, DHCP und DNS, Fernzugriff und Portfreigaben. Das Netzwerkdiagramm als Dokument anhängen.",
                    "Dann je Gerät **Neu** und **Technikgerät**: Art, Marke / Modell, Seriennummer und **Standort**, etwa „Wohnzimmer, TV-Board“.",
                    "Unter **Netzwerkanschluss** LAN oder WLAN wählen, dann erscheinen Netzwerk, Gerätename, IP- und MAC-Adresse.",
                    "Bei Rechnern und Servern unter **Installationen & Dienste** eintragen, was darauf läuft. Konfigurationen und Anleitungen als Dokumente anhängen.",
                    "Händler, Kaufdatum, Preis und **Garantie bis** wie bei einer Anschaffung eintragen, den Kaufbeleg anhängen.",
                ],
                [
                    "Passwörter gehören nicht in myDocs. Unter **Eintrag im Passwortmanager** steht nur, wo das Passwort liegt.",
                    "Einmal im Jahr kommt die Prüfung: Läuft das Gerät noch, ist die Firmware aktuell, stimmt die Doku? Vier Wochen vor dem Ende der Garantie kommt eine eigene Frist.",
                    "Den Kaufbeleg hebt myDocs auf, solange das Gerät da ist. Ist es verkauft oder entsorgt, den Zustand auf **abgegeben** setzen; danach läuft die Frist für den Beleg.",
                    "Geräte, die im Notfall wichtig sind, etwa das NAS, zusätzlich unter **Digitales** als **Gerät** anlegen und unter **Gerät für den Notfall (myLife)** verknüpfen. Nur dieser Eintrag geht nach myLife.",
                ]),

            new("suche", "Suchen", Icons.Material.Outlined.Search,
                "Alle",
                "Die Suche findet Einträge und Dokumente: in Titeln, allen Feldern, Notizen, Dokumentnamen und im erkannten Text von Scans, Fotos und PDFs.",
                [
                    "Oben rechts in das Suchfeld tippen und Enter drücken, oder **Suche** in der Seitenleiste öffnen.",
                    "Die Treffer bei Bedarf filtern: **Bereich**, **Dokumentart**, **Steuerjahr**, **Steuerkategorie**.",
                    "Einen Treffer anklicken. Dokumente führen zu ihrem Eintrag oder in den Posteingang.",
                ],
                [
                    "Teile von Nummern genügen, etwa die letzten Ziffern einer IBAN. Kleine Tippfehler und Plural oder Singular stören nicht.",
                    "Eine Dokumentnummer wie **D-000123** (oder kurz D123) findet genau dieses Dokument.",
                    "Private Einträge anderer findet die Suche nicht.",
                    "Die Adresse enthält Begriff und Filter; so lässt sich eine Suche als Lesezeichen speichern.",
                ],
                "search", "Suche"),
        ]),

        new("posteingang", "Posteingang",
            "Hochladen, fotografieren, scannen, per Mail schicken und zuordnen.",
        [
            new("posteingang", "Den Posteingang nutzen", Icons.Material.Outlined.Inbox,
                "Mitglieder",
                "Im Posteingang wartet alles, was noch keinem Eintrag zugeordnet ist. Es gibt einen **privaten** Posteingang je Person und einen für den **Haushalt**.",
                [
                    "**Posteingang** öffnen. Links steht die Liste mit Herkunft und Eingang, rechts die Vorschau.",
                    "**Hochladen** und Dateien wählen. Ist der Schalter **In den Posteingang des Haushalts** an, landen sie gleich beim Haushalt.",
                    "Ein Dokument mit **An den Haushalt geben** weitergeben; andere Mitglieder können es mit **Selbst übernehmen** zu sich holen.",
                    "Was nicht gebraucht wird, **Verwerfen**. Unter **Papierkorb** lässt es sich 30 Tage lang **Zurückholen**.",
                ],
                [
                    "Liegt ein Dokument länger als eine Woche, entsteht der Vorgang **Posteingang abarbeiten**.",
                    "Eine Markdown-Datei (.md) wird beim Hochladen zum Kapiteldokument.",
                    "Gäste haben keinen Posteingang.",
                ],
                "inbox", "Posteingang"),

            new("zuordnen", "Ein Dokument zuordnen", Icons.Material.Outlined.AssignmentTurnedIn,
                "Mitglieder",
                "Zuordnen heißt: das Dokument an einen oder mehrere Einträge hängen, mit Dokumentart und Datum, und bei Bedarf gleich einen Vorgang anlegen.",
                [
                    "Im Posteingang das Dokument auswählen.",
                    "**Bezeichnung**, **Dokumentart** und **Datum des Dokuments** prüfen. Steht darunter **Im Text:**, übernimmt ein Klick ein im Dokument gefundenes Datum.",
                    "Unter **Einträge** mindestens einen Eintrag wählen: einen Teil des Namens eintippen und in der Liste ankreuzen. Sie ist nach Art gruppiert und bleibt beim Ankreuzen offen, so wählst du mehrere auf einmal. Ein Klick auf einen der **Vorschläge:** übernimmt ihn.",
                    "Ist es steuerlich relevant, **Steuerlich relevant** einschalten. Bei Lohnsteuerbescheinigungen oder Spendenquittungen und wenn eine Posteingangsregel eine Steuerkategorie vorschlägt, ist das schon geschehen und das Steuerjahr vorausgefüllt.",
                    "Optional **Vorgang dazu anlegen**: **Was ist zu tun?** und **Fällig am**.",
                    "**Zuordnen**.",
                ],
                [
                    "Vorschläge entstehen aus Policennummern, IBANs und anderen Nummern, die im Text des Dokuments stehen.",
                    "Einträge aus einer **Posteingangsregel** stehen mit „Regel …“ unter den Vorschlägen und sind schon angekreuzt. Was nicht passt, kreuzt du einfach wieder ab.",
                    "Ein neues Dokument zu einem Brief legst du im Posteingang mit **Neues Dokument** an und ordnest es später zu.",
                    "Was Regeln selbst abgelegt haben, steht 30 Tage lang im Posteingang unter **Automatisch zugeordnet**. **Zurück in den Posteingang** macht es rückgängig.",
                ]),

            new("analysieren", "Ein Dokument erneut analysieren", Icons.Material.Outlined.AutoAwesome,
                "Mitglieder",
                "Die erneute Analyse wendet die Posteingangsregeln noch einmal an, etwa nach einer neuen Regel oder wenn die Texterkennung gescheitert war.",
                [
                    "Im Posteingang das Dokument auswählen, oder am Eintrag das Menü des Dokuments öffnen.",
                    "**Erneut analysieren** wählen. Für mehrere Dokumente vorher **Auswählen** einschalten und sie ankreuzen.",
                ],
                [
                    "Bei zugeordneten Dokumenten überschreiben Regeln Titel, Dokumentart und Steuerkategorie ohne Rückfrage. Ein vorhandenes Datum und Steuerjahr bleiben.",
                    "Einträge kommen nur hinzu, und nur durch Regeln mit **Automatisch zuordnen**.",
                    "Fehlt der Text, erkennt myDocs ihn zuerst; die Regeln greifen danach.",
                ]),

            new("kamera", "Mit der Kamera erfassen", Icons.Material.Outlined.PhotoCamera,
                "Mitglieder, am Smartphone",
                "Mit der Kamera fotografierst du einen Brief Seite für Seite. myDocs macht daraus ein PDF, richtet die Seiten gerade aus und erkennt den Text.",
                [
                    "**Posteingang → Kamera** öffnen.",
                    "**Seite fotografieren** für jede Seite, möglichst gerade und hell. Am Computer geht **Fotos wählen** mit mehreren Bildern auf einmal.",
                    "Bei Bedarf Seiten **Nach vorn** oder **Nach hinten** schieben, drehen oder an den Rändern **Zuschneiden**.",
                    "**… Seiten als PDF in den Posteingang**.",
                ],
                [
                    "Das Dokument heißt zunächst „Kamera …“ und lässt sich beim Zuordnen umbenennen.",
                ],
                "inbox/camera", "Kamera"),

            new("scanner", "Mit dem Scanner scannen", Icons.Material.Outlined.Scanner,
                "Mitglieder; einrichten: Administratoren",
                "Der Scanner legt Scans in einen Ordner der Synology. myDocs holt sie alle 30 Sekunden in den Posteingang und löscht sie dort.",
                [
                    "Am Scanner das Ziel des Haushalts wählen, dann liegt der Scan im **Posteingang des Haushalts**.",
                    "Oder das eigene Ziel, das wie deine Anmeldeadresse heißt: Dann liegt er in deinem **privaten** Posteingang.",
                    "Nach spätestens einer Minute steht der Scan mit der Herkunft „Scanner“ im Posteingang.",
                ],
                [
                    "Übernommen werden PDF und Bilder (JPEG, PNG, TIFF). Andere Dateien kommen in den Unterordner `_fehler`.",
                    "Mehrseitige Scans kommen als ein Dokument an.",
                    "Wie der Ordner eingerichtet wird, steht in `docs/betrieb/installation.md`, Abschnitt 6b.",
                ]),

            new("mail-eingang", "Per Mail schicken", Icons.Material.Outlined.ForwardToInbox,
                "Mitglieder; einrichten: Administratoren",
                "Rechnungen und Briefe, die per Mail kommen, leitest du an das Postfach von myDocs weiter. Anhänge landen in deinem privaten Posteingang.",
                [
                    "**Konto → Benachrichtigungen** öffnen. Unter **Mail-Eingang** steht die Adresse, an die du weiterleitest.",
                    "Unter **Weitere Absenderadressen** weitere eigene Adressen eintragen, eine je Zeile, und **Speichern**.",
                    "Eine Mail mit Anhang an diese Adresse weiterleiten. Nach spätestens 2 Minuten liegt der Anhang im Posteingang, mit Absender und Betreff.",
                ],
                [
                    "Angenommen werden nur Mails von deiner Anmeldeadresse und deinen weiteren Adressen, mit bestandener Absenderprüfung. Abgelehnte Mails stehen mit Grund in deinem Protokoll.",
                    "Eine Mail ohne Anhang wird selbst zum Dokument. Mit **Mailtext immer als Dokument, auch mit Anhängen** kommt der Text immer mit.",
                    "ZIP- und HTML-Anhänge nimmt myDocs nicht an.",
                ],
                "account/notifications", "Benachrichtigungen"),
        ]),

        new("vorgaenge", "Vorgänge und Wiedervorlage",
            "Prüfungen, Fristen, Aufgaben, Zurückstellen und Erinnerungen.",
        [
            new("vorgaenge", "Mit Vorgängen arbeiten", Icons.Material.Outlined.TaskAlt,
                "Mitglieder",
                "Ein Vorgang sagt, was zu tun ist, bis wann und wer zuständig ist. Er kann einen oder mehrere Einträge betreffen.",
                [
                    "**Vorgänge** öffnen. Oben zwischen **Meine** und **Haushalt** umschalten; unter **Archiv** stehen erledigte, unter **Papierkorb** verworfene.",
                    "**Neuer Vorgang**: **Was ist zu tun?**, **Fällig**, **Zuständig**, die betroffenen Einträge und bei Bedarf **Wichtig**.",
                    "Einen Vorgang öffnen und den Status setzen: **In Arbeit**, **Wartet auf Dritte** mit **Wieder vorlegen am** oder **Erledigen**.",
                    "Unter **Kommentare** Notizen für die anderen hinterlassen.",
                ],
                [
                    "Bei Prüfungen und Fristen gehört zum Erledigen ein **Ergebnis**: geprüft, unverändert, geändert, gekündigt oder ersetzt.",
                    "Am Eintrag stehen unter **Vorgänge** alle, die ihn betreffen; dort lässt sich auch ein neuer anlegen.",
                    "**Verwerfen** schließt einen Vorgang, der sich erledigt hat; **Wieder öffnen** holt ihn zurück.",
                ],
                "tasks", "Vorgänge"),

            new("pruefung", "Die regelmäßige Prüfung", Icons.Material.Outlined.FactCheck,
                "Mitglieder",
                "Jede Art hat eine Prüfregel, etwa „alle 12 Monate“. Ist sie fällig, entsteht der Vorgang **Prüfen, ob alles noch stimmt** bei der zuständigen Person.",
                [
                    "Am Eintrag unter **Prüfung** stehen **Zuletzt geprüft** und **Nächste Prüfung**.",
                    "**Jetzt prüfen** legt die Prüfung sofort an.",
                    "Den Eintrag durchsehen, bei Bedarf ändern und den Vorgang mit Ergebnis **Erledigen**.",
                    "Unter **Eigene Regel** lässt sich die Prüfung für diesen Eintrag ändern: **Prüfen alle … Monate** oder **Nächste Prüfung fest am**.",
                ],
                [
                    "Leer heißt: Regel der Art. 0 heißt: keine regelmäßige Prüfung.",
                    "Ist eine Prüfung länger überfällig, zeigt myLife nach dem Abgleich „Stand ungeprüft seit …“.",
                ]),

            new("fristen", "Fristen", Icons.Material.Outlined.Timer,
                "Mitglieder",
                "Aus Feldern wie Hauptfälligkeit, Kündigungsfrist, Ablaufdatum oder Garantie bis berechnet myDocs Fristen und legt rechtzeitig Vorgänge an.",
                [
                    "Am Eintrag die Felder für die Frist ausfüllen, etwa Hauptfälligkeit und Kündigungsfrist einer Versicherung.",
                    "myDocs prüft die Regeln regelmäßig, spätestens nach 15 Minuten steht die Frist unter **Vorgänge**.",
                    "Den Vorgang rechtzeitig mit Ergebnis abschließen, etwa „gekündigt“ oder „geprüft, unverändert“.",
                ],
                [
                    "Fristen sind etwa **Kündigen oder verlängern?**, **Verlängern oder ersetzen?** bei Ausweisen, **Garantie endet bald: Gerät prüfen und Mängel melden** vier Wochen vorher, **Kredit läuft aus: Anschluss klären**.",
                    "Am Steuerjahr entstehen **Steuererklärung abgeben** und nach dem Bescheid **Steuerbescheid prüfen: Einspruchsfrist läuft ab**.",
                    "Die Übersicht zeigt alle Fristen der nächsten 90 Tage.",
                ]),

            new("wiedervorlage-datei", "Wiedervorlage für eine Datei", Icons.Material.Outlined.NotificationAdd,
                "Alle",
                "Jede Datei kann eine Wiedervorlage bekommen, auch schon im Posteingang. Am gewählten Tag legt myDocs einen Vorgang an, der an die Datei erinnert.",
                [
                    "Im Menü der Datei oder in der Vorschau **Wiedervorlage** wählen. Im Posteingang steht der Schalter **Wiedervorlage** im Formular.",
                    "Das Datum wählen oder eine Schnellwahl nutzen, etwa **1 Monat**. Auf Wunsch **Wiederholen alle … Monate**, eine zuständige Person und einen **Hinweis** angeben.",
                    "Speichern. Am Tag steht der Vorgang unter **Vorgänge** und auf der Übersicht, dazu in der täglichen Zusammenfassung.",
                    "Den Vorgang **erledigen**. Ein Ergebnis ist nicht nötig. Mit Wiederholung plant myDocs gleich den nächsten Termin.",
                ],
                [
                    "Der Rhythmus zählt ab dem geplanten Tag, nicht ab dem Erledigen. **Verwerfen** überspringt nur diesen Termin.",
                    "Ein neues Datum an der Datei verwirft den offenen Vorgang. **Wiedervorlage entfernen** beendet auch die Wiederholung.",
                    "Setzen und ändern darf, wer die Datei bearbeiten darf; erledigen auch die zuständige Person. Den Vorgang sieht nur, wer die Datei sieht.",
                    "Für mehrere Dateien auf einmal: **Auswählen** und dann **Wiedervorlage**. Vorhandene werden ersetzt.",
                    "Alle geplanten stehen unten auf der Seite **Vorgänge**. Im **Kalender-Abo** lassen sie sich dazuschalten, dann mit Titel der Datei.",
                    "Im Archiv bleibt die Wiedervorlage aktiv, im Papierkorb ruht sie.",
                ]),

            new("zurueckstellen", "Zurückstellen und Eskalation", Icons.Material.Outlined.Snooze,
                "Mitglieder",
                "Geht ein Vorgang gerade nicht, stellst du ihn zurück. Bleibt er liegen, wird er nach und nach dringlicher.",
                [
                    "Den Vorgang öffnen und **Zurückstellen** wählen.",
                    "**Neu fällig am** höchstens 30 Tage später wählen und unter **Warum?** eine Begründung angeben.",
                    "Bestätigen. Die Begründung steht danach in den Kommentaren, der Vorgang zählt „… zurückgestellt“.",
                ],
                [
                    "Nach 7 Tagen steht am Vorgang „seit 7 Tagen fällig“, nach 14 Tagen „Haushalt informiert“: Dann geht eine Mail an alle Mitglieder, die ihn sehen dürfen.",
                    "Wartest du auf eine Antwort, ist **Wartet auf Dritte** mit Datum besser als Zurückstellen.",
                ]),

            new("benachrichtigungen", "Benachrichtigungen einstellen", Icons.Material.Outlined.NotificationsActive,
                "Alle",
                "Einmal am Tag schickt myDocs eine **Zusammenfassung**: deine überfälligen Vorgänge, was in den nächsten 7 Tagen fällig ist und was bei anderen seit über einer Woche liegt.",
                [
                    "**Konto → Benachrichtigungen** öffnen.",
                    "**Zusammenfassung schicken** an- oder ausschalten und die **Uhrzeit** wählen.",
                    "Die **Sprache der Mails** wählen.",
                    "Optional ein **Thema** für Push-Nachrichten mit ntfy eintragen, am besten mit **Zufällig**, und in der ntfy-App abonnieren.",
                    "**Speichern** oder **Speichern und testen**.",
                ],
                [
                    "Der Hinweis unten auf der Seite sagt nach dem Speichern, wohin Mails und Push-Nachrichten gehen und warum gegebenenfalls nichts kommt.",
                    "Ohne fällige Vorgänge kommt keine Zusammenfassung.",
                    "Push-Nachrichten nennen nur Zahlen, keine Titel.",
                    "Hat der Administrator weder Mail noch ntfy eingerichtet, sagt die Seite es.",
                ],
                "account/notifications", "Benachrichtigungen"),
        ]),

        new("auswertungen", "Übersicht, Zahlungen, Steuern und Aufräumen",
            "Den Bestand auswerten und klein halten.",
        [
            new("uebersicht", "Die Übersicht", Icons.Material.Outlined.Dashboard,
                "Alle",
                "Die Übersicht ist die Startseite: was fällig ist, welche Fristen kommen, was regelmäßig abgeht, was im Posteingang liegt und wie vollständig der Bestand ist.",
                [
                    "**Übersicht** öffnen.",
                    "Oben **Meine** oder **Haushalt** wählen. „Meine“ zeigt, wofür du zuständig bist und was dir gehört.",
                    "Einen Vorgang, eine Frist oder ein Dokument anklicken, um es zu öffnen.",
                ],
                [
                    "Unter **Zustand des Bestands** stehen Einträge mit fehlenden Angaben, Einträge, die seit über 12 Monaten nicht geprüft sind, und was auf den Abgleich mit myLife wartet.",
                ],
                "./", "Übersicht"),

            new("zahlungen", "Zahlungen im Blick", Icons.Material.Outlined.Payments,
                "Alle",
                "**Zahlungen** zeigt alle regelmäßigen Beiträge aus Versicherungen, Verträgen, Krediten und Karten, die noch laufen, je Monat und je Jahr.",
                [
                    "**Zahlungen** öffnen und **Meine** oder **Haushalt** wählen.",
                    "Unter **Gruppieren nach** **Bereich**, **Konto** oder **Zuständig** wählen.",
                    "**Nur gekündigte** zeigt, was nach Kündigungen je Monat wegfällt.",
                    "**Monate** zeigt für 12 Monate, was wann abgeht, welche Verträge du bis wann kündigen kannst und welche enden.",
                ],
                [
                    "Je Monat ist ein Zwölftel der Jahressumme. Zahlungen ohne Rhythmus stehen in der Liste, aber nicht in den Summen.",
                    "Gekündigte Verträge laufen bis zu ihrem Datum mit, mit dem Hinweis „gekündigt zum …“.",
                ],
                "payments", "Zahlungen"),

            new("steuern", "Steuerunterlagen sammeln", Icons.Material.Outlined.RequestQuote,
                "Alle; markieren: Mitglieder",
                "Die Seite **Steuern** sammelt je Jahr alle steuerlich relevanten Dokumente aus allen Bereichen, nach Kategorie, etwa Krankheitskosten oder Handwerker & haushaltsnahe Dienste.",
                [
                    "**Steuern** öffnen und das Steuerjahr wählen.",
                    "Unter **Vorschläge** stehen Dokumente, die nach Art und Text steuerlich aussehen: **Übernehmen** markiert sie, **Nicht steuerlich** lässt den Vorschlag nicht wiederkommen.",
                    "Unter **Einträge des Jahres** stehen Rechnungen und Arztrechnungen mit Betrag.",
                    "**Als ZIP herunterladen**: je Kategorie ein nummerierter Ordner und eine Übersicht als CSV für Excel.",
                ],
                [
                    "Ein Dokument gehört dazu, wenn es selbst ein Steuerjahr hat oder an einer Rechnung oder Arztrechnung hängt, die für das Jahr steuerlich relevant ist („über den Eintrag“).",
                    "Private Dokumente anderer erscheinen nicht.",
                    "Im Desktop-Client gibt es den ZIP-Export nicht.",
                ],
                "taxes", "Steuern"),

            new("steuerjahr", "Das Steuerjahr führen", Icons.Material.Outlined.Calculate,
                "Mitglieder",
                "Ein Eintrag **Steuerjahr** im Bereich „Einkommen, Rente & Steuern“ hält Abgabefrist, Abgabe, Bescheid und Einspruchsfrist eines Jahres fest.",
                [
                    "Im Bereich **Einkommen, Rente & Steuern** **Neu** und **Steuerjahr** wählen.",
                    "Das Jahr und die **Abgabefrist** eintragen. Daraus entsteht der Vorgang **Steuererklärung abgeben**.",
                    "Nach der Abgabe **abgegeben am** eintragen, nach dem Bescheid **Einspruchsfrist bis**.",
                    "Den Bescheid als Dokumentart **Bescheid** anhängen.",
                ],
                [
                    "Der Zustand läuft von „in Arbeit“ über „abgegeben“ und „beschieden“ bis „bestandskräftig“.",
                ]),

            new("aufraeumen", "Aufräumen nach Aufbewahrungsfristen", Icons.Material.Outlined.CleaningServices,
                "Mitglieder",
                "Für jede Dokumentart schlägt myDocs eine Aufbewahrung vor, etwa Rechnungen 2 Jahre ab Jahresende oder Kontoauszüge 10 Jahre. **Aufräumen** zeigt, was abgelaufen ist. myDocs löscht nie selbst.",
                [
                    "**Aufräumen** öffnen. Je Dokument stehen **Regel** und **Aufbewahren bis**.",
                    "**In den Papierkorb**, wenn es weg kann.",
                    "**1 Jahr länger** oder **Dauerhaft behalten**, wenn du es noch brauchst.",
                ],
                [
                    "Gibt es etwas aufzuräumen, entsteht der Vorgang **Aufräumen** mit Link zur Seite; er schließt sich, wenn die Liste leer ist.",
                    "Policen und Verträge zählen erst ab dem Ende ihres Eintrags; Urkunden, Gehaltsabrechnungen und Befunde bleiben dauerhaft.",
                    "Administratoren stellen unter **Verwaltung → Dokumentarten** Name und Frist jeder Art ein, legen eigene Arten an und deaktivieren, was nicht gebraucht wird. Eine neue Frist gilt auch für vorhandene Dokumente; vorher zeigt myDocs, wie viele dadurch fällig werden. Eine deaktivierte Art bleibt an ihren Dokumenten.",
                ],
                "cleanup", "Aufräumen"),
        ]),

        new("schreiben", "Vorlagen und eigene Dokumente",
            "Neue Dokumente aus Vorlagen, Kapiteldokumente im Editor und PDF im eigenen Design.",
        [
            new("neues-dokument", "Ein neues Dokument anlegen", Icons.Material.Outlined.PostAdd,
                "Mitglieder",
                "**Neues Dokument** legt ein Dokument aus einer Vorlage an: leer, als Brief mit Absender und Empfänger oder als Kapiteldokument mit Gliederung.",
                [
                    "Am Eintrag unter **Dokumente** **Neues Dokument** wählen, oder im **Posteingang**.",
                    "Die **Vorlage** wählen, etwa „Leeres Word-Dokument“, „Kündigung (Brief)“ oder eine eigene Vorlage.",
                    "Bei Briefen **Absender**, **Empfänger aus den Kontakten** und **Betreff** angeben.",
                    "**Bezeichnung** und **Dokumentart** prüfen und **Anlegen**.",
                ],
                [
                    "Platzhalter wie `{{Eintrag.policyNumber}}` oder `{{Empfänger.Adresse}}` füllt myDocs beim Anlegen aus.",
                    "Im Desktop-Client öffnet sich eine Office-Datei sofort zum Bearbeiten; ein Kapiteldokument öffnet sich im Editor.",
                    "Welche Formate erscheinen, legt der Administrator unter **Verwaltung → Formate** fest.",
                ]),


            new("office-im-browser", "Office-Dateien aus dem Browser bearbeiten", Icons.Material.Outlined.EditNote,
                "Mitglieder, im Browser",
                "Ohne Desktop-Client öffnet **In Word bearbeiten** (bzw. Excel, PowerPoint) ein Office-Dokument direkt aus myDocs. Word speichert zurück nach myDocs, jede Speicherung ist eine neue Version. Andere sehen solange „In Bearbeitung von …“.",
                [
                    "Am Dokument auf das Stift-Symbol **In Word bearbeiten** klicken und die Rückfrage des Browsers, ob Word geöffnet werden darf, bestätigen.",
                    "In Word ändern und **Speichern**. Die Datei bleibt dabei in myDocs, nichts landet im Download-Ordner.",
                    "Zum Schluss Word schließen. Damit ist das Dokument wieder frei.",
                ],
                [
                    "Mit **LibreOffice** geht es über das Menü am Dokument: **In LibreOffice bearbeiten**. Für andere Programme kopiert **Adresse zum Bearbeiten kopieren** die Adresse; sie lässt sich dort über **Datei → Öffnen** eingeben.",
                    "Die Adresse gilt nur für dich und nur für dieses Dokument, bis 24 Stunden nach der letzten Nutzung. **Sperre aufheben** beendet sie sofort. Gib sie nicht weiter.",
                    "Geht das Bearbeiten nicht, etwa weil Office auf dem Mac die Verbindung ablehnt: im Desktop-Client über **Bearbeiten** auschecken, das ist der verlässlichere Weg.",
                    "Hat jemand das Dokument inzwischen geändert, entsteht wie beim Check-out ein Konfliktdokument daneben.",
                    "Im Desktop-Client gibt es diesen Knopf nicht; dort checkt **Bearbeiten** aus.",
                ]),
            new("kapiteldokument", "Ein Kapiteldokument bearbeiten", Icons.Material.Outlined.EditNote,
                "Mitglieder",
                "Kapiteldokumente schreibst du im Browser: eine Gliederung aus Kapiteln mit Text, Tabellen, Bildern, Fußnoten und Verweisen. Gespeichert wird als Markdown, ausgegeben als PDF oder Word.",
                [
                    "Am Dokument **Im Editor bearbeiten** wählen. Links steht die **Gliederung**, rechts der Text.",
                    "Kapitel mit **Kapitel dahinter** und **Unterkapitel** anlegen, mit **Einrücken**, **Ausrücken**, **Nach oben** und **Nach unten** ordnen.",
                    "In der Leiste formatieren, **Tabelle einfügen**, **Bild einfügen** mit Beschriftung, **Fußnote** setzen oder einen **Verweis auf ein Kapitel**, eine Textmarke, ein Dokument oder einen Eintrag.",
                    "Der Arbeitsstand wird laufend gesichert („Ungespeicherte Änderungen seit …“).",
                    "**Fassung speichern** mit einer Notiz unter **Was hat sich geändert?**. Daraus wird eine neue Version.",
                ],
                [
                    "Während du bearbeitest, ist das Dokument für andere gesperrt. Den Editor schließen hebt die Sperre auf; der Arbeitsstand bleibt.",
                    "**Änderungen verwerfen** kehrt zur letzten Fassung zurück; eine ältere Version holst du mit **Version … zurückholen** als Arbeitsstand zurück.",
                    "Auf schmalen Bildschirmen lässt sich nur lesen.",
                    "Bilder sind PNG oder JPEG bis 5 MB.",
                ]),

            new("pdf", "PDF und Word aus einem Kapiteldokument", Icons.Material.Outlined.PictureAsPdf,
                "Mitglieder",
                "Aus einem Kapiteldokument entsteht ein PDF im Design einer Layoutvorlage: mit Deckblatt, Inhaltsverzeichnis, nummerierten Kapiteln, Kopf- und Fußzeile, Mitgeltenden Dokumenten und Änderungsverzeichnis.",
                [
                    "Im Editor **PDF-Einstellungen** öffnen: **Layoutvorlage**, **Inhaltsverzeichnis**, **Deckblatt**, **Kapitel nummerieren**, **Mitgeltende Dokumente am Ende** und mehr. „wie übergeordnet“ übernimmt die Einstellung der Vorlage.",
                    "**Vorschau (PDF)** zeigt den Arbeitsstand mit dem Wasserzeichen „Entwurf“.",
                    "Nach **Fassung speichern** im Menü am Dokument (⋮) **Als PDF herunterladen** oder **Als Word herunterladen**.",
                    "**PDF als eigenes Dokument ablegen** legt das PDF als festes Dokument an denselben Eintrag.",
                ],
                [
                    "Eine Fassung merkt sich die Version der Layoutvorlage. Ein neues Logo erscheint erst in der nächsten Fassung oder mit **PDF mit aktueller Vorlage neu erzeugen**.",
                    "**Brief (DIN 5008)** setzt Anschrift, Datum und Betreff wie in einem Geschäftsbrief; Kapitel sind dann nur Abschnitte.",
                    "Mitgeltende Dokumente entstehen aus den Verweisen auf Dokumente, mit Nummer, Titel und Datum. Im Markdown geht ein Verweis auch per Nummer: `[[dokument:D-000123|Text]]`.",
                    "Der Platzhalter `{{Dokumentnummer}}` zeigt die Nummer des Dokuments, etwa im Deckblatt oder in der Fußzeile einer Layoutvorlage.",
                ]),

            new("vorlagen", "Vorlagen verwalten", Icons.Material.Outlined.FileCopy,
                "Mitglieder",
                "Unter **Vorlagen** stehen **Dateivorlagen** (Word, Excel und andere Formate), **Kapitelvorlagen** (Gerüst für Kapiteldokumente als .md) und **Layoutvorlagen** (Design des PDF).",
                [
                    "**Vorlagen** öffnen und den Reiter wählen.",
                    "**Vorlage hochladen**, Datei wählen, **Name** und **Beschreibung** eingeben.",
                    "Bei Dateivorlagen die **Dokumentart beim Anlegen** wählen, etwa „Kündigung“, bei Kapitelvorlagen die **Layoutvorlage**.",
                    "**Für den ganzen Haushalt** oder **Privat** wählen und speichern.",
                ],
                [
                    "Platzhalter in Dateivorlagen schreibst du in doppelten geschweiften Klammern, etwa `{{Empfänger.Adresse}}` oder `{{Eintrag.policyNumber}}`. Unbekannte Platzhalter nennt myDocs beim Hochladen.",
                    "Vorlagen mit Makros sind nicht erlaubt.",
                    "Name, Beschreibung und Dokumentart änderst du mit **Name und Angaben bearbeiten** (Stift) in der Zeile der Vorlage.",
                    "Den Inhalt änderst du mit **Inhalt bearbeiten** (Kapitel- und Textvorlagen) oder **In Word bearbeiten** im Browser. Oder du lädst eine überarbeitete Datei hoch. Jede Speicherung ist eine neue Version; unter **Versionen** holst du eine frühere zurück.",
                    "Mitgelieferte Vorlagen wie „Dokumentation“, „Protokoll“, „Kündigung (Brief)“ und „Vollmacht“ änderst du genauso. Löschen lassen sie sich nicht, aber **Ausblenden** und **Auf mitgelieferten Stand zurücksetzen**.",
                    "Löschen ändert vorhandene Dokumente nicht.",
                ],
                "templates", "Vorlagen"),

            new("layoutvorlage", "Eine Layoutvorlage für das PDF", Icons.Material.Outlined.Palette,
                "Mitglieder",
                "Eine Layoutvorlage ist eine Word-Datei (.dotx oder .docx) mit Logo, Kopf- und Fußzeile und Formatvorlagen. An der Stelle `{{Inhalt}}` kommt der Text; alles davor wird zum Deckblatt.",
                [
                    "Die Vorlage in Word bauen, Schriften in die Datei einbetten und `{{Inhalt}}` dorthin schreiben, wo der Text beginnen soll.",
                    "**Vorlagen → Layoutvorlagen → Vorlage hochladen**.",
                    "Die Meldungen der Prüfung lesen, etwa fehlende Formatvorlagen, die myDocs ergänzt, oder ersetzte Schriften.",
                    "**Probe-PDF ansehen**.",
                    "Für eine überarbeitete Fassung in der Zeile der Vorlage **In Word bearbeiten** oder **Neue Version hochladen** wählen.",
                ],
                [
                    "Die **Standard-Layoutvorlage** für alle Kapiteldokumente wählt der Administrator unter **Verwaltung → PDF**.",
                    "Für die Prüfung braucht myDocs den Worker; ist er nicht erreichbar, steht das in der Meldung.",
                ],
                "templates", "Vorlagen"),

            new("markdown", "Eine Markdown-Datei übernehmen", Icons.Material.Outlined.Code,
                "Mitglieder",
                "Eine vorhandene .md-Datei, etwa aus einem anderen Programm, wird beim Hochladen zum Kapiteldokument. Version 1 bleibt die Originaldatei.",
                [
                    "Die .md-Datei in den Posteingang oder an einen Eintrag hochladen.",
                    "Das Dokument öffnen: Die Überschriften sind zu Kapiteln geworden.",
                    "Was beim Übernehmen verloren ging, steht oben im Editor, etwa Vorspann, HTML oder Bilder von fremden Servern.",
                    "Fehlende Bilder im Editor einfügen und **Fassung speichern**.",
                ],
                [
                    "Eingebettete Bilder, Tabellen und Fußnoten bleiben erhalten. Überschriften tiefer als Ebene 4 werden fetter Text.",
                ]),
        ]),

        new("desktop", "Desktop-Client",
            "Verbinden, Office-Dateien bearbeiten, Eingangsordner und Geräte.",
        [
            new("desktop-verbinden", "Den Desktop-Client verbinden", Icons.Material.Outlined.Computer,
                "Alle",
                "Der Desktop-Client läuft unter Windows, macOS und Linux. Er meldet sich über den Browser an und merkt sich die Anmeldung im Schlüsselspeicher des Systems.",
                [
                    "Den Installer für dein System aus dem Release laden und starten: Windows `myDocs-win-x64-Setup.exe` (bei SmartScreen **Weitere Informationen → Trotzdem ausführen**), macOS `myDocs-osx-arm64-Setup.pkg` bzw. `-osx-x64-` (bei der Warnung **Systemeinstellungen → Datenschutz & Sicherheit → Trotzdem öffnen**), Linux die `.AppImage` ausführbar machen und starten.",
                    "Den Client starten, die **Adresse** eurer Instanz eingeben, etwa `https://mydocs.example.org`, und **Im Browser anmelden**.",
                    "Im Browser anmelden und bei **Gerät anmelden** **Erlauben**, aber nur, wenn du den Client gerade selbst gestartet hast.",
                    "Zurück im Client erscheint die Übersicht.",
                ],
                [
                    "Die Pakete sind nicht signiert; deshalb warnen Windows und macOS bei der Installation.",
                    "Der Client **aktualisiert sich selbst**, und zwar auf die Version, die auf eurem Server läuft: Er lädt sie im Hintergrund und bietet **Jetzt neu starten** an, sonst kommt sie beim nächsten Start.",
                    "**Abmelden** im Client widerruft das Gerät.",
                    "Die ausführliche Anleitung steht in `docs/betrieb/desktop.md`.",
                ]),

            new("office-bearbeiten", "Office-Dateien bearbeiten", Icons.Material.Outlined.FileOpen,
                "Mitglieder, im Desktop-Client",
                "Mit **Bearbeiten** checkst du eine Datei aus: Sie öffnet sich in Word, Excel oder der passenden App, und jede Speicherung wird eine neue Version. Andere können sie solange nicht ändern.",
                [
                    "Am Dokument **Bearbeiten** (Stift-Symbol) wählen. Die Datei öffnet sich in der Standard-App.",
                    "Ändern und speichern. Eine Benachrichtigung bestätigt „Gespeichert: neue Version hochgeladen.“",
                    "Zum Schluss im Menü am Dokument oder unter **In Bearbeitung** **Fertig: einchecken**.",
                ],
                [
                    "Ohne Netz kannst du weiterarbeiten; die Änderung geht hoch, sobald myDocs erreichbar ist, auch nach einem Neustart.",
                    "Hat jemand das Dokument inzwischen geändert, wird nichts überschrieben: Deine Fassung liegt als „… (Konflikt …)“ daneben.",
                    "Die Sperre läuft nach 24 Stunden ohne Lebenszeichen ab. Wer sie hält, und jeder Administrator, kann sie mit **Sperre aufheben** auch im Browser lösen.",
                    "**Herunterladen** öffnet eine Datei nur schreibgeschützt.",
                ]),

            new("eingangsordner", "Einen Eingangsordner beobachten", Icons.Material.Outlined.FolderSpecial,
                "Mitglieder, im Desktop-Client",
                "Der Client kann einen Ordner auf dem Rechner beobachten, etwa den Zielordner der Scan-Software. Was dort abgelegt wird, geht in deinen Posteingang.",
                [
                    "**Posteingang** öffnen und **Ordner wählen**.",
                    "Eine Datei in den Ordner legen. Nach wenigen Sekunden steht sie im Posteingang.",
                    "Die hochgeladene Datei liegt danach im Unterordner `hochgeladen`.",
                ],
                [
                    "Der Ordner wird nur beobachtet, solange der Client läuft. **Ausschalten** beendet es.",
                    "Dateien lassen sich auch einfach auf die Ablagefläche eines Eintrags ziehen.",
                ],
                "inbox", "Posteingang"),

            new("offline-lesen", "Einträge offline lesen", Icons.Material.Outlined.OfflinePin,
                "Alle, im Desktop-Client",
                "Unterwegs ohne Verbindung zur Synology: Einträge, die du auf diesem Rechner offline verfügbar machst, lassen sich mit Datenblatt und Dokumenten trotzdem lesen.",
                [
                    "Im Client einen Eintrag öffnen und oben auf das Symbol **Offline verfügbar** klicken. Datenblatt und die aktuelle Version jedes Dokuments werden sofort geladen.",
                    "Unter **Offline verfügbar** in der Seitenleiste stehen alle so markierten Einträge mit Größe und Stand; **Jetzt abgleichen** holt neue Versionen sofort.",
                    "Ohne Verbindung zeigt der Client statt der Oberfläche die **Offline-Seite**: links die Einträge mit Filter, rechts Datenblatt und Dokumente. **Öffnen** zeigt ein Dokument schreibgeschützt in der Standard-App.",
                    "**Erneut versuchen** führt zurück, sobald die Synology wieder erreichbar ist.",
                ],
                [
                    "Die Kopien liegen verschlüsselt auf dem Rechner; der Schlüssel steht im Schlüsselspeicher des Systems wie die Anmeldung. Geöffnete Dokumente liegen kurz entschlüsselt im Ordner `open` und verschwinden beim nächsten Start.",
                    "Der Client gleicht stündlich ab, solange er läuft. Wer den Eintrag nicht mehr sehen darf oder ihn löscht, verliert beim nächsten Abgleich auch die Offline-Kopie.",
                    "Offline lässt sich nichts ändern. Ausgecheckte Dateien kannst du aber weiter bearbeiten; sie gehen hoch, sobald die Verbindung wieder steht.",
                    "**Abmelden** oder der Widerruf des Geräts löscht alle Offline-Kopien.",
                    "Im Protokoll steht das Laden einer Kopie als Öffnen mit dem Zusatz „(offline)“.",
                ],
                "desktop/offline", "Offline verfügbar"),

            new("geraete", "Geräte verwalten", Icons.Material.Outlined.Devices,
                "Alle",
                "Unter **Geräte** stehen alle Desktop-Clients, die du angemeldet hast, mit dem Datum der Anmeldung, der letzten Aktivität und der zuletzt benutzten Adresse.",
                [
                    "**Konto → Geräte** öffnen. Im Client ist der eigene Rechner als **Dieses Gerät** markiert.",
                    "Bei einem Gerät, das du nicht mehr nutzt oder das weg ist, auf das Symbol **Widerrufen** am Ende der Zeile klicken und bestätigen.",
                ],
                [
                    "Ein widerrufenes Gerät verliert sofort den Zugriff und zeigt wieder „Verbinden“. Ausgecheckte Dateien darauf bleiben gesperrt, bis die Sperre aufgehoben wird.",
                    "Widerrufst du **Dieses Gerät**, meldet sich der Client, in dem du gerade arbeitest, sofort ab.",
                    "Einen weiteren Rechner meldest du an, indem du dort den Client verbindest; die Anleitung steht unten auf der Seite.",
                ],
                "account/devices", "Geräte"),
        ]),

        new("mylife", "Abgleich mit myLife",
            "Was myLife aus myDocs übernimmt und wie die Verbindung entsteht.",
        [
            new("mylife-verbinden", "Mit myLife verbinden", Icons.Material.Outlined.Link,
                "Alle mit einem Konto in myLife",
                "myLife holt sich mit einem **Token** aus myDocs, was im Ernstfall gebraucht wird, und verschlüsselt es im Browser. Das Token erlaubt nur das Lesen dieser Einträge.",
                [
                    "**Konto → myLife** öffnen.",
                    "**Mit myLife verbinden**. Das Token erscheint nur jetzt.",
                    "**In myLife öffnen**. myLife fragt nach dem Entsperren, ob es sich mit myDocs verbinden soll.",
                    "In myLife unter **Abgleich mit myDocs** die Änderungen ansehen und **Verschlüsselt übernehmen**.",
                ],
                [
                    "Ist die Adresse von myLife nicht eingestellt, Adresse und Token in myLife unter „Abgleich mit myDocs“ von Hand einfügen.",
                    "In myLife sind übernommene Einträge als „gepflegt in myDocs“ gekennzeichnet; Wunsch und Notiz lassen sich dort ergänzen.",
                    "Danach zeigt die Seite **myLife** in myDocs, ob myLife auf dem aktuellen Stand ist.",
                ],
                "account/mylife", "myLife"),

            new("mylife-umfang", "Festlegen, was an myLife geht", Icons.Material.Outlined.Checklist,
                "Alle",
                "An myLife gehen deine eigenen Einträge und die Einträge des Haushalts, für die du zuständig bist. Die Seite **myLife** listet sie unter „Was an myLife geht“.",
                [
                    "Am Eintrag **In myLife führen** an- oder ausschalten.",
                    "Ein Dokument mitgeben: im Menü am Dokument (⋮) **Nach myLife übernehmen**. Es steht dann „Geht als Kopie nach myLife“.",
                    "In myLife den nächsten Abgleich übernehmen.",
                ],
                [
                    "Anschaffungen, Rechnungen, Gesundheit, Steuern sowie Technik und Netzwerk bleiben immer in myDocs.",
                    "Dokumente gehen höchstens bis 25 MB.",
                    "Verweise auf Einträge, die nicht mitgehen, entfallen in myLife; Ablageorte kommen mit.",
                    "Liegen Änderungen 30 Tage, entsteht der Vorgang **myLife abgleichen**.",
                ],
                "account/mylife", "myLife"),

            new("mylife-trennen", "Die Verbindung trennen oder erneuern", Icons.Material.Outlined.LinkOff,
                "Alle",
                "Das Token ist jederzeit zu trennen. Was schon in myLife steht, bleibt dort.",
                [
                    "**Konto → myLife** öffnen.",
                    "**Verbindung trennen** und bestätigen, oder **Neues Token**, wenn das alte nicht mehr gelten soll.",
                    "Ein neues Token in myLife unter **Abgleich mit myDocs** eintragen.",
                ],
                [
                    "Nach dem Trennen meldet myLife „Das Token gilt nicht mehr“.",
                    "In myLife gehört ein Eintrag **myDocs-Wiederherstellung**: wo die 24 Wörter des Hauptschlüssels und der Sicherungsschlüssel liegen.",
                ],
                "account/mylife", "myLife"),
        ]),

        new(AdministrationPart, "Verwaltung",
            "Für Administratoren: Installation, Benutzer, Einstellungen, Posteingangsregeln, Dokumentarten, Sicherung, Hauptschlüssel und Updates.",
        [
            new("installation", "myDocs installieren", Icons.Material.Outlined.Dns,
                "Betreiber der Instanz",
                "myDocs läuft selbst gehostet mit Docker Compose: die App, ein Worker für Texterkennung und Vorschauen und eine PostgreSQL-Datenbank. Davor sorgt ein Reverse Proxy für HTTPS, etwa der Nginx Proxy Manager auf einer Synology.",
                [
                    "Einen Projektordner `mydocs` neben dem von myLife anlegen und `docker-compose.yml` und `.env.example` aus dem Repository hineinlegen; `.env.example` in `.env` umbenennen.",
                    "In der `.env` mindestens `POSTGRES_PASSWORD`, `MYDOCS_PORT` und `MYDOCS_BACKUP_KEY` setzen. Den Sicherungsschlüssel ausdrucken und getrennt von der NAS aufbewahren.",
                    "Den Ordner `data/app` dem Benutzer mit der UID 1654 übergeben.",
                    "Das Projekt starten, etwa im Container Manager. `/health/ready` liefert danach `Healthy`.",
                    "Im Reverse Proxy die Domain mit Let's-Encrypt-Zertifikat auf den Port der App leiten und `client_max_body_size 110m;` eintragen.",
                    "Die Adresse aufrufen und die **Einrichtung** durchlaufen.",
                ],
                [
                    "Die ausführliche Anleitung steht unter `docs/betrieb/installation.md`, die Checkliste für die Abnahme unter `docs/betrieb/abnahme.md`.",
                    "Die drei Container brauchen zusammen bis zu 2,5 GB Arbeitsspeicher.",
                ]),

            new("benutzer", "Benutzer verwalten", Icons.Material.Outlined.People,
                "Administratoren",
                "Nur Administratoren legen Konten an. Jedes neue Konto bekommt einen **Aktivierungslink**, den du selbst weitergibst; ist der Mailversand eingerichtet, geht er zusätzlich per Mail.",
                [
                    "**Verwaltung → Benutzer** öffnen.",
                    "**Konto anlegen**: Name, E-Mail-Adresse, **Rolle im Haushalt** (Mitglied oder Gast) und bei Bedarf **Administrator**.",
                    "Den **Aktivierungslink** mit **Link kopieren** übernehmen und auf sicherem Weg weitergeben.",
                    "Unter **Aktionen** je Konto: **Bearbeiten**, **Sperren** und **Entsperren**, **Zugang zurücksetzen**.",
                ],
                [
                    "**Zugang zurücksetzen** löscht Passwort, zweiten Faktor und Passkeys und beendet alle Sitzungen; danach gibt es einen neuen Aktivierungslink. Nur tun, wenn du sicher weißt, dass die Person es selbst ist.",
                    "Das eigene Konto lässt sich weder sperren noch herabstufen. Es muss immer einen aktiven Administrator geben.",
                    "Gesperrte Konten werden innerhalb einer Minute abgemeldet.",
                ],
                "admin?tab=users", "Benutzer"),

            new("einstellungen", "Mail, Push und Mail-Eingang einrichten", Icons.Material.Outlined.Email,
                "Administratoren",
                "myDocs verschickt Mails für Aktivierungslinks, Zusammenfassungen und überfällige Vorgänge. Der Mail-Eingang holt weitergeleitete Rechnungen aus einem eigenen Postfach.",
                [
                    "**Verwaltung** öffnen.",
                    "Im Reiter **Allgemein** die **Adresse von myDocs** eintragen, etwa `https://mydocs.example.org`.",
                    "Im Reiter **E-Mail** SMTP-Server, Port, Verschlüsselung, Benutzername, Passwort, Absenderadresse und Absendername eintragen, dann **Speichern und Testmail an mich**.",
                    "Optional im Reiter **ntfy** Server und Zugangstoken, dann **Speichern und testen**.",
                    "Optional im Reiter **Mail-Eingang** Server, Benutzername, Passwort, Ordner und den **Prüfenden Mailserver (authserv-id)**, dann **Speichern und Postfach testen**.",
                ],
                [
                    "Ein eigenes SMTP-Konto und ein eigenes Postfach nur für myDocs nehmen, getrennt von myLife.",
                    "Gespeicherte Passwörter erscheinen als „Hinterlegt“. Leer lassen behält sie.",
                    "Unter **Allgemein** steht die größte Datei (höchstens 100 MB), unter **Sicherung** Uhrzeit und Generationen der Sicherung. **Speichern** unter den Reitern speichert alle diese Angaben zusammen.",
                ],
                "admin?tab=mail", "E-Mail"),

            new("posteingangsregeln", "Regeln für den Posteingang", Icons.Material.Outlined.Rule,
                "Administratoren",
                "Posteingangsregeln nehmen wiederkehrende Arbeit ab. Kommt etwa jeden Monat die Gehaltsabrechnung, setzt eine Regel Titel, Dokumentart und Steuerkategorie und schlägt die passenden Einträge vor. Auf Wunsch ordnet sie das Dokument auch gleich zu.",
                [
                    "**Verwaltung** öffnen, den Reiter **Posteingangsregeln** wählen und **Neue Regel**.",
                    "Unter **Name** angeben, wofür die Regel ist, etwa „Gehaltsabrechnung“.",
                    "Unter **Wenn** die Bedingung: einen **Eingangskanal** wie Scanner oder Mail (leer heißt alle Kanäle), **Stichwörter** durch Komma getrennt, oder beides. Dazu wählen: **Alle Stichwörter müssen vorkommen** oder **Ein Stichwort genügt**.",
                    "Unter **Dann** mindestens eine Wirkung: **Titel setzen**, **Dokumentart**, **Steuerkategorie vorschlagen**, **Einträge vorschlagen** (in der Liste ankreuzen, höchstens 20) und **In den Posteingang von**.",
                    "Soll die Regel passende Dokumente ohne Rückfrage ablegen, **Automatisch zuordnen** einschalten. Dafür muss mindestens ein Eintrag gewählt sein.",
                    "**Speichern**. Auf Wunsch die Regeln **Jetzt auf den Posteingang anwenden**. Mit den Pfeilen unter **Reihenfolge** die Regeln ordnen; mit dem Schalter **Aktiv** eine Regel vorübergehend ausschalten.",
                ],
                [
                    "Regeln greifen beim Eingang und noch einmal, wenn der Text erkannt ist. Gesucht wird in Titel, Mail-Betreff, Dateinamen und erkanntem Text, ohne Groß- und Kleinschreibung.",
                    "Titel, Dokumentart und Posteingang setzt von oben nach unten die erste passende Regel, die dazu etwas vorgibt. Einträge schlagen alle passenden Regeln vor, die Steuerkategorie die erste; das Steuerjahr kommt aus dem Text oder dem Datum des Dokuments.",
                    "Platzhalter im Titel stehen für das Datum des Eingangs: {JJJJ} Jahr, {JJ} Jahr zweistellig, {MM} Monat, {TT} Tag, {VORJAHR} Vorjahr. Aus „Lohnsteuerbescheinigung {VORJAHR}“ wird im Jahr 2027 „Lohnsteuerbescheinigung 2026“.",
                    "**In den Posteingang von** wirkt nur auf Dokumente im Posteingang des Haushalts; private Posteingänge bleiben privat. Vorgeschlagene Einträge sind nur angekreuzt, wenn die Person sie sieht.",
                    "Automatisch zugeordnet wird erst, wenn der Text erkannt ist. Private Dokumente kommen nur an Einträge, die sonst niemand sieht; die übrigen warten im Posteingang.",
                    "Ein fehlendes Dokumentdatum trägt myDocs beim automatischen Zuordnen nur ein, wenn im Text genau ein Datum steht.",
                    "Was eine Regel geändert hat, steht im Protokoll als „Regel für den Posteingang angewendet“ mit ihrem Namen. Ändern oder Löschen einer Regel lässt bereits bearbeitete Dokumente, wie sie sind.",
                ],
                "admin?tab=inbox-rules", "Posteingangsregeln"),

            new("dokumentarten", "Dokumentarten und Aufbewahrungsfristen", Icons.Material.Outlined.Category,
                "Administratoren",
                "Die Dokumentart, etwa „Rechnung“ oder „Police / Versicherungsschein“, bestimmt, wie lange ein Dokument aufbewahrt werden soll. Unter **Dokumentarten** passt du Namen und Fristen für den ganzen Haushalt an, legst eigene Arten an und blendest aus, was ihr nicht braucht.",
                [
                    "**Verwaltung** öffnen und den Reiter **Dokumentarten** wählen. Je Art stehen **Aufbewahrung** und wie viele **Dokumente** und **Vorlagen** sie verwenden.",
                    "Eine Art anklicken und **Name** oder **Aufbewahrung** ändern, etwa „Jahre ab Jahresende“ mit der Zahl der **Jahre** oder „dauerhaft“. **Speichern**.",
                    "Mit **Neue Dokumentart** eine eigene Art anlegen, etwa „Nebenkostenabrechnung“.",
                    "Im Menü (⋮) **Deaktivieren**, was ihr nicht braucht. Eine geänderte eingebaute Art holt **Zurücksetzen** auf Name und Frist des Grundbestands zurück.",
                ],
                [
                    "Eine neue Frist gilt auch für vorhandene Dokumente. Werden dadurch Dokumente fällig, nennt myDocs vorher ihre Zahl; **Trotzdem speichern** übernimmt die Frist. Gelöscht wird nie automatisch, nur von Hand unter **Aufräumen**.",
                    "Eine deaktivierte Art erscheint nicht mehr in den Auswahllisten. Vorhandene Dokumente behalten sie, und ihre Frist gilt weiter; Posteingangsregeln mit dieser Art setzen sie nicht mehr.",
                    "Eingebaute Arten lassen sich nicht löschen, nur deaktivieren. Eigene löschst du, solange kein Dokument und keine Vorlage sie verwendet.",
                    "Ein eigener Name gilt für Deutsch und Englisch; bleibt er bei einer eingebauten Art leer, gilt ihr übersetzter Name. Die Fristen sind Vorschläge, keine Rechtsberatung.",
                ],
                "admin?tab=kinds", "Dokumentarten"),

            new("verarbeitung", "Verarbeitung, Formate und PDF", Icons.Material.Outlined.Memory,
                "Administratoren",
                "Der Worker erkennt Text in Scans, erzeugt Vorschauen und PDF. In den Reitern der **Verwaltung** siehst du seinen Zustand und legst fest, welche Formate und welche Standard-Layoutvorlage gelten.",
                [
                    "**Verwaltung** öffnen.",
                    "Im Reiter **Verarbeitung** prüfen: „Der Worker ist bereit.“, die Zahl der wartenden und fehlgeschlagenen Dateien und „Der Scan-Ordner wird beobachtet.“",
                    "Bei Fehlern **Fehlgeschlagene erneut verarbeiten**.",
                    "Im Reiter **Formate** festlegen, welche Formate bei „Neues Dokument“ erscheinen, oder mit **Format hinzufügen** ein eigenes anlegen.",
                    "Im Reiter **PDF** die **Standard-Layoutvorlage** und die Grundeinstellungen für das PDF der Kapiteldokumente wählen.",
                ],
                [
                    "Ohne Worker speichert myDocs Dokumente, verarbeitet sie aber nicht; sie bleiben auf „Wird verarbeitet …“ und holen es nach, sobald er läuft.",
                    "Der Worker hat keinen Zugang zum Internet und keine Schlüssel.",
                ],
                "admin?tab=processing", "Verarbeitung"),

            new("admin-einsicht", "Admin-Einsicht und gesamtes Protokoll", Icons.Material.Outlined.Visibility,
                "Administratoren",
                "Mit der **Admin-Einsicht** siehst du auch die privaten Einträge der anderen, nur zum Lesen, etwa im Ernstfall. Das **Gesamte Protokoll** zeigt alle Ereignisse der Instanz.",
                [
                    "Oben rechts im Konto-Menü **Admin-Einsicht einschalten** und bestätigen. Ein gelbes Band zeigt, dass sie an ist.",
                    "Lesen, was nötig ist. Ändern geht nicht.",
                    "Mit dem Kreuz im Band oder **Admin-Einsicht ausschalten** beenden.",
                    "**Verwaltung → Gesamtes Protokoll** zeigt Anmeldungen, Fehlversuche, Benutzerverwaltung und alle anderen Ereignisse.",
                ],
                [
                    "Jeder Zugriff erscheint im Protokoll der betroffenen Person als „Admin-Einsicht“ mit deinem Namen.",
                    "Neu laden oder Abmelden schaltet die Admin-Einsicht aus. Den privaten Posteingang anderer zeigt sie nicht.",
                    "IP-Adressen im Protokoll sind gekürzt.",
                ],
                "admin?tab=audit-all", "Gesamtes Protokoll"),

            new("meldungen", "Meldungen an Administratoren", Icons.Material.Outlined.NotificationImportant,
                "Administratoren",
                "Damit eine gescheiterte Sicherung nicht erst auffällt, wenn man sie braucht, prüft myDocs alle 5 Minuten: **Sicherung** (fehlgeschlagen oder seit 2 Tagen keine), **Mailversand** (Mails nicht zustellbar), **Mail-Eingang** (Postfach seit 30 Minuten nicht erreichbar) und **Verarbeitung** (Dateien fehlgeschlagen).",
                [
                    "In der **Verwaltung** in den Reitern **E-Mail** und **ntfy** Mailversand und gegebenenfalls ntfy einrichten.",
                    "Unter **Konto → Benachrichtigungen** ein eigenes ntfy-Thema eintragen, damit Meldungen auch ankommen, wenn der Mailversand gestört ist.",
                    "Kommt eine Meldung, oben in der App auf **Nachsehen** klicken und das Problem beheben.",
                ],
                [
                    "Ein neues Problem meldet sich sofort per Mail und Push an alle Administratoren. Dieselbe Art kommt erst wieder, wenn sie zwischendurch behoben war, oder frühestens nach 24 Stunden, wenn Neues dazukam.",
                    "Solange ein Problem besteht, zeigt myDocs Administratoren oben einen roten Hinweis. Er verschwindet von selbst, sobald alles wieder läuft.",
                    "Abgelehnte Mails im Mail-Eingang (unbekannter Absender) sind kein Problem und stehen nur im Protokoll.",
                    "Meldungen nennen keine Dateinamen, Inhalte oder Empfänger. Meldung und Behebung stehen im gesamten Protokoll.",
                ],
                "admin?tab=mail", "E-Mail"),

            new("versionen-ausduennen", "Alte Versionen ausdünnen", Icons.Material.Outlined.AutoDelete,
                "Administratoren",
                "Jede Speicherung eines Dokuments, besonders beim Bearbeiten im Desktop-Client, ist eine neue Version. Damit Speicher und Sicherungen nicht endlos wachsen, kann myDocs alte Versionen einmal täglich ausdünnen. Standardmäßig ist das aus.",
                [
                    "In der **Verwaltung** den Reiter **Allgemein** öffnen.",
                    "Unter **Alte Versionen** die Fristen prüfen: In den ersten **30 Tagen** bleibt jede Version, bis **365 Tage** die letzte Version je Tag, danach die letzte je Monat.",
                    "**Vorschau** zeigt, wie viele Versionen mit diesen Fristen jetzt wegfielen.",
                    "**Alte Versionen ausdünnen** einschalten und **Speichern**. Der erste Lauf kommt mit dem nächsten Leeren des Papierkorbs, spätestens nach einem Tag.",
                ],
                [
                    "Immer erhalten bleiben die erste Version (das Original), die aktuelle Version und Versionen mit Änderungsnotiz.",
                    "Gar nicht ausgedünnt werden Dokumente mit dauerhafter Aufbewahrung, ausgecheckte Dokumente, Dokumente im Papierkorb und Dokumente aus dem Editor, deren Fassungen das Änderungsverzeichnis bilden.",
                    "Die Nummern der übrigen Versionen bleiben; in der Liste fehlen dann einzelne Nummern. Am Dokument steht im Protokoll „Alte Versionen ausgedünnt“ mit den entfernten Nummern.",
                    "Was entfernt ist, gibt es nur noch in älteren Sicherungen. Die Datei selbst verschwindet erst, wenn keine andere Version sie mehr nutzt.",
                ],
                "admin?tab=general", "Allgemein"),

            new("sicherung", "Sicherung prüfen und zurückspielen", Icons.Material.Outlined.Backup,
                "Administratoren, Betreiber",
                "Ist `MYDOCS_BACKUP_KEY` gesetzt, legt myDocs jeden Tag um 3 Uhr eine verschlüsselte Sicherung im Ordner `data/app/backup` ab: Datenbank, Schlüssel und Dokumente.",
                [
                    "**Verwaltung** öffnen und den Reiter **Sicherung** wählen.",
                    "**Letzte Sicherung**, **Nächste** und einen Fehler ansehen. **Jetzt sichern** erstellt sofort eine.",
                    "Uhrzeit, Anzahl der täglichen, wöchentlichen und monatlichen Sicherungen und **Dokumente mitsichern** im selben Reiter einstellen und **Speichern**.",
                    "Zum Zurückspielen das Projekt stoppen und per SSH `docker compose run --rm app restore /data/backup/<Datei>.mdbak --confirm` ausführen, dann das Projekt starten.",
                ],
                [
                    "Ohne den Sicherungsschlüssel lässt sich keine Sicherung zurückspielen. Bewahre ihn getrennt von der NAS auf.",
                    "Den ganzen Projektordner zusätzlich mit Hyper Backup an einen zweiten Ort sichern.",
                    "Die Rücksicherung ersetzt Datenbank, Dokumente und Schlüssel vollständig.",
                    "Per SSH sichert `docker compose exec app dotnet MyDocs.Server.dll backup` sofort, wie **Jetzt sichern**.",
                ],
                "admin?tab=backup", "Sicherung"),

            new("hauptschluessel", "Den Hauptschlüssel ausdrucken", Icons.Material.Outlined.VpnKey,
                "Administratoren",
                "Mit dem **Hauptschlüssel** sind alle Dokumente verschlüsselt. **Ohne ihn sind alle Dokumente verloren**, auch die in den Sicherungen.",
                [
                    "**Verwaltung** öffnen und den Reiter **Sicherung** wählen.",
                    "Unter **Hauptschlüssel** den Code der Authenticator-App eingeben und **Hauptschlüssel anzeigen**.",
                    "Die 24 Wörter mit **Drucken** ausdrucken und **Ausblenden**.",
                    "Den Ausdruck zusammen mit dem Sicherungsschlüssel getrennt von der NAS aufbewahren, etwa beim Notfallordner.",
                ],
                [
                    "Nicht abfotografieren, nicht per Mail verschicken. Die Anzeige steht im Protokoll.",
                    "Fehlt nur die Schlüsseldatei, schreibt `docker compose run --rm app master-key restore \"wort1 … wort24\" --confirm` sie zurück.",
                    "In myLife gehört der Ablageort des Ausdrucks in den Eintrag **myDocs-Wiederherstellung**.",
                ],
                "admin?tab=backup", "Sicherung"),

            new("update", "Updates einspielen", Icons.Material.Outlined.SystemUpdateAlt,
                "Betreiber",
                "Updates kommen als neue Images für App und Worker. Datenbank-Migrationen laufen beim Start automatisch. Am einfachsten geht es mit dem Skript `tools/update.sh` aus dem Repository.",
                [
                    "Das Skript `tools/update.sh` einmal in den Projektordner kopieren.",
                    "Per SSH im Projektordner `sudo sh update.sh` ausführen und mit `ja` bestätigen. Es sichert zuerst wie **Jetzt sichern**, zeigt Änderungen an der `docker-compose.yml` und übernimmt sie nur auf Nachfrage, holt die neuen Images und wartet, bis myDocs wieder bereit ist.",
                    "Kurz anmelden und unter **Verwaltung** prüfen, dass Worker, Mailversand und Sicherung keinen Fehler zeigen.",
                ],
                [
                    "Von Hand: unter **Verwaltung → Sicherung** **Jetzt sichern**, dann im Projektordner `docker compose pull` und `docker compose up -d`, oder im Container Manager das Projekt stoppen, die Images aktualisieren und starten.",
                    "Fehlen in der `.env` neue Einstellungen aus `.env.example`, zählt das Skript sie auf. Die alte `docker-compose.yml` bleibt als `.bak` liegen.",
                    "Mit einer festen Version in `MYDOCS_VERSION` kommt ein Update nur, wenn du die Zahl änderst.",
                    "Migrationen laufen nur vorwärts. Zurück geht es mit der alten Version und der Sicherung von vor dem Update.",
                ]),
        ]),
    ];
}
