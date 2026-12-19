using MudBlazor;
using MyDocs.Shared.Household;

namespace MyDocs.UI.Help;

/// <summary>Die Ersten Schritte auf Englisch: zehn Punkte in der Reihenfolge, in der man beginnt (293).</summary>
public static partial class HelpContent
{
    private static FirstStep[] EnglishFirstSteps() =>
    [
        new("willkommen:seitenleiste", "Look around", Icons.Material.Outlined.Dashboard,
            "The menu with all areas is on the left, with **Settings**, **Help** and **Account** at the bottom. You can drag its edge. The **question mark** at the top opens and closes this panel.",
            "./", "Overview", ["oberflaeche", "hilfe"]),

        new("konto:passkey", "Secure your account", Icons.Material.Outlined.Security,
            "Keep the **recovery codes** in a safe place and set up a **passkey**. After the password, a fingerprint, face or PIN is then enough.",
            "account/security", "Security", ["passkeys", "wiederherstellungscode"], Check: "passkey-added"),

        new("konto:benachrichtigungen", "Set up reminders", Icons.Material.Outlined.NotificationsActive,
            "Choose when the **daily summary** arrives and, if you like, push messages to your phone.",
            "account/notifications", "Notifications", ["benachrichtigungen"]),

        new("haushalt:personen", "Look at the household", Icons.Material.Outlined.Diversity3,
            "All people are listed here. Entries belong to the **household** and are visible to everyone, or they are **private**.",
            "household", "Household", ["personen", "rollen", "privat-freigeben"]),

        new("haushalt:ablageort", "Create a storage place", Icons.Material.Outlined.Inventory2,
            "Choose **New** and enter where your papers are kept, such as the insurance folder in the study. Entries choose their location from this list.",
            "area/14", "Storage places", ["ablageorte"], Check: "object-created:location", Role: HouseholdRoles.Member),

        new("eintraege:versicherung", "Create your first entry", Icons.Material.Outlined.PostAdd,
            "Start with an insurance policy: enter kind, insurer, policy number, premium and notice period, then **Save**. myDocs works out the last day to cancel.",
            "object/new/insurance", "New insurance policy", ["eintrag-anlegen", "firmen"], Check: "object-created:insurance", Role: HouseholdRoles.Member),

        new("eintraege:dokument", "Upload a document for it", Icons.Material.Outlined.UploadFile,
            "Open the entry and upload the policy under **Documents**. A later copy is added as a **new version**; the old one is kept.",
            "area/4", "Insurance", ["dokumente", "dokument-angaben"], Check: "document-uploaded", Role: HouseholdRoles.Member),

        new("posteingang:zuordnen", "Use the inbox", Icons.Material.Outlined.Inbox,
            "Upload a letter or an invoice, or take a photo of it. Check title and date, choose the matching entry and then **Assign**.",
            "inbox", "Inbox", ["posteingang", "zuordnen", "kamera", "mail-eingang"], Check: "document-assigned", Role: HouseholdRoles.Member),

        new("wiedervorlage:erledigen", "Complete a task", Icons.Material.Outlined.TaskAlt,
            "Deadlines, reviews and follow-ups turn into **tasks**. Open one, choose **Complete** and record the outcome.",
            "tasks", "Tasks", ["vorgaenge", "fristen", "wiedervorlage-datei"], Check: "task-closed"),

        new("willkommen:suche", "Find everything again", Icons.Material.Outlined.Search,
            "Enter a word or a number. Search finds titles, fields, notes and the text in scans, even with typos.",
            "search", "Search", ["suche", "uebersicht"]),
    ];
}
