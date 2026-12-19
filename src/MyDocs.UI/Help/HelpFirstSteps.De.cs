using MudBlazor;
using MyDocs.Shared.Household;

namespace MyDocs.UI.Help;

/// <summary>Die Ersten Schritte auf Deutsch: zehn Punkte in der Reihenfolge, in der man beginnt (293).</summary>
public static partial class HelpContent
{
    private static FirstStep[] GermanFirstSteps() =>
    [
        new("willkommen:seitenleiste", "Dich umsehen", Icons.Material.Outlined.Dashboard,
            "Links steht das Menü mit allen Bereichen, unten **Einstellungen**, **Hilfe** und **Konto**. Den Rand des Menüs kannst du ziehen. Das **Fragezeichen** oben öffnet und schließt dieses Fenster.",
            "./", "Übersicht", ["oberflaeche", "hilfe"]),

        new("konto:passkey", "Dein Konto absichern", Icons.Material.Outlined.Security,
            "Bewahre die **Wiederherstellungscodes** sicher auf und richte einen **Passkey** ein. Danach genügt nach dem Passwort Fingerabdruck, Gesicht oder PIN.",
            "account/security", "Sicherheit", ["passkeys", "wiederherstellungscode"], Check: "passkey-added"),

        new("konto:benachrichtigungen", "Erinnerungen einstellen", Icons.Material.Outlined.NotificationsActive,
            "Wähle, wann die **tägliche Zusammenfassung** kommt, und auf Wunsch Push-Nachrichten aufs Handy.",
            "account/notifications", "Benachrichtigungen", ["benachrichtigungen"]),

        new("haushalt:personen", "Den Haushalt ansehen", Icons.Material.Outlined.Diversity3,
            "Hier stehen alle Personen. Einträge gehören dem **Haushalt** und sind für alle sichtbar, oder sie sind **privat**.",
            "household", "Haushalt", ["personen", "rollen", "privat-freigeben"]),

        new("haushalt:ablageort", "Einen Ablageort anlegen", Icons.Material.Outlined.Inventory2,
            "Wähle **Neu** und trage ein, wo eure Papiere liegen, etwa Ordner Versicherungen im Arbeitszimmer. Einträge wählen ihren Ort aus dieser Liste.",
            "area/14", "Ablageorte", ["ablageorte"], Check: "object-created:location", Role: HouseholdRoles.Member),

        new("eintraege:versicherung", "Den ersten Eintrag anlegen", Icons.Material.Outlined.PostAdd,
            "Beginne mit einer Versicherung: Art, Versicherer, Policennummer, Beitrag und Kündigungsfrist eintragen und **Speichern**. Den letzten Kündigungstag berechnet myDocs.",
            "object/new/insurance", "Neue Versicherung", ["eintrag-anlegen", "firmen"], Check: "object-created:insurance", Role: HouseholdRoles.Member),

        new("eintraege:dokument", "Ein Dokument dazu hochladen", Icons.Material.Outlined.UploadFile,
            "Öffne den Eintrag und lade unter **Dokumente** die Police hoch. Eine spätere Fassung kommt als **neue Version** dazu, die alte bleibt erhalten.",
            "area/4", "Versicherungen", ["dokumente", "dokument-angaben"], Check: "document-uploaded", Role: HouseholdRoles.Member),

        new("posteingang:zuordnen", "Den Posteingang nutzen", Icons.Material.Outlined.Inbox,
            "Lade einen Brief oder eine Rechnung hoch oder fotografiere sie. Prüfe Bezeichnung und Datum, wähle den passenden Eintrag und dann **Zuordnen**.",
            "inbox", "Posteingang", ["posteingang", "zuordnen", "kamera", "mail-eingang"], Check: "document-assigned", Role: HouseholdRoles.Member),

        new("wiedervorlage:erledigen", "Einen Vorgang erledigen", Icons.Material.Outlined.TaskAlt,
            "Aus Fristen, Prüfungen und Wiedervorlagen entstehen **Vorgänge**. Öffne einen, wähle **Erledigen** und halte das Ergebnis fest.",
            "tasks", "Vorgänge", ["vorgaenge", "fristen", "wiedervorlage-datei"], Check: "task-closed"),

        new("willkommen:suche", "Alles wiederfinden", Icons.Material.Outlined.Search,
            "Gib ein Wort oder eine Nummer ein. Die Suche findet Titel, Felder, Notizen und den Text in Scans, auch mit Tippfehlern.",
            "search", "Suche", ["suche", "uebersicht"]),
    ];
}
