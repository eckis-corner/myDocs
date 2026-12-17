using MudBlazor;
using MyDocs.Shared.Household;

namespace MyDocs.UI.Help;

/// <summary>Erste Schritte und Anleitung auf Englisch (britisches Englisch wie in den Ressourcen).</summary>
public static partial class HelpContent
{
    private static HelpTexts English() => new(EnglishTutorial(), EnglishGuide());

    private static TutorialChapter[] EnglishTutorial() =>
    [
        new(WelcomeChapter, "myDocs in five minutes", Icons.Material.Outlined.RocketLaunch,
            """
            myDocs manages your household's records: insurance policies, accounts, contracts, subscriptions, certificates, purchases, tech and medical bills. Instead of folders, everything sits on **entries** with their documents, and **follow-ups** make sure nothing gets left behind.
            """,
            [
                new("How it works",
                    """
                    1. An administrator sets up myDocs and creates accounts for the household.
                    2. In each area you create **entries**, such as "Personal liability" or "Current account", each with a data sheet of matching fields.
                    3. Letters, invoices and scans arrive in the **inbox**, where you assign them to one or more entries. Text in scans and photos is recognised and searchable.
                    4. Review rules, notice periods and expiry dates create **tasks**. Every task has a person in charge; myDocs sends reminders by email and, if needed, tells the whole household.
                    5. **myLife** fetches what is needed in an emergency from myDocs, encrypted.
                    """),
                new("The sidebar",
                    """
                    | Menu item | What for |
                    | --- | --- |
                    | Overview | What is due, deadlines, payments, inbox and state of the records |
                    | Search | Full-text search across entries and documents, including the text of scans |
                    | Tasks | Reviews, deadlines and to-dos |
                    | Payments | What goes out regularly, per month and per year |
                    | Taxes | All tax-relevant documents of a year |
                    | Inbox | What has come in and still needs assigning (members only) |
                    | Areas | Your entries, from "About me" to "Storage places" |
                    | Templates | Templates for letters, chapter documents and the PDF design (members only) |
                    | Household | Everyone in the household |
                    | Clean up | Documents whose retention period has ended |
                    | Administration | One page with tabs: log and trash; for administrators also the settings from General to Backup, users and full log |
                    | First steps, Guide | This help |
                    | Account | Notifications, security, details, devices, myLife, log out |

                    > At the top right are the search, the language, the account menu, the question mark for help and the light/dark switch. In the desktop client, the sidebar also shows **Being edited**.
                    """),
                new("Help for the page",
                    """
                    Click the **question mark** in the bar at the top, or **Help** up here. The panel then shows the procedures for the page you are on, and follows you to other pages and into dialogs for as long as it is open. Many dialogs have their own question mark in the title bar.
                    """, StepCheck.HelpOpened),
                new("The whole guide",
                    """
                    Click **Guide** at the bottom of the sidebar. It holds every procedure for reference, with a search. You can return to these modules at any time under **First steps**.
                    """, StepCheck.PageOpened, "guide"),
            ],
            ["anmelden", "rollen", "uebersicht"]),

        new("einrichten", "Setting up", Icons.Material.Outlined.Key,
            """
            How you get your account depends on whether myDocs is already running: the **first person** sets up the instance with the setup wizard and becomes administrator. **Everyone else** gets an **activation link** from the administrator.
            """,
            [
                new("What to have ready",
                    """
                    - about five minutes,
                    - an **authenticator app** on your phone, such as Microsoft Authenticator, Aegis or 1Password,
                    - a printer or your password manager for the **10 recovery codes**.
                    """),
                new("The first person (administrator)",
                    """
                    1. myDocs is installed (see the guide, part "Administration"). On the first visit, **Setup** starts.
                    2. Enter the **setup code** from the container log.
                    3. Choose a name, an email address and a password of at least 12 characters.
                    4. Scan the QR code with the authenticator app and enter the code.
                    5. Print the **recovery codes** or store them in your password manager, then **Create account**.
                    """),
                new("Everyone else (activation link)",
                    """
                    1. Open the link the administrator sent you by messenger or email.
                    2. Set a password, set up the authenticator app, store the recovery codes, done.

                    > The activation link works once and for 7 days. If it has expired, ask the administrator for a new one.
                    """),
            ],
            ["einrichtungsassistent", "konto-aktivieren", "installation"]),

        new("anmelden", "Logging in and staying safe", Icons.Material.Outlined.Login,
            """
            To log in you need your **email address**, your **password** and a **second factor**: the code from the authenticator app or a passkey.
            """,
            [
                new("Day to day",
                    """
                    - After the password, myDocs asks for the six-digit code. If you have set up a **passkey**, **Confirm with passkey** is enough instead: fingerprint, face or the device PIN.
                    - Under **Account → Security** you change your password, set up passkeys and see when you last used a passkey and how many recovery codes are left.
                    - Under **Account → Details** you change your first and last name and add a picture; it then appears at the top right instead of the account icon.
                    - To log out, use the account menu at the top right or **Account → Log out** in the sidebar.
                    """, StepCheck.PageOpened, "account/security"),
                new("Lost your phone?",
                    """
                    On the login page, choose **No access to the app? Use a recovery code**. Each of the 10 codes works only once. Once they are all used up, the administrator resets your access and you get a new activation link.

                    > After five wrong passwords, the account is locked for 15 minutes.
                    """),
            ],
            ["anmelden", "wiederherstellungscode", "passkeys", "profilbild"]),

        new("haushalt", "Household, roles and private entries", Icons.Material.Outlined.Diversity3,
            """
            myDocs knows the **shared records** of the household and **private** entries. Roles decide who may do what: **members** read and change the shared records, **guests** only read.
            """,
            [
                new("The household",
                    """
                    **Household** lists everyone: people with an account of their own and people without one, such as children as insured persons. You can choose people on entries, for example as insured person or account holder. A person's **address** is used as the sender in letters.
                    """, StepCheck.PageOpened, "household"),
                new("Household or private",
                    """
                    | Belongs to | Who sees it | Who changes it |
                    | --- | --- | --- |
                    | Household | everyone in the household | all members |
                    | Me (private) | only you and whoever you share it with | you and whoever you give "Can edit" |
                    """),
                new("Responsible",
                    """
                    Every entry has a person in charge. They get its tasks, such as the regular review. Only someone with an account can be in charge.

                    > Under **Administration → Log** you see what you did and what others did with your private entries, including every look by the administrator.
                    """),
            ],
            ["rollen", "personen", "privat-freigeben", "protokoll"]),

        new("erfassen", "The first entries", Icons.Material.Outlined.Inventory2,
            """
            The records are divided into **areas**, from "About me" through insurance and contracts to purchases, health and tech. In each area you create **entries**. Every entry has a data sheet with matching fields and any number of **documents** with versions.
            """,
            [
                new("An example: personal liability insurance",
                    """
                    1. In the sidebar under **Areas**, click **Insurance**.
                    2. Choose **New: Insurance policy**.
                    3. Enter the title, type "Personal liability", insurer, policy number, premium with frequency, main renewal date and notice period. Required fields are marked.
                    4. Under **Belongs to**, choose whether the entry belongs to the household or is private, and under **Responsible**, who looks after it.
                    5. **Save**. Then upload the policy under **Documents** and choose the document type **Policy**.

                    From the main renewal date and the notice period, myDocs works out the last date for cancelling and creates the task **Cancel or renew?** in good time.
                    """, StepCheck.PageOpened, "object/*"),
                new("A good order to start with",
                    """
                    - **Storage places**: where the papers are kept, for example "Insurance folder in the study". Every entry picks its storage place from this list.
                    - **Important contacts**: insurers, banks, doctors, tradespeople. They are the recipients in letters.
                    - **Bank accounts & securities**: above all the current account the premiums are paid from.
                    - **Insurance** and **Contracts & subscriptions**: everything with a premium and a notice period.
                    - **Certificates & legal documents**: identity documents with expiry dates, certificates, powers of attorney.

                    > New versions replace nothing: if you upload the same file again, the old versions are kept and can be downloaded.

                    > If a document belongs to several entries, such as the household contents policy to both the insurance and the flat, file it only once and choose **Assign to entries …** in the document menu. Anything filed on the wrong entry you bring to the right place with **Move …**.
                    """),
            ],
            ["eintrag-anlegen", "bearbeiten", "dokumente", "dokument-eintraege", "ablageorte", "zustand"]),

        new("posteingang", "The inbox", Icons.Material.Outlined.Inbox,
            """
            Whatever comes in lands in the **inbox** first: uploaded files, photos from the camera, scans from the scanner and forwarded emails. It waits there until you assign it to an entry.
            """,
            [
                new("Four ways in",
                    """
                    | Way | How it works |
                    | --- | --- |
                    | Upload | **Inbox → Upload**, several files at once |
                    | Camera | **Inbox → Camera**: photograph pages, sort, rotate and crop them, file them as one PDF |
                    | Scanner | The scanner saves to a folder on the Synology; myDocs collects the scans every 30 seconds |
                    | Email | Forward invoices and letters to the incoming mail address; myDocs collects them every 2 minutes |
                    """, StepCheck.PageOpened, "inbox"),
                new("Assigning",
                    """
                    1. Click a document in the list on the left. The preview and details appear on the right.
                    2. Check the title, **Document type** and **Document date**.
                    3. Under **Entries**, choose one or more entries: type part of the name and tick them in the list, which is grouped by type. If myDocs recognises a policy number or IBAN in the text, matching entries appear under **Suggestions:**; one click takes them over.
                    4. If needed, **Create a task for it**, such as "Pay invoice" with a due date.
                    5. **Assign**. The document now sits on every entry you chose.

                    > If the administrator has set up rules under **Administration → Inbox rules**, they set the title and document type on arrival, hand household scans to the right person and preselect matching entries and the tax category. A rule title can contain placeholders such as {YYYY} for the current year or {LASTYEAR} for the year before. Dates found in the text are offered below the document date under **In the text:**. Checking and **Assign** stay with you, unless a rule assigns automatically.

                    > What you upload or send by email is **private** at first. With **Give to the household**, the other members see it, and someone can **Take it over**. If something stays for more than a week, the task **Work through the inbox** appears.
                    """),
            ],
            ["posteingang", "zuordnen", "analysieren", "kamera", "scanner", "mail-eingang", "posteingangsregeln"], HouseholdRoles.Member),

        new("wiedervorlage", "Tasks and follow-ups", Icons.Material.Outlined.EventRepeat,
            """
            At the heart of myDocs are **tasks**: reviews, deadlines and to-dos. Many arise by themselves from rules, others you create by hand. A task is only done once its **outcome** is settled.
            """,
            [
                new("Where tasks come from",
                    """
                    | Kind | Created by |
                    | --- | --- |
                    | Review | the review rule of the type, such as every 12 months, or **Review now** on the entry |
                    | Deadline | last date for cancelling, expiry date, end of a warranty or loan, filing the tax return |
                    | To-do | by hand, on the entry, under **Tasks** or when assigning in the inbox |
                    | Follow-up | a change of state, such as "cancelled": then "File the cancellation confirmation" |
                    """, StepCheck.PageOpened, "tasks"),
                new("Completing a task",
                    """
                    1. Open the task under **Tasks**, on the overview or on the entry.
                    2. For a review, go through the data sheet and change it if needed.
                    3. **Complete** and choose the outcome, such as **checked, unchanged** or **cancelled**. The entry then shows "Last reviewed" with today's date.

                    If it cannot be done right now, **postpone** the task by up to 30 days with a reason, or set it to **Waiting for others** with a date on which it comes back.
                    """),
                new("When something is left lying",
                    """
                    - After 7 days, the task shows "due for 7 days".
                    - After 14 days, an email goes to every member who may see it.
                    - Under **Account → Notifications** you choose when your **daily summary** arrives.
                    """, StepCheck.PageOpened, "account/notifications"),
            ],
            ["vorgaenge", "pruefung", "fristen", "wiedervorlage-datei", "zurueckstellen", "benachrichtigungen"]),

        new("ueberblick", "Keeping track", Icons.Material.Outlined.Dashboard,
            """
            The **overview** shows at a glance what is coming up. **Search**, **Payments**, **Taxes** and **Clean up** help you use the records and keep them small.
            """,
            [
                new("On the overview",
                    """
                    - **Overdue and this week**: your tasks that are due.
                    - **Deadlines in the next 90 days**: expiry dates, cancellation dates, contract ends.
                    - **Regular payments** per month, per area.
                    - **Inbox** and **State of the records**: entries with missing details or not reviewed for a long time.

                    At the top you switch between **Mine** and **Household**.
                    """, StepCheck.PageOpened, ""),
                new("Finding things",
                    """
                    The **search** at the top right looks through titles, all fields, notes, document names and the recognised text of scans, even with typos and for parts of numbers.
                    """, StepCheck.PageOpened, "search"),
                new("Payments, taxes, clean up",
                    """
                    - **Payments** adds up all running premiums, grouped by area, account or person in charge, and shows what goes away after cancellations.
                    - **Taxes** collects all tax-relevant documents of a year by category, also as a ZIP for your tax adviser.
                    - **Clean up** lists documents whose retention period has ended. myDocs never deletes anything by itself.
                    """, StepCheck.PageOpened, "payments|taxes|cleanup"),
            ],
            ["uebersicht", "suche", "zahlungen", "steuern", "aufraeumen"]),

        new("schreiben", "Writing documents", Icons.Material.Outlined.EditNote,
            """
            myDocs creates new documents from **templates**: a cancellation letter in Word, a blank Excel workbook or a **chapter document** that you write in the browser and output as a PDF in your own design.
            """,
            [
                new("A cancellation letter",
                    """
                    1. On the entry, such as the personal liability insurance, choose **New document** under **Documents**.
                    2. Choose the **Template**, such as "Cancellation (letter)" or a Word template of your own.
                    3. Choose the **Sender** and the **Recipient from contacts**, and adjust the **Subject** if needed.
                    4. **Create**. Placeholders such as the policy number and address are already filled in.
                    """),
                new("Chapter documents",
                    """
                    A chapter document has an **outline** of chapters, plus tables, images, footnotes and references. You work on it with **Edit in the editor**; your work in progress is saved as you go. **Save version** turns it into a new version with a note on what changed. **Download as PDF** gives you a cover page, table of contents, header and footer in the design of the layout template.
                    """, StepCheck.PageOpened, "documents/*/edit"),
                new("Templates",
                    """
                    **Templates** has three kinds: **File templates** for Word, Excel and other formats, **Chapter templates** as a framework for chapter documents and **Layout templates** for the PDF design. You add your own with **Upload template**.

                    > Word and Excel files are best edited in the desktop client: it opens them straight in Office, and every save becomes a version. In the browser, use **Edit in Word** on the document: Word saves straight back to myDocs.
                    """, StepCheck.PageOpened, "templates"),
            ],
            ["neues-dokument", "office-im-browser", "kapiteldokument", "pdf", "vorlagen", "layoutvorlage", "markdown"], HouseholdRoles.Member),

        new("desktop", "The desktop client", Icons.Material.Outlined.Computer,
            """
            The desktop client for Windows, macOS and Linux shows the same interface as the browser and can also **edit** Office files and watch an **inbox folder**.
            """,
            [
                new("Connecting",
                    """
                    1. Download the client from the release and start it.
                    2. Enter the address of your instance and **Sign in in the browser**.
                    3. Log in in the browser as usual and, at **Sign in a device**, choose **Allow**.
                    """),
                new("Editing Office files",
                    """
                    - Choose **Edit** on a document: the file is checked out and opens in the default app. Others see "Being edited by …".
                    - **Every save** becomes a new version. Without a connection you can keep going; the upload happens as soon as myDocs can be reached.
                    - **Done: check in** uploads the last version and releases the document.
                    """),
                new("Inbox folder",
                    """
                    Under **Inbox → Choose folder**, pick a folder. Whatever is saved there goes into your inbox.
                    """),
                new("Reading offline",
                    """
                    Click **Available offline** at the top of an entry. Its data sheet and documents are then stored encrypted on the computer and synced every hour. When the Synology cannot be reached, the client shows these entries for reading; **Log out** deletes the copies.

                    > Under **Account → Devices** you see every connected client and can revoke a lost computer at once.
                    """),
            ],
            ["desktop-verbinden", "office-bearbeiten", "eingangsordner", "offline-lesen", "geraete"]),

        new("mylife", "Together with myLife", Icons.Material.Outlined.Shield,
            """
            myDocs is for every day, myLife is for emergencies. What your family needs in an emergency, **myLife** fetches from myDocs and encrypts in the browser. myDocs only supplies it; the myLife server sees nothing in plain text.
            """,
            [
                new("Connecting once",
                    """
                    1. **Account → myLife → Connect to myLife**. The token is shown only now.
                    2. **Open in myLife**. After unlocking, myLife asks whether it should connect to myDocs.
                    3. In myLife, under **Sync with myDocs**, choose **Take over encrypted**.
                    """, StepCheck.PageOpened, "account/mylife"),
                new("What is transferred",
                    """
                    - your own entries and the household entries you are in charge of, as long as **Keep in myLife** is on for the entry,
                    - documents only if you mark them with **Copy to myLife** in the document menu, up to 25 MB per file.

                    Purchases, invoices, health, and tech and network always stay in myDocs.

                    > If changes wait 30 days without being taken over in myLife, you get the task **Sync myLife**.
                    """),
            ],
            ["mylife-verbinden", "mylife-umfang", "mylife-trennen"]),

        new(AdministrationChapter, "For administrators", Icons.Material.Outlined.AdminPanelSettings,
            """
            As administrator you create accounts, set up email, incoming mail and the scanner, and look after **backup and master key**. All the pages for this are under **Administration**.
            """,
            [
                new("After installing",
                    """
                    1. **Administration → General** and **Email**: enter the address of myDocs and the email settings, then **Save and send me a test email**.
                    2. **Administration → Users**: create accounts for the household and pass on the activation links.
                    3. **Administration → Backup**: **Show master key**, print it and keep it away from the NAS.
                    4. Optional: set up incoming mail, the scan folder and ntfy, choose formats and the default layout template.
                    5. Optional: under **Administration → Document types**, adjust names and retention periods, add your own types and deactivate the ones you do not need.
                    """, StepCheck.PageOpened, "admin"),
                new("Taking work off the inbox",
                    """
                    Whatever arrives regularly, such as payslips, bank statements or payroll tax certificates, is recognised by **inbox rules** under **Administration → Inbox rules**, by channel and keywords. They set title and document type, put household scans into the right person's inbox and suggest entries and a tax category.
                    """),
                new("Regularly, about once a month",
                    """
                    - The last backup is from today or yesterday, without errors.
                    - **Administration → Processing** says "The worker is ready." and nothing has failed.
                    - Install updates, most easily with `tools/update.sh`; it backs up first by itself.

                    > With the **admin view** in the account menu you also see other people's private entries, read-only. Every access appears in that person's log.
                    """),
            ],
            ["installation", "benutzer", "einstellungen", "posteingangsregeln", "dokumentarten", "sicherung", "meldungen", "versionen-ausduennen", "hauptschluessel", "admin-einsicht", "update"], HouseholdRoles.Admin),
    ];

    private static GuidePart[] EnglishGuide() =>
    [
        new("einrichten", "Setting up",
            "From the first visit to your own account.",
        [
            new("einrichtungsassistent", "Going through setup", Icons.Material.Outlined.Key,
                "The first person on a new instance",
                "As long as there is no account yet, opening myDocs starts **Setup**. The first account becomes administrator. You then create further accounts under **Administration → Users**.",
                [
                    "Open myDocs in the browser. Setup starts with the **Setup code**.",
                    "Enter the code from the container log, for example in Container Manager under `mydocs-app-1` → **Log**, in the line with the setup code for the wizard.",
                    "Enter your name, email address and a password of at least 12 characters. A sentence of several words is easy to remember and secure.",
                    "Scan the QR code with the authenticator app and enter the six-digit code. Without a camera, type in the key shown.",
                    "Print the 10 **recovery codes** or store them in your password manager, confirm **I have stored the codes safely.** and choose **Create account**.",
                ],
                [
                    "Every restart of the container produces a new setup code. Once the first account exists there is no code any more, and `/setup` leads to the login.",
                    "Afterwards you can add a passkey under **Account → Security**.",
                ],
                "setup", "Setup"),

            new("konto-aktivieren", "Activating an account", Icons.Material.Outlined.MarkEmailRead,
                "New accounts",
                "The administrator creates your account and gives you an **activation link**, by messenger or email. With it you set your password and second factor yourself.",
                [
                    "Open the activation link. The page greets you by name.",
                    "Choose a password of at least 12 characters.",
                    "Set up the authenticator app: scan the QR code, enter the code.",
                    "Store the recovery codes and choose **Activate account**.",
                ],
                [
                    "The link works once and for 7 days. Opening it a second time says \"invalid\"; then only a new link from the administrator helps.",
                    "Whoever has the link can activate the account. It should therefore reach you only by a safe route.",
                ]),
        ]),

        new("anmelden", "Logging in and security",
            "Login, second factor, passkeys and recovery codes.",
        [
            new("anmelden", "Logging in and out", Icons.Material.Outlined.Login,
                "Everyone",
                "Logging in takes two steps: first email address and password, then the second factor.",
                [
                    "Enter your email address and password and choose **Next**.",
                    "Enter the six-digit code from the authenticator app and choose **Log in**, or **Confirm with passkey**.",
                    "To log out, click the account icon at the top right and choose **Log out**, or use **Account → Log out** in the sidebar.",
                ],
                [
                    "After five failed attempts the account is locked for 15 minutes.",
                    "Each code from the authenticator app works only once.",
                    "If the administrator has locked your account, the login says so.",
                ],
                "login", "Log in"),

            new("wiederherstellungscode", "Logging in with a recovery code", Icons.Material.Outlined.Restore,
                "Anyone without access to the authenticator app",
                "If the phone with the authenticator app is gone, one of the 10 recovery codes from setup gets you into your account.",
                [
                    "Enter your email address and password and choose **Next**.",
                    "Choose **No access to the app? Use a recovery code**.",
                    "Enter one of the codes and choose **Log in**.",
                    "Set up a passkey under **Account → Security** so that you do not depend on the remaining codes.",
                ],
                [
                    "Each code works only once. **Account → Security** shows how many are left.",
                    "If they are all used up or you have forgotten the password, the administrator resets your access. You get a new activation link and set everything up again; your entries stay.",
                ]),

            new("passkeys", "Setting up passkeys", Icons.Material.Outlined.Fingerprint,
                "Everyone",
                "After the password, a passkey replaces the code from the authenticator app: fingerprint, face or the device PIN is enough. The authenticator app remains as a fallback.",
                [
                    "Open **Account → Security**.",
                    "Under **Passkeys**, enter a **Name**, such as \"MacBook\" or \"Phone\".",
                    "Choose **Add passkey** and confirm on the device.",
                    "At the next login, choose **Confirm with passkey** after the password.",
                ],
                [
                    "Not every browser supports passkeys; myDocs tells you if yours does not.",
                    "To remove a passkey for a lost device, use the bin icon next to it. **Last used** shows which passkeys are still in use.",
                ],
                "account/security", "Security"),

            new("passwort-aendern", "Changing your password", Icons.Material.Outlined.Password,
                "Everyone",
                "You change your password yourself as long as you know the current one. If you have forgotten it, the administrator resets your access.",
                [
                    "Open **Account → Security**.",
                    "Under **Change password**, enter your **current password**.",
                    "Enter the **new password** with at least 12 characters and repeat it; its strength is shown below.",
                    "Choose **Change password**.",
                ],
                [
                    "Other signed-in browsers and the desktop clients are signed out; sign in to the desktop clients again afterwards. The browser in which you change the password stays signed in.",
                    "A wrong current password counts like a failed login; after five, the account is locked for 15 minutes.",
                ],
                "account/security", "Security"),

            new("profilbild", "Adding a profile picture", Icons.Material.Outlined.Badge,
                "Everyone",
                "Your own picture appears at the top right of the header instead of the account icon, so you can see at a glance which account you are signed in with.",
                [
                    "Open **Account → Details**, or choose **Details** in the account menu at the top right.",
                    "Choose **Choose picture** and select a JPEG or PNG photo of up to 5 MB.",
                    "To delete it, choose **Remove picture** and confirm; the account icon appears again.",
                ],
                [
                    "The picture is stored encrypted on the server, like your documents. A new picture replaces the old one.",
                    "You change your first and last name on the same page and confirm with **Save**; the email address is fixed.",
                ],
                "account/profile", "Details"),
        ]),

        new("haushalt", "Household, rights and log",
            "People, roles, private entries, sharing and who has seen what.",
        [
            new("rollen", "Roles and rights", Icons.Material.Outlined.Badge,
                "Everyone",
                "Every account has a **Role in the household**. In addition, a member can be an **Administrator**.",
                [
                    "**Member**: reads and changes the shared records, has an inbox, uploads templates and creates private entries.",
                    "**Guest**: reads the shared records and whatever is shared with them, changes nothing and has no inbox.",
                    "**Administrator**: in addition users, settings, full log, backup and admin view.",
                ],
                [
                    "The administrator sets the role under **Administration → Users**. Administrators are always members.",
                ]),

            new("personen", "People in the household", Icons.Material.Outlined.Diversity3,
                "Members",
                "**Household** lists everyone, including people without an account of their own, such as children. You choose people on entries, for example as the insured person, and their address is used as the sender in letters.",
                [
                    "Open **Household**.",
                    "Choose **Add person** and enter the name and date of birth.",
                    "If needed, enter the **Address**, over several lines. It then appears as the sender in letters.",
                    "**Save**.",
                ],
                [
                    "The pencil edits any person, including last and first name of people with an account; the account is renamed as well. The bin removes a person.",
                    "People with an account appear automatically. Only the administrator can remove them: the account is locked, private entries and documents are kept. Unlocking the account brings the person back.",
                    "Guests can only view the household.",
                ],
                "household", "Household"),

            new("privat-freigeben", "Keeping entries private and sharing them", Icons.Material.Outlined.Lock,
                "Members",
                "An entry belongs to the **household** or to **you (private)**. Others do not see private entries, not even in search, payments or taxes, until you share them.",
                [
                    "Open the entry and choose **Edit**.",
                    "Under **Belongs to**, choose **Me (private)** and **Save**.",
                    "Under **Sharing**, choose **Can read** or **Can edit** for each person.",
                ],
                [
                    "Every view through a share appears in your log as a viewed entry.",
                    "Documents on a private entry are private too, including the search in their text.",
                    "The administrator can read private entries with the admin view; that also appears in your log.",
                ]),

            new("protokoll", "Viewing the log", Icons.Material.Outlined.History,
                "Everyone",
                "The log shows what you did and what others did with your private entries and documents, including every look by the administrator.",
                [
                    "Open **Administration → Log**.",
                    "Each line shows the time, who, what and which entry or document it concerns.",
                ],
                [
                    "Emails rejected by incoming mail appear here with the reason.",
                    "Only administrators see the log of the whole instance, under **Administration → Full log**.",
                ],
                "admin?tab=audit", "Log"),
        ]),

        new("bestand", "Entries and documents",
            "Creating and changing entries, keeping their state up to date and filing documents.",
        [
            new("eintrag-anlegen", "Creating an entry", Icons.Material.Outlined.NoteAdd,
                "Members",
                "An entry stands for one thing in the household: an insurance policy, an account, a contract, an identity document, a purchase. Which fields it has depends on its **type**.",
                [
                    "In the sidebar under **Areas**, open the area, such as **Contracts & subscriptions**.",
                    "Choose **New**. If the area has several types, choose the type from the list, such as **Contract / subscription**.",
                    "Fill in the **Title** and the fields. Required fields are marked; an error shows right at the field.",
                    "Choose **Belongs to** and **Responsible** and, if needed, the **Storage location** of the papers.",
                    "**Save**.",
                ],
                [
                    "The area lists all entries with type, details, person responsible and expiry date; **Filter** searches the list.",
                    "Person, account and contact fields refer to other entries. The target then shows **Referenced by**.",
                    "Guests do not see a **New** button.",
                ]),

            new("vertraege-importieren", "Import contracts and subscriptions", Icons.Material.Outlined.Upload,
                "Members",
                "A subscription list in a CSV file becomes entries in the area **Contracts & subscriptions**. You review every row before it is saved.",
                [
                    "In the area **Contracts & subscriptions**, choose **Import** and drop the CSV file.",
                    "Fill in the details missing from the file once for all rows, and match categories and payment accounts.",
                    "**Continue to review**: untick rows you do not want and change single ones with the pencil.",
                    "**Import**. Afterwards a click on a title opens the new entry.",
                ],
                [
                    "Contracts whose title already exists are not ticked.",
                    "If the end date is in the past, the contract is added as ended. If it is still running, clear the tick.",
                ],
                "import/contracts", "Import contracts & subscriptions"),

            new("vertraege-termine", "Cancelling contracts in time", Icons.Material.Outlined.EventRepeat,
                "Members",
                "For every contract, myDocs works out when the next payment is due and by when you can cancel.",
                [
                    "On the contract, choose the start date, payment frequency, what happens afterwards and the notice period; with a minimum term, also its end.",
                    "Under **Remind me to cancel**, choose how many weeks before you want a task.",
                    "If the price changes, enter the new amount and, when saving, choose **New price** with the day it applies from.",
                ],
                [
                    "If the renewal or the notice period is missing, myDocs calculates cautiously and marks the date as **assumed**.",
                    "To set the reminder for several contracts at once, use **Select** and **Edit**.",
                    "Cancelled contracts and those that end by themselves are set to ended automatically after their end date.",
                    "Under **Costs** you can also add earlier prices and announced increases.",
                ]),

            new("kalender", "Contract dates in your calendar", Icons.Material.Outlined.EditCalendar,
                "Everyone",
                "Your calendar app can show the dates of your contracts & subscriptions as a subscription and, if you like, your follow-ups of files.",
                [
                    "Open **Account → Calendar subscription** and choose **Turn on calendar subscription**.",
                    "Copy the address and add it to your calendar app as a subscription. It is shown only now.",
                    "Choose what appears in the calendar: last days to cancel, contract ends, payments, follow-ups of files.",
                ],
                [
                    "Anyone who knows the address can see these dates. **New address** makes the old one invalid.",
                    "The calendar app must be able to reach myDocs. The app decides how often it checks.",
                ],
                "account/calendar", "Calendar subscription"),

            new("bearbeiten", "Changing and deleting an entry", Icons.Material.Outlined.Edit,
                "Members",
                "Every change is recorded with name, time and old and new value.",
                [
                    "Open the entry and choose **Edit**.",
                    "Change the fields and **Save**.",
                    "**Changes** shows who changed what and when.",
                    "To delete, choose **Delete** and confirm. The entry goes to the trash.",
                ],
                [
                    "If two people changed the same entry at the same time, the second gets a notice on saving. Then reload and make the change again.",
                    "You bring deleted entries back under **Administration → Trash** with **Restore**.",
                ],
                "admin?tab=trash", "Trash"),

            new("mehrfachauswahl", "Edit or delete several at once", Icons.Material.Outlined.Checklist,
                "Members",
                "In the lists you can tick several rows and change or delete them together: entries, documents, tasks, inbox, search, payments, taxes and clean-up.",
                [
                    "Turn on **Select** above the list.",
                    "Tick the rows, or tick **All** for all visible ones.",
                    "Choose **Edit**, tick the fields to change and fill them in, such as **Document type** or **Responsible**. Then **Save**.",
                    "To delete, choose **Delete** and confirm.",
                ],
                [
                    "Fields that are not ticked stay as they are. A ticked field left empty is cleared.",
                    "Tasks and documents in the inbox are not deleted but discarded.",
                    "Rows hidden by a filter are never affected.",
                ]),

            new("zustand", "Changing the state of an entry", Icons.Material.Outlined.Sync,
                "Members",
                "Every entry has a **state**: contracts are active, cancelled or ended, identity documents valid or expired, purchases present or disposed of. A change can create follow-up tasks.",
                [
                    "Open the entry and choose **Change state**.",
                    "Choose the **New state** and, where asked, the date, such as **Cancelled as of**.",
                    "For \"replaced\", choose the successor of the same type under **Replaced by**.",
                    "Confirm. The dialog tells you beforehand which tasks myDocs creates.",
                ],
                [
                    "Cancelled: task \"File the cancellation confirmation\", due in 14 days. Ended: \"Check the final invoice\" and \"Check the direct debit\". Disposed of: \"Check related contracts\".",
                    "Cancelled contracts stay in the payments until their date.",
                    "**archived** takes an entry out of the lists; search still finds it.",
                ]),

            new("archiv", "Archive and trash", Icons.Material.Outlined.Archive,
                "Everyone; members can make changes",
                "Above every list you switch between **Current**, **Archive** and **Trash**. The archive holds documents that are no longer current, the trash holds what was deleted.",
                [
                    "Open the entry and choose **Move to archive** in the document menu (⋮). For several at once, turn on **Select**.",
                    "Choose **Archive** above the list to see archived documents. **Take out of the archive** makes a document current again.",
                    "Under **Trash**, **Restore** brings deleted items back for 30 days.",
                ],
                [
                    "Once all entries of a document are ended, replaced, disposed of, done or archived, it moves to the archive by itself. If one becomes active again, so does the document.",
                    "**Search**, **Taxes** and **Clean up** also show archived documents under **All**, so nothing is missing.",
                    "For tasks, the archive holds the completed ones; for templates, the hidden ones.",
                ]),

            new("ablageorte", "Maintaining storage places", Icons.Material.Outlined.Place,
                "Members",
                "Storage places tell you where the papers are: a folder, a drawer, a safe deposit box. Every entry picks its storage place from this list.",
                [
                    "In the sidebar, open **Storage places**, the last area.",
                    "Choose **New: Storage place** and enter a title and description, such as \"Insurance folder in the study\".",
                    "For a safe deposit box (area \"Bank accounts & securities\"), choose where the key is kept.",
                    "On the entry, choose the place in the field **Storage location**.",
                ],
                [
                    "The data sheet of a storage place lists everything kept there under **Referenced by**.",
                    "Storage places go to myLife too, so the family can find the originals.",
                ],
                "area/14", "Storage places"),

            new("dokumente", "Uploading documents and versions", Icons.Material.Outlined.AttachFile,
                "Members",
                "Any number of documents can sit on an entry: policies, contracts, letters, photos and Office files up to 100 MB. The worker recognises the text in scans and photos and creates previews.",
                [
                    "Open the entry and choose **Upload** under **Documents**, or drag files onto the drop zone.",
                    "\"Processing …\" shows briefly, then the thumbnail appears.",
                    "Clicking the document opens the **Preview**; **Download** always gives you the original file.",
                    "In the document menu (⋮), choose **Upload new version**. The **Versions** column then shows \"2 versions\"; older ones can be downloaded.",
                ],
                [
                    "Office files get a PDF as preview; the original file stays unchanged.",
                    "Excel and Word files with macros carry a warning that they contain macros.",
                    "A document can sit on several entries, such as an invoice on both a purchase and an insurance policy; see \"One document on several entries, and moving it\".",
                    "Click a column heading to sort the list; click it again to reverse the order. The filter icon on the right shows filters for type, title, document type and date below the headings, and from–to ranges for size (in MB) and versions.",
                    "Deleted documents go to the trash with all their versions.",
                ]),

            new("dokument-eintraege", "One document on several entries, and moving it", Icons.Material.Outlined.Link,
                "Members",
                "A document can belong to several entries, such as the household contents policy to both the insurance and the flat. It is then **one and the same document**, and none of the entries is the main one: new versions and changed details apply everywhere. If a document sits on the wrong entry, you move it, even to another area.",
                [
                    "Open the entry the document sits on.",
                    "In the document menu (⋮), choose **Assign to entries …**, look up and tick more entries under **Add entry**, then **Save**. The cross on an entry detaches the document from it; one has to stay.",
                    "To move it, choose **Move …** in the menu (⋮), look up the right entry under **To** and confirm. The document disappears here and sits there with all its versions.",
                    "When you **Delete** a document that also belongs to other entries, the prompt names them. **Delete everywhere** removes it from all of them, **Remove here only** just detaches it from this entry.",
                ],
                [
                    "In the list, **Also at:** below the file name shows the other entries; a click opens them.",
                    "Assigning, detaching and moving show up in the **Log** (\"Document assigned\", \"Document removed from entry\").",
                    "You need edit rights on the entry you detach it from and on the one you assign it to. Other people's private entries that you cannot see stay untouched.",
                ]),

            new("dokument-angaben", "Changing the details of a document", Icons.Material.Outlined.Description,
                "Members",
                "Every document has a title, a **Document type**, a **Document date** and, if you like, a tax year. Document type and date decide how long it should be kept.",
                [
                    "In the document menu (⋮), choose **Edit**.",
                    "Check the title, document type and document date.",
                    "If needed, turn on **Relevant for taxes** and choose the tax year and **Tax category**.",
                    "**Save**.",
                ],
                [
                    "The list then shows \"keep until …\" or \"keep permanently\".",
                    "Invoices and receipts on a purchase are kept for as long as you have the item.",
                    "Every document has a fixed **Document number** such as D-000123. The list shows it before the file name, and **Edit** shows it at the top; it never changes and is not given out again after deleting.",
                ]),

            new("korrespondenz-ausbildung", "Correspondence and school / education", Icons.Material.Outlined.MarkEmailRead,
                "Members",
                "For letters that fit no entry there is **Correspondence**: one entry per matter, such as \"Service charges 2025 – property manager\". Reports and certificates go into **School / education**: one entry per person and stage, such as school, university or a course. Both exist only in myDocs.",
                [
                    "Under **Certificates & legal documents**, choose **New** and **Correspondence**: the other party (contact), their **Case or reference number**, the start date and, if you like, the related contract or insurance.",
                    "Attach the letters back and forth as documents, from the inbox as well.",
                    "Once the matter is settled, set the state to **done**, with the date.",
                    "Under **About me**, choose **New** and **School / education**: type, person, institution, start, end and qualification. Attach reports with the document type **Certificate**; they are kept permanently.",
                ],
                [
                    "If a scan contains the reference number, the inbox suggests the matter.",
                    "If another letter arrives after \"done\", set the matter back to **open**.",
                    "If a letter also belongs to a contract, assign it to both (**Assign to entries …**).",
                ]),

            new("technik-netzwerk", "Tech and network", Icons.Material.Outlined.DevicesOther,
                "Members",
                "**Tech & network** holds everything with a plug or a network: TVs, hi-fi, smart speakers, computers, routers and servers. A **Tech device** is one entry per device with its location, network addresses, installed software and the purchase details including the warranty. A **Network** describes one network such as the home or guest network. Both exist only in myDocs.",
                [
                    "Create the network first: **Tech & network**, **New**, **Network**. Fill in the type, internet contract, Wi-Fi name, IP range, DHCP and DNS, remote access and port forwarding. Attach the network diagram as a document.",
                    "Then, for each device, **New** and **Tech device**: type, make / model, serial number and **Location**, such as \"Living room, TV stand\".",
                    "Under **Network connection**, choose LAN or Wi-Fi; network, host name, IP and MAC address then appear.",
                    "For computers and servers, list what runs on them under **Installed software & services**. Attach configurations and manuals as documents.",
                    "Enter retailer, purchase date, price and **Warranty until** as for a purchase, and attach the receipt.",
                ],
                [
                    "Passwords don't belong in myDocs. **Entry in password manager** only says where the password is kept.",
                    "Once a year the check comes up: is the device still in use, is the firmware up to date, are the notes still right? Four weeks before the warranty ends there is a separate deadline.",
                    "myDocs keeps the receipt as long as you have the device. Once it is sold or thrown away, set the state to **disposed of**; the receipt's retention period starts then.",
                    "For devices that matter in an emergency, such as the NAS, also create a **Device** under **Digital** and link it under **Device for emergencies (myLife)**. Only that entry goes to myLife.",
                ]),

            new("suche", "Searching", Icons.Material.Outlined.Search,
                "Everyone",
                "Search finds entries and documents: in titles, all fields, notes, document names and the recognised text of scans, photos and PDFs.",
                [
                    "Type into the search box at the top right and press Enter, or open **Search** in the sidebar.",
                    "Filter the results if needed: **Area**, **Document type**, **Tax year**, **Tax category**.",
                    "Click a result. Documents lead to their entry or into the inbox.",
                ],
                [
                    "Parts of numbers are enough, such as the last digits of an IBAN. Small typos and plural or singular do not matter.",
                    "A document number such as **D-000123** (or just D123) finds exactly that document.",
                    "Search does not find other people's private entries.",
                    "The address contains the term and the filters, so a search can be saved as a bookmark.",
                ],
                "search", "Search"),
        ]),

        new("posteingang", "Inbox",
            "Uploading, photographing, scanning, sending by email and assigning.",
        [
            new("posteingang", "Using the inbox", Icons.Material.Outlined.Inbox,
                "Members",
                "Everything not yet assigned to an entry waits in the inbox. There is a **private** inbox per person and one for the **household**.",
                [
                    "Open **Inbox**. On the left is the list with source and date received, on the right the preview.",
                    "Choose **Upload** and pick files. With the switch **Into the household inbox** turned on, they go straight to the household.",
                    "Pass a document on with **Give to the household**; other members can take it with **Take it over**.",
                    "What is not needed, **Discard**. Under **Trash** you can **Restore** it for 30 days.",
                ],
                [
                    "If a document stays for more than a week, the task **Work through the inbox** appears.",
                    "A Markdown file (.md) becomes a chapter document when uploaded.",
                    "Guests have no inbox.",
                ],
                "inbox", "Inbox"),

            new("zuordnen", "Assigning a document", Icons.Material.Outlined.AssignmentTurnedIn,
                "Members",
                "Assigning means attaching the document to one or more entries, with document type and date, and creating a task right away if needed.",
                [
                    "Select the document in the inbox.",
                    "Check the **Title**, **Document type** and **Document date**. If **In the text:** appears below, one click takes over a date found in the document.",
                    "Under **Entries**, choose at least one entry: type part of the name and tick it in the list. The list is grouped by type and stays open while you tick, so you can choose several at once. Clicking one of the **Suggestions:** takes it over.",
                    "If it is relevant for taxes, turn on **Relevant for taxes**. For payroll tax certificates or donation receipts, and when an inbox rule suggests a tax category, this is already done and the tax year is filled in.",
                    "Optionally **Create a task for it**: **What needs to be done?** and **Due on**.",
                    "**Assign**.",
                ],
                [
                    "Suggestions come from policy numbers, IBANs and other numbers found in the text of the document.",
                    "Entries from an **inbox rule** appear among the suggestions with \"rule …\" and are already ticked. If one does not fit, just untick it.",
                    "To write a reply, create one in the inbox with **New document** and assign it later.",
                    "What rules have filed by themselves is listed in the inbox under **Assigned automatically** for 30 days. **Back to the inbox** undoes it.",
                ]),

            new("analysieren", "Analysing a document again", Icons.Material.Outlined.AutoAwesome,
                "Members",
                "Analysing again applies the inbox rules once more, for instance after adding a rule or when text recognition had failed.",
                [
                    "Select the document in the inbox, or open the document's menu on the entry.",
                    "Choose **Analyse again**. For several documents, turn on **Select** first and tick them.",
                ],
                [
                    "On assigned documents, rules overwrite the title, document type and tax category without asking. An existing date and tax year stay.",
                    "Entries are only added, and only by rules with **Assign automatically**.",
                    "If the text is missing, myDocs recognises it first; the rules apply afterwards.",
                ]),

            new("kamera", "Capturing with the camera", Icons.Material.Outlined.PhotoCamera,
                "Members, on a phone",
                "With the camera you photograph a letter page by page. myDocs turns it into a PDF, straightens the pages and recognises the text.",
                [
                    "Open **Inbox → Camera**.",
                    "**Take a photo** of each page, as straight and bright as possible. On a computer, **Choose photos** takes several images at once.",
                    "If needed, **Move up** or **Move down** pages, rotate them or **Crop** the edges.",
                    "**… pages as PDF into the inbox**.",
                ],
                [
                    "The document is first called \"Camera …\" and can be renamed when you assign it.",
                ],
                "inbox/camera", "Camera"),

            new("scanner", "Scanning with the scanner", Icons.Material.Outlined.Scanner,
                "Members; setting up: administrators",
                "The scanner saves scans to a folder on the Synology. myDocs collects them into the inbox every 30 seconds and deletes them there.",
                [
                    "On the scanner, choose the household destination: the scan then lands in the **household inbox**.",
                    "Or your own destination, named like your login address: then it lands in your **private** inbox.",
                    "Within a minute at the latest, the scan appears in the inbox with the source \"Scanner\".",
                ],
                [
                    "PDF and images (JPEG, PNG, TIFF) are taken over. Other files go into the subfolder `_fehler`.",
                    "Multi-page scans arrive as one document.",
                    "How to set up the folder is described in `docs/betrieb/installation.md`, section 6b.",
                ]),

            new("mail-eingang", "Sending by email", Icons.Material.Outlined.ForwardToInbox,
                "Members; setting up: administrators",
                "Invoices and letters that arrive by email are forwarded to the myDocs mailbox. Attachments land in your private inbox.",
                [
                    "Open **Account → Notifications**. Under **Incoming mail** you find the address to forward to.",
                    "Under **Further sender addresses**, enter more addresses of your own, one per line, and **Save**.",
                    "Forward an email with an attachment to this address. Within 2 minutes at the latest the attachment is in the inbox, with sender and subject.",
                ],
                [
                    "Only emails from your login address and your further addresses that pass the sender check are accepted. Rejected emails appear in your log with the reason.",
                    "An email without attachments becomes a document itself. With **Always keep the mail text as a document, also with attachments**, the text always comes along.",
                    "myDocs does not accept ZIP and HTML attachments.",
                ],
                "account/notifications", "Notifications"),
        ]),

        new("vorgaenge", "Tasks and follow-ups",
            "Reviews, deadlines, to-dos, postponing and reminders.",
        [
            new("vorgaenge", "Working with tasks", Icons.Material.Outlined.TaskAlt,
                "Members",
                "A task says what needs doing, by when and who is in charge. It can concern one or more entries.",
                [
                    "Open **Tasks**. At the top, switch between **Mine** and **Household**; **Archive** lists completed ones, **Trash** discarded ones.",
                    "**New task**: **What needs doing?**, **Due**, **Responsible**, the entries concerned and, if needed, **Important**.",
                    "Open a task and set its status: **Start**, **Waiting for others** with **Follow up on**, or **Complete**.",
                    "Leave notes for the others under **Comments**.",
                ],
                [
                    "Completing reviews and deadlines needs an **Outcome**: checked, unchanged, changed, cancelled or replaced.",
                    "The entry lists all tasks concerning it under **Tasks**; you can create a new one there too.",
                    "**Discard** closes a task that no longer applies; **Reopen** brings it back.",
                ],
                "tasks", "Tasks"),

            new("pruefung", "The regular review", Icons.Material.Outlined.FactCheck,
                "Members",
                "Every type has a review rule, such as every 12 months. When it is due, the task **Check whether everything is still correct** appears for the person in charge.",
                [
                    "On the entry, **Review** shows **Last reviewed** and **Next review**.",
                    "**Review now** creates the review straight away.",
                    "Go through the entry, change it if needed and **Complete** the task with an outcome.",
                    "Under **Own rule** you can change the review for this entry: **Review every … months** or **Next review fixed on**.",
                ],
                [
                    "Empty means the rule of the type. 0 means no regular review.",
                    "If a review is long overdue, myLife shows after the sync that the data has not been checked since a given date.",
                ]),

            new("fristen", "Deadlines", Icons.Material.Outlined.Timer,
                "Members",
                "From fields such as main renewal date, notice period, expiry date or warranty end, myDocs works out deadlines and creates tasks in good time.",
                [
                    "Fill in the fields for the deadline on the entry, such as the main renewal date and notice period of an insurance policy.",
                    "myDocs checks the rules regularly; within 15 minutes at the latest the deadline appears under **Tasks**.",
                    "Complete the task in time with an outcome, such as \"cancelled\" or \"checked, unchanged\".",
                ],
                [
                    "Deadlines include **Cancel or renew?**, **Renew or replace?** for identity documents, **Warranty ends soon: check the item and report defects** four weeks beforehand and **Loan ends: arrange what comes next**.",
                    "A tax year creates **File the tax return** and, after the assessment, **Check the tax assessment: objection period ends**.",
                    "The overview shows all deadlines in the next 90 days.",
                ]),

            new("wiedervorlage-datei", "Follow-up for a file", Icons.Material.Outlined.NotificationAdd,
                "Everyone",
                "Every file can have a follow-up, even in the inbox. On the chosen day myDocs creates a task that reminds you of the file.",
                [
                    "Choose **Follow-up** in the menu of the file or in the preview. In the inbox the **Follow-up** switch is part of the form.",
                    "Choose the date or use a quick choice such as **1 month**. If you like, set **Repeat every … months**, a person in charge and a **Note**.",
                    "Save. On that day the task appears under **Tasks** and on the overview, and in the daily summary.",
                    "**Complete** the task. No result is needed. If it repeats, myDocs plans the next date right away.",
                ],
                [
                    "The rhythm counts from the planned day, not from the day you complete it. **Discard** only skips this date.",
                    "A new date on the file discards the open task. **Remove follow-up** also ends the repetition.",
                    "Whoever may edit the file may set and change it; the person in charge may complete it too. Only people who can see the file see the task.",
                    "For several files at once: **Select**, then **Follow-up**. Existing ones are replaced.",
                    "All planned ones are at the bottom of the **Tasks** page. You can add them to the **calendar subscription**, then with the title of the file.",
                    "In the archive the follow-up stays active, in the trash it rests.",
                ]),

            new("zurueckstellen", "Postponing and escalation", Icons.Material.Outlined.Snooze,
                "Members",
                "If a task cannot be done right now, you postpone it. If it is left lying, it becomes more urgent step by step.",
                [
                    "Open the task and choose **Postpone**.",
                    "Choose **Due again on** at most 30 days later and give a reason under **Why?**.",
                    "Confirm. The reason then appears in the comments, and the task counts how often it was postponed.",
                ],
                [
                    "After 7 days the task shows \"due for 7 days\", after 14 days \"household informed\": then an email goes to every member who may see it.",
                    "If you are waiting for a reply, **Waiting for others** with a date is better than postponing.",
                ]),

            new("benachrichtigungen", "Setting up notifications", Icons.Material.Outlined.NotificationsActive,
                "Everyone",
                "Once a day myDocs sends a **summary**: your overdue tasks, what is due in the next 7 days and what has been lying with others for more than a week.",
                [
                    "Open **Account → Notifications**.",
                    "Turn **Send summary** on or off and choose the **Time**.",
                    "Choose the **Language of emails**.",
                    "Optionally enter a **Topic** for ntfy push messages, ideally with **Random**, and subscribe to it in the ntfy app.",
                    "**Save** or **Save and test**.",
                ],
                [
                    "After saving, the note at the bottom of the page says where emails and push messages go, and why nothing arrives if that is the case.",
                    "Without tasks due, no summary is sent.",
                    "Push messages contain only numbers, no titles.",
                    "If the administrator has set up neither email nor ntfy, the page says so.",
                ],
                "account/notifications", "Notifications"),
        ]),

        new("auswertungen", "Overview, payments, taxes and clean up",
            "Making use of the records and keeping them small.",
        [
            new("uebersicht", "The overview", Icons.Material.Outlined.Dashboard,
                "Everyone",
                "The overview is the start page: what is due, which deadlines are coming, what goes out regularly, what is in the inbox and how complete the records are.",
                [
                    "Open **Overview**.",
                    "At the top, choose **Mine** or **Household**. \"Mine\" shows what you are in charge of and what belongs to you.",
                    "Click a task, a deadline or a document to open it.",
                ],
                [
                    "**State of the records** lists entries with missing details, entries not reviewed for more than 12 months and what is waiting for the sync with myLife.",
                ],
                "./", "Overview"),

            new("zahlungen", "Keeping an eye on payments", Icons.Material.Outlined.Payments,
                "Everyone",
                "**Payments** shows all regular premiums from insurance policies, contracts, loans and cards that are still running, per month and per year.",
                [
                    "Open **Payments** and choose **Mine** or **Household**.",
                    "Under **Group by**, choose **Area**, **Account** or **Person in charge**.",
                    "**Cancelled only** shows what goes away per month after cancellations.",
                    "**Months** shows for 12 months what is paid when, by when you can cancel and which contracts end.",
                ],
                [
                    "Per month is a twelfth of the yearly total. Payments without a frequency are listed but not counted in the totals.",
                    "Cancelled contracts keep running until their date, marked as cancelled.",
                ],
                "payments", "Payments"),

            new("steuern", "Collecting tax documents", Icons.Material.Outlined.RequestQuote,
                "Everyone; marking: members",
                "The **Taxes** page collects all tax-relevant documents of a year from every area, by category, such as medical expenses or tradespeople and household services.",
                [
                    "Open **Taxes** and choose the tax year.",
                    "**Suggestions** lists documents that look tax-relevant by type and text: **Accept** marks them, **Not for taxes** stops the suggestion from coming back.",
                    "**Entries of the year** lists invoices and medical bills with their amounts.",
                    "**Download as ZIP**: one numbered folder per category and an overview as CSV for Excel.",
                ],
                [
                    "A document counts if it has a tax year itself or sits on an invoice or medical bill that is tax-relevant for that year (\"via the entry\").",
                    "Other people's private documents do not appear.",
                    "The desktop client has no ZIP export.",
                ],
                "taxes", "Taxes"),

            new("steuerjahr", "Keeping a tax year", Icons.Material.Outlined.Calculate,
                "Members",
                "A **Tax year** entry in the area \"Income, pension & taxes\" records the filing deadline, filing, assessment and objection period of a year.",
                [
                    "In the area **Income, pension & taxes**, choose **New** and **Tax year**.",
                    "Enter the year and the **filing deadline**. This creates the task **File the tax return**.",
                    "After filing, enter the filing date; after the assessment, the end of the objection period.",
                    "Attach the assessment with the document type **Official notice**.",
                ],
                [
                    "The state runs from \"in progress\" through \"filed\" and \"assessed\" to \"final\".",
                ]),

            new("aufraeumen", "Cleaning up by retention periods", Icons.Material.Outlined.CleaningServices,
                "Members",
                "For every document type myDocs suggests how long to keep it, such as invoices for 2 years from the end of the year or statements for 10 years. **Clean up** shows what has expired. myDocs never deletes anything by itself.",
                [
                    "Open **Clean up**. Each document shows its **Rule** and **Keep until**.",
                    "**Move to trash** if it can go.",
                    "**1 more year** or **Keep permanently** if you still need it.",
                ],
                [
                    "When there is something to clean up, the task **Clean up** appears with a link to the page; it closes once the list is empty.",
                    "Policies and contracts only count from the end of their entry; certificates, payslips and medical reports are kept permanently.",
                    "Administrators set the name and period of each type under **Administration → Document types**, add their own types and deactivate those not needed. A new period also applies to existing documents; myDocs first shows how many become due. A deactivated type stays on its documents.",
                ],
                "cleanup", "Clean up"),
        ]),

        new("schreiben", "Templates and your own documents",
            "New documents from templates, chapter documents in the editor and PDF in your own design.",
        [
            new("neues-dokument", "Creating a new document", Icons.Material.Outlined.PostAdd,
                "Members",
                "**New document** creates a document from a template: blank, as a letter with sender and recipient, or as a chapter document with an outline.",
                [
                    "On the entry, choose **New document** under **Documents**, or in the **Inbox**.",
                    "Choose the **Template**, such as \"Blank Word document\", \"Cancellation (letter)\" or a template of your own.",
                    "For letters, choose the **Sender**, the **Recipient from contacts** and the **Subject**.",
                    "Check the **Title** and **Document type** and choose **Create**.",
                ],
                [
                    "myDocs fills in placeholders such as `{{Eintrag.policyNumber}}` or `{{Empfänger.Adresse}}` when creating.",
                    "In the desktop client, an Office file opens straight away for editing; a chapter document opens in the editor.",
                    "Which formats appear is set by the administrator under **Administration → Formats**.",
                ]),


            new("office-im-browser", "Editing Office files from the browser", Icons.Material.Outlined.EditNote,
                "Members, in the browser",
                "Without the desktop client, **Edit in Word** (or Excel, PowerPoint) opens an Office document straight from myDocs. Word saves back to myDocs, and every save is a new version. Meanwhile others see “Being edited by …”.",
                [
                    "Click the pencil icon **Edit in Word** on the document and confirm the browser's question whether Word may be opened.",
                    "Make your changes in Word and **Save**. The file stays in myDocs; nothing ends up in the downloads folder.",
                    "Close Word when you are done. That releases the document.",
                ],
                [
                    "With **LibreOffice**, use the document menu: **Edit in LibreOffice**. For other programs, **Copy address for editing** copies the address, which you can enter there via **File → Open**.",
                    "The address is only valid for you and only for this document, until 24 hours after its last use. **Release lock** ends it right away. Do not pass it on.",
                    "If editing does not work, for example because Office on the Mac refuses the connection: check the file out with **Edit** in the desktop client, which is the more reliable way.",
                    "If someone changed the document in the meantime, a conflict document is created next to it, as with check-out.",
                    "The desktop client does not show this button; there **Edit** checks the file out.",
                ]),
            new("kapiteldokument", "Editing a chapter document", Icons.Material.Outlined.EditNote,
                "Members",
                "You write chapter documents in the browser: an outline of chapters with text, tables, images, footnotes and references. They are stored as Markdown and output as PDF or Word.",
                [
                    "On the document, choose **Edit in the editor**. The **Outline** is on the left, the text on the right.",
                    "Add chapters with **Chapter after this one** and **Subchapter**, and arrange them with **Indent**, **Outdent**, **Move up** and **Move down**.",
                    "Format in the toolbar, **Insert table (3 × 3)**, **Insert image** with a caption, add a **Footnote** or a **Reference to a chapter …**, a bookmark, a document or an entry.",
                    "Your work in progress is saved as you go (\"Unsaved changes since …\").",
                    "**Save version** with a note under **What has changed?**. This creates a new version.",
                ],
                [
                    "While you edit, the document is locked for others. Closing the editor releases the lock; your work in progress stays.",
                    "**Discard changes** goes back to the last version; you bring an older version back as work in progress with **Bring back version …**.",
                    "On narrow screens you can only read.",
                    "Images are PNG or JPEG up to 5 MB.",
                ]),

            new("pdf", "PDF and Word from a chapter document", Icons.Material.Outlined.PictureAsPdf,
                "Members",
                "A chapter document becomes a PDF in the design of a layout template: with cover page, table of contents, numbered chapters, header and footer, related documents and a change log.",
                [
                    "In the editor, open **PDF settings**: **Layout template**, **Table of contents**, **Cover page**, **Number chapters**, **Related documents at the end** and more. \"as inherited\" takes the setting from the template.",
                    "**Preview (PDF)** shows your work in progress with a \"draft\" watermark.",
                    "After **Save version**, choose **Download as PDF** or **Download as Word** in the document menu (⋮).",
                    "**File the PDF as a document of its own** puts the PDF on the same entry as a fixed document.",
                ],
                [
                    "A version remembers the version of the layout template. A new logo appears only in the next version or with **Recreate the PDF with the current template**.",
                    "**Letter (DIN 5008)** lays out address, date and subject like a business letter; chapters are then only sections.",
                    "Related documents come from the references to documents, with number, title and date. In Markdown, a reference also works by number: `[[dokument:D-000123|Text]]`.",
                    "The placeholder `{{Dokumentnummer}}` shows the document's number, for example on the cover page or in the footer of a layout template.",
                ]),

            new("vorlagen", "Managing templates", Icons.Material.Outlined.FileCopy,
                "Members",
                "**Templates** holds **File templates** (Word, Excel and other formats), **Chapter templates** (a framework for chapter documents as .md) and **Layout templates** (the PDF design).",
                [
                    "Open **Templates** and choose the tab.",
                    "**Upload template**, pick the file and enter a **Name** and **Description**.",
                    "For file templates choose the **Document type when creating**, such as \"Cancellation\"; for chapter templates the **Layout template**.",
                    "Choose **For the whole household** or **Private** and save.",
                ],
                [
                    "Placeholders in file templates go in double curly brackets, such as `{{Empfänger.Adresse}}` or `{{Eintrag.policyNumber}}`. myDocs names unknown placeholders when uploading.",
                    "Templates with macros are not allowed.",
                    "Change the name, description and document type with **Edit name and details** (pencil) in the template's row.",
                    "Change the content with **Edit content** (chapter and text templates) or **Edit in Word** in the browser. Or upload a revised file. Every save is a new version; under **Versions** you bring back an earlier one.",
                    "Built-in templates such as \"Documentation\", \"Minutes\", \"Cancellation (letter)\" and \"Power of attorney\" are changed the same way. They cannot be deleted, but you can **Hide** them and **Reset to the built-in version**.",
                    "Deleting does not change existing documents.",
                ],
                "templates", "Templates"),

            new("layoutvorlage", "A layout template for the PDF", Icons.Material.Outlined.Palette,
                "Members",
                "A layout template is a Word file (.dotx or .docx) with logo, header and footer and styles. The text goes where `{{Inhalt}}` stands; everything before it becomes the cover page.",
                [
                    "Build the template in Word, embed the fonts in the file and put `{{Inhalt}}` where the text should begin.",
                    "**Templates → Layout templates → Upload template**.",
                    "Read the messages of the check, such as missing styles that myDocs adds or fonts that are replaced.",
                    "**View sample PDF**.",
                    "For a revised version, choose **Edit in Word** or **Upload new version** in the template's row.",
                ],
                [
                    "The administrator chooses the **Default layout template** for all chapter documents under **Administration → PDF**.",
                    "The check needs the worker; if it cannot be reached, the message says so.",
                ],
                "templates", "Templates"),

            new("markdown", "Taking over a Markdown file", Icons.Material.Outlined.Code,
                "Members",
                "An existing .md file, for example from another program, becomes a chapter document when uploaded. Version 1 remains the original file.",
                [
                    "Upload the .md file into the inbox or onto an entry.",
                    "Open the document: the headings have become chapters.",
                    "What was lost in the takeover is shown at the top of the editor, such as front matter, HTML or images from other servers.",
                    "Insert missing images in the editor and choose **Save version**.",
                ],
                [
                    "Embedded images, tables and footnotes are kept. Headings deeper than level 4 become bold text.",
                ]),
        ]),

        new("desktop", "Desktop client",
            "Connecting, editing Office files, inbox folder and devices.",
        [
            new("desktop-verbinden", "Connecting the desktop client", Icons.Material.Outlined.Computer,
                "Everyone",
                "The desktop client runs on Windows, macOS and Linux. It signs in through the browser and keeps the login in the system's key store.",
                [
                    "Download the installer for your system from the release and run it: Windows `myDocs-win-x64-Setup.exe` (at SmartScreen, **More info → Run anyway**), macOS `myDocs-osx-arm64-Setup.pkg` or `-osx-x64-` (at the warning, **System Settings → Privacy & Security → Open Anyway**), on Linux make the `.AppImage` executable and start it.",
                    "Start the client, enter the **Address** of your instance, such as `https://mydocs.example.org`, and choose **Sign in in the browser**.",
                    "Log in in the browser and, at **Sign in a device**, choose **Allow**, but only if you have just started the client yourself.",
                    "Back in the client, the overview appears.",
                ],
                [
                    "The packages are not signed, which is why Windows and macOS warn during installation.",
                    "The client **updates itself**, to the version running on your server: it downloads it in the background and offers **Restart now**; otherwise it arrives on the next start.",
                    "**Log out** in the client revokes the device.",
                    "The detailed instructions are in `docs/betrieb/desktop.md`.",
                ]),

            new("office-bearbeiten", "Editing Office files", Icons.Material.Outlined.FileOpen,
                "Members, in the desktop client",
                "With **Edit** you check out a file: it opens in Word, Excel or the matching app, and every save becomes a new version. Meanwhile, others cannot change it.",
                [
                    "Choose **Edit** (pencil icon) on the document. The file opens in the default app.",
                    "Change and save. A notification confirms that a new version was uploaded.",
                    "When you have finished, choose **Done: check in** in the document menu or under **Being edited**.",
                ],
                [
                    "You can keep working without a connection; the change is uploaded as soon as myDocs can be reached, even after a restart.",
                    "If someone has changed the document in the meantime, nothing is overwritten: your version sits next to it as a conflict document.",
                    "The lock expires after 24 hours without a sign of life. Whoever holds it, and every administrator, can also release it in the browser with **Release lock**.",
                    "**Download** opens a file read-only.",
                ]),

            new("eingangsordner", "Watching an inbox folder", Icons.Material.Outlined.FolderSpecial,
                "Members, in the desktop client",
                "The client can watch a folder on the computer, such as the target folder of your scanning software. Whatever is saved there goes into your inbox.",
                [
                    "Open **Inbox** and choose **Choose folder**.",
                    "Put a file into the folder. After a few seconds it is in the inbox.",
                    "The uploaded file then sits in the subfolder `hochgeladen`.",
                ],
                [
                    "The folder is watched only while the client is running. **Turn off** stops it.",
                    "You can also simply drag files onto the drop zone of an entry.",
                ],
                "inbox", "Inbox"),

            new("offline-lesen", "Reading entries offline", Icons.Material.Outlined.OfflinePin,
                "Everyone, in the desktop client",
                "On the road without a connection to the Synology: entries you make available offline on this computer can still be read with their data sheet and documents.",
                [
                    "Open an entry in the client and click the **Available offline** icon at the top. The data sheet and the current version of every document are loaded right away.",
                    "**Available offline** in the sidebar lists all marked entries with size and date; **Update now** fetches new versions immediately.",
                    "Without a connection the client shows the **offline page** instead: entries with a filter on the left, data sheet and documents on the right. **Open** shows a document read-only in the default app.",
                    "**Try again** goes back as soon as the Synology can be reached again.",
                ],
                [
                    "The copies are stored encrypted on the computer; the key is kept in the system's key store, like the sign-in. Opened documents sit decrypted in the `open` folder for a short time and are removed at the next start.",
                    "The client updates every hour while it is running. If you may no longer see an entry, or it is deleted, the offline copy goes at the next update too.",
                    "Nothing can be changed offline. You can still edit checked-out files; they are uploaded once the connection is back.",
                    "**Sign out** or revoking the device deletes all offline copies.",
                    "The log records loading a copy as opening, marked “(offline)”.",
                ],
                "desktop/offline", "Available offline"),

            new("geraete", "Managing devices", Icons.Material.Outlined.Devices,
                "Everyone",
                "**Devices** lists all desktop clients you have connected, with the date they were connected, when they were last active and the address they last used.",
                [
                    "Open **Account → Devices**. In the client, your own computer is marked **This device**.",
                    "For a device you no longer use or that is gone, click the **Revoke** icon at the end of the row and confirm.",
                ],
                [
                    "A revoked device loses access at once and shows the connect page again. Files checked out on it stay locked until the lock is released.",
                    "If you revoke **This device**, the client you are working in signs out immediately.",
                    "To add another computer, connect the client there; the guide is linked at the bottom of the page.",
                ],
                "account/devices", "Devices"),
        ]),

        new("mylife", "Sync with myLife",
            "What myLife takes over from myDocs and how the connection is made.",
        [
            new("mylife-verbinden", "Connecting to myLife", Icons.Material.Outlined.Link,
                "Everyone with an account in myLife",
                "With a **token**, myLife fetches from myDocs what is needed in an emergency and encrypts it in the browser. The token only allows reading these entries.",
                [
                    "Open **Account → myLife**.",
                    "**Connect to myLife**. The token is shown only now.",
                    "**Open in myLife**. After unlocking, myLife asks whether it should connect to myDocs.",
                    "In myLife, under **Sync with myDocs**, review the changes and choose **Take over encrypted**.",
                ],
                [
                    "If the address of myLife is not configured, paste the address and token into myLife under \"Sync with myDocs\" by hand.",
                    "In myLife, entries taken over are marked as maintained in myDocs; you can add wishes and notes there.",
                    "Afterwards the **myLife** page in myDocs shows whether myLife is up to date.",
                ],
                "account/mylife", "myLife"),

            new("mylife-umfang", "Deciding what goes to myLife", Icons.Material.Outlined.Checklist,
                "Everyone",
                "Your own entries and the household entries you are in charge of go to myLife. The **myLife** page lists them under \"What goes to myLife\".",
                [
                    "On the entry, turn **Keep in myLife** on or off.",
                    "To send a document along: in the document menu (⋮), choose **Copy to myLife**. It then shows \"Copied to myLife\".",
                    "Take over the next sync in myLife.",
                ],
                [
                    "Purchases, invoices, health, taxes, and tech and network always stay in myDocs.",
                    "Documents go only up to 25 MB.",
                    "References to entries that do not go along are dropped in myLife; storage places come along.",
                    "If changes wait 30 days, the task **Sync myLife** appears.",
                ],
                "account/mylife", "myLife"),

            new("mylife-trennen", "Disconnecting or renewing the connection", Icons.Material.Outlined.LinkOff,
                "Everyone",
                "The token can be disconnected at any time. Whatever is already in myLife stays there.",
                [
                    "Open **Account → myLife**.",
                    "Choose **Disconnect** and confirm, or **New token** if the old one should stop working.",
                    "Enter a new token in myLife under **Sync with myDocs**.",
                ],
                [
                    "After disconnecting, myLife reports that the token is no longer valid.",
                    "myLife should have a **myDocs recovery** entry: where the 24 words of the master key and the backup key are kept.",
                ],
                "account/mylife", "myLife"),
        ]),

        new(AdministrationPart, "Administration",
            "For administrators: installation, users, settings, inbox rules, document types, backup, master key and updates.",
        [
            new("installation", "Installing myDocs", Icons.Material.Outlined.Dns,
                "Operator of the instance",
                "myDocs is self-hosted with Docker Compose: the app, a worker for text recognition and previews, and a PostgreSQL database. In front of it, a reverse proxy provides HTTPS, such as Nginx Proxy Manager on a Synology.",
                [
                    "Create a project folder `mydocs` next to the one for myLife and put `docker-compose.yml` and `.env.example` from the repository into it; rename `.env.example` to `.env`.",
                    "In `.env`, set at least `POSTGRES_PASSWORD`, `MYDOCS_PORT` and `MYDOCS_BACKUP_KEY`. Print the backup key and keep it away from the NAS.",
                    "Hand the folder `data/app` over to the user with UID 1654.",
                    "Start the project, for example in Container Manager. `/health/ready` then returns `Healthy`.",
                    "In the reverse proxy, route the domain with a Let's Encrypt certificate to the app's port and add `client_max_body_size 110m;`.",
                    "Open the address and go through **Setup**.",
                ],
                [
                    "The detailed instructions are in `docs/betrieb/installation.md`, the acceptance checklist in `docs/betrieb/abnahme.md`.",
                    "Together, the three containers need up to 2.5 GB of memory.",
                ]),

            new("benutzer", "Managing users", Icons.Material.Outlined.People,
                "Administrators",
                "Only administrators create accounts. Every new account gets an **activation link** that you pass on yourself; if email is set up, it is also sent by email.",
                [
                    "Open **Administration → Users**.",
                    "**Create account**: name, email address, **Role in the household** (member or guest) and, if needed, **Administrator**.",
                    "Take the **activation link** with **Copy link** and pass it on by a safe route.",
                    "Under **Actions** for each account: **Edit**, **Lock** and **Unlock**, **Reset access**.",
                ],
                [
                    "**Reset access** deletes the password, second factor and passkeys and ends all sessions; then there is a new activation link. Only do this if you are sure the person is who they say they are.",
                    "Your own account can be neither locked nor downgraded. There must always be an active administrator.",
                    "Locked accounts are logged out within a minute.",
                ],
                "admin?tab=users", "Users"),

            new("einstellungen", "Setting up email, push and incoming mail", Icons.Material.Outlined.Email,
                "Administrators",
                "myDocs sends emails for activation links, summaries and overdue tasks. Incoming mail collects forwarded invoices from a mailbox of its own.",
                [
                    "Open **Administration**.",
                    "On the **General** tab, enter the **Address of myDocs**, such as `https://mydocs.example.org`.",
                    "On the **Email** tab, enter the SMTP server, port, encryption, user name, password, sender address and sender name, then **Save and send me a test email**.",
                    "Optionally, on the **ntfy** tab, the server and access token, then **Save and test**.",
                    "Optionally, on the **Mail intake** tab, the server, user name, password, folder and the **Checking mail server (authserv-id)**, then **Save and test the mailbox**.",
                ],
                [
                    "Use an SMTP account and a mailbox just for myDocs, separate from myLife.",
                    "Stored passwords show as stored. Leaving the field empty keeps them.",
                    "**General** holds the largest file size (at most 100 MB), **Backup** the time and generations of the backup. **Save** below the tabs saves all of these together.",
                ],
                "admin?tab=mail", "Email"),

            new("posteingangsregeln", "Rules for the inbox", Icons.Material.Outlined.Rule,
                "Administrators",
                "Inbox rules take recurring work off your hands. If the payslip arrives every month, a rule sets its title, document type and tax category and suggests the matching entries. If you like, it also assigns the document right away.",
                [
                    "Open **Administration**, choose the **Inbox rules** tab and **New rule**.",
                    "Under **Name**, say what the rule is for, such as \"Payslip\".",
                    "Under **If**, the condition: a **Channel** such as Scanner or Email (empty means all channels), **Keywords** separated by commas, or both. Then choose **All keywords must occur** or **Any keyword is enough**.",
                    "Under **Then**, at least one effect: **Set title**, **Document type**, **Suggest tax category**, **Suggest entries** (tick them in the list, at most 20) and **Move to the inbox of**.",
                    "To have the rule file matching documents without asking, turn on **Assign automatically**. At least one entry must be chosen for that.",
                    "**Save**. If you like, **Apply to the inbox now**. Use the arrows under **Order** to arrange the rules; the **Active** switch turns a rule off for a while.",
                ],
                [
                    "Rules apply on arrival and once more when the text has been recognised. They search the title, email subject, file names and recognised text, ignoring case.",
                    "Title, document type and inbox are set by the first matching rule from the top that specifies them. Entries are suggested by every matching rule, the tax category by the first; the tax year comes from the text or the document date.",
                    "Placeholders in the title stand for the date of arrival: {YYYY} year, {YY} two-digit year, {MM} month, {DD} day, {LASTYEAR} previous year. In 2027, \"Payroll tax certificate {LASTYEAR}\" becomes \"Payroll tax certificate 2026\".",
                    "**Move to the inbox of** only affects documents in the household inbox; private inboxes stay private. Suggested entries are only ticked if the person can see them.",
                    "Documents are only assigned automatically once their text has been recognised. Private documents only go to entries nobody else can see; the others wait in the inbox.",
                    "When assigning automatically, myDocs fills in a missing document date only if the text contains exactly one date.",
                    "What a rule changed appears in the log as \"Inbox rule applied\" with its name. Changing or deleting a rule leaves documents already handled as they are.",
                ],
                "admin?tab=inbox-rules", "Inbox rules"),

            new("dokumentarten", "Document types and retention periods", Icons.Material.Outlined.Category,
                "Administrators",
                "The document type, such as \"Invoice\" or \"Policy\", decides how long a document should be kept. Under **Document types** you adjust names and periods for the whole household, add your own types and hide the ones you do not need.",
                [
                    "Open **Administration** and choose the **Document types** tab. Each type shows its **Retention** and how many **Documents** and **Templates** use it.",
                    "Click a type and change **Name** or **Retention**, such as \"years from the end of the year\" with the number of **Years**, or \"permanently\". **Save**.",
                    "Use **New document type** to add your own, such as \"Service charge statement\".",
                    "In the menu (⋮), **Deactivate** what you do not need. **Reset** brings a changed built-in type back to the name and period it came with.",
                ],
                [
                    "A new period also applies to existing documents. If documents become due as a result, myDocs tells you how many first; **Save anyway** applies the period. Nothing is ever deleted automatically, only by hand under **Clean up**.",
                    "A deactivated type no longer appears in selection lists. Existing documents keep it and its period still applies; inbox rules with this type no longer set it.",
                    "Built-in types cannot be deleted, only deactivated. You can delete your own as long as no document or template uses them.",
                    "A name of your own applies in German and English; if you leave it empty for a built-in type, its translated name applies. The periods are suggestions, not legal advice.",
                ],
                "admin?tab=kinds", "Document types"),

            new("verarbeitung", "Processing, formats and PDF", Icons.Material.Outlined.Memory,
                "Administrators",
                "The worker recognises text in scans and creates previews and PDFs. The tabs of **Administration** show its state and decide which formats and which default layout template apply.",
                [
                    "Open **Administration**.",
                    "On the **Processing** tab, check: \"The worker is ready.\", the number of waiting and failed files and \"The scan folder is being watched.\"",
                    "If something failed, choose **Process failed ones again**.",
                    "On the **Formats** tab, decide which formats appear for \"New document\", or create one of your own with **Add format**.",
                    "On the **PDF** tab, choose the **Default layout template** and the basic settings for the PDF of chapter documents.",
                ],
                [
                    "Without the worker, myDocs stores documents but does not process them; they stay at \"Processing …\" and catch up once it runs.",
                    "The worker has no internet access and no keys.",
                ],
                "admin?tab=processing", "Processing"),

            new("admin-einsicht", "Admin view and full log", Icons.Material.Outlined.Visibility,
                "Administrators",
                "With the **admin view** you also see other people's private entries, read-only, for example in an emergency. The **Full log** shows every event of the instance.",
                [
                    "In the account menu at the top right, choose **Turn on admin view** and confirm. A yellow band shows that it is on.",
                    "Read what is necessary. Changing is not possible.",
                    "End it with the cross in the band or **Turn off admin view**.",
                    "**Administration → Full log** shows logins, failed attempts, user management and all other events.",
                ],
                [
                    "Every access appears in the log of the person concerned as admin view, with your name.",
                    "Reloading or logging out turns the admin view off. It does not show other people's private inbox.",
                    "IP addresses in the log are shortened.",
                ],
                "admin?tab=audit-all", "Full log"),

            new("meldungen", "Alerts to administrators", Icons.Material.Outlined.NotificationImportant,
                "Administrators",
                "So that a failed backup does not only come to light when you need it, myDocs checks every 5 minutes: **backup** (failed or none for 2 days), **email sending** (emails cannot be delivered), **mail intake** (mailbox unreachable for 30 minutes) and **processing** (files failed).",
                [
                    "Set up email sending and, if you like, ntfy on the **Email** and **ntfy** tabs of **Administration**.",
                    "Enter your own ntfy topic under **Account → Notifications** so that alerts also arrive when email sending is broken.",
                    "When an alert comes, click **Look into it** at the top of the app and fix the problem.",
                ],
                [
                    "A new problem is reported right away by email and push to all administrators. The same kind only comes again once it was solved in between, or after 24 hours at the earliest if something new happened.",
                    "As long as a problem persists, myDocs shows administrators a red notice at the top. It disappears by itself once everything works again.",
                    "Rejected emails in mail intake (unknown sender) are not a problem and only appear in the log.",
                    "Alerts name no file names, contents or recipients. Alert and resolution appear in the full log.",
                ],
                "admin?tab=mail", "Email"),

            new("versionen-ausduennen", "Thinning out old versions", Icons.Material.Outlined.AutoDelete,
                "Administrators",
                "Every time a document is saved, especially when editing in the desktop client, a new version is created. So that storage and backups do not grow forever, myDocs can thin out old versions once a day. This is off by default.",
                [
                    "Open the **General** tab in **Administration**.",
                    "Check the periods under **Old versions**: for the first **30 days** every version stays, up to **365 days** the last version of each day, after that the last one of each month.",
                    "**Preview** shows how many versions these periods would remove now.",
                    "Switch on **Thin out old versions** and **Save**. The first run comes with the next emptying of the trash, within a day at the latest.",
                ],
                [
                    "The first version (the original), the current version and versions with a change note always stay.",
                    "Documents kept permanently, checked-out documents, documents in the trash and documents from the editor, whose versions make up the change log, are not thinned out at all.",
                    "The remaining versions keep their numbers, so some numbers are missing in the list. The document's log shows “Old versions thinned out” with the removed numbers.",
                    "What is removed only exists in older backups. The file itself only goes once no other version uses it.",
                ],
                "admin?tab=general", "General"),

            new("sicherung", "Checking and restoring backups", Icons.Material.Outlined.Backup,
                "Administrators, operators",
                "If `MYDOCS_BACKUP_KEY` is set, myDocs saves an encrypted backup every day at 3 am in the folder `data/app/backup`: database, keys and documents.",
                [
                    "Open **Administration** and choose the **Backup** tab.",
                    "Look at **Last backup**, **Next** and any error. **Back up now** creates one straight away.",
                    "Set the time, the number of daily, weekly and monthly backups and **Include documents** on the same tab and **Save**.",
                    "To restore, stop the project and run `docker compose run --rm app restore /data/backup/<file>.mdbak --confirm` over SSH, then start the project.",
                ],
                [
                    "Without the backup key no backup can be restored. Keep it away from the NAS.",
                    "Also back up the whole project folder to a second place, for example with Hyper Backup.",
                    "A restore replaces database, documents and keys completely.",
                    "Over SSH, `docker compose exec app dotnet MyDocs.Server.dll backup` backs up at once, like **Back up now**.",
                ],
                "admin?tab=backup", "Backup"),

            new("hauptschluessel", "Printing the master key", Icons.Material.Outlined.VpnKey,
                "Administrators",
                "All documents are encrypted with the **master key**. **Without it, all documents are lost**, including those in the backups.",
                [
                    "Open **Administration** and choose the **Backup** tab.",
                    "Under **Master key**, enter the code from the authenticator app and choose **Show master key**.",
                    "Print the 24 words with **Print** and choose **Hide**.",
                    "Keep the printout together with the backup key away from the NAS, for example with the emergency folder.",
                ],
                [
                    "Do not photograph it or send it by email. Showing it is recorded in the log.",
                    "If only the key file is missing, `docker compose run --rm app master-key restore \"word1 … word24\" --confirm` writes it back.",
                    "In myLife, the place where the printout is kept belongs in the **myDocs recovery** entry.",
                ],
                "admin?tab=backup", "Backup"),

            new("update", "Installing updates", Icons.Material.Outlined.SystemUpdateAlt,
                "Operators",
                "Updates come as new images for app and worker. Database migrations run automatically on start. The easiest way is the script `tools/update.sh` from the repository.",
                [
                    "Copy the script `tools/update.sh` into the project folder once.",
                    "Over SSH in the project folder, run `sudo sh update.sh` and confirm with `ja`. It first backs up like **Back up now**, shows changes to `docker-compose.yml` and only takes them over when you agree, pulls the new images and waits until myDocs is ready again.",
                    "Log in briefly and check under **Administration** that worker, email and backup show no errors.",
                ],
                [
                    "By hand: under **Administration → Backup**, choose **Back up now**, then run `docker compose pull` and `docker compose up -d` in the project folder, or in Container Manager stop the project, update the images and start it.",
                    "If the `.env` lacks new settings from `.env.example`, the script lists them. The old `docker-compose.yml` stays next to it as a `.bak` file.",
                    "With a fixed version in `MYDOCS_VERSION`, an update only comes when you change the number.",
                    "Migrations only run forwards. Going back needs the old version and the backup from before the update.",
                ]),
        ]),
    ];
}
