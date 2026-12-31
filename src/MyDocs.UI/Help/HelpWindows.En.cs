namespace MyDocs.UI.Help;

/// <summary>Die Hilfe zu jedem Fenster auf Englisch (293): Seiten, Reiter der Einstellungen und Dialoge.</summary>
public static partial class HelpContent
{
    private static HelpWindow[] EnglishWindows() =>
    [
        new("uebersicht", "Overview",
            "Your start page: what needs doing and what state your records are in.",
            [
                ("Mine / Household", "Shows only what you are responsible for, or everything you may see in the household."),
                ("Overdue and this week", "Open tasks by due date. Click one to open it."),
                ("Deadlines in the next 90 days", "Expiry dates and cancellation dates that are coming up."),
                ("Regular payments", "Total per month. The switch shows the price change on last year, **All payments** opens the details."),
                ("Inbox", "How many documents are still waiting to be assigned."),
                ("State of the records", "Entries with missing details, entries not reviewed for a long time and entries waiting for the myLife sync."),
            ]),

        new("suche", "Search",
            "Searches entries and documents, including the recognised text of scans.",
            [
                ("Search field", "Also finds parts of numbers and words with typos. The same field is in the top bar."),
                ("Area, document type, tax year, tax category", "Narrow down the results and can be combined."),
                ("Download", "Fetches the document found as the original file."),
                ("Select", "Shows checkboxes so that you can edit several results together."),
            ]),

        new("vorgaenge", "Tasks",
            "Everything that needs doing: reviews, deadlines and to-dos, created by rules or by hand.",
            [
                ("New", "Creates a task of your own, with a due date and a responsible person."),
                ("Mine / Household", "Only your tasks or all you may see."),
                ("Click a row", "Opens the task to edit, complete or postpone it. Links in the row lead to the page or file concerned."),
                ("Select", "Tick several tasks and change or discard them together."),
                ("Planned follow-ups", "Follow-ups on files that are not due yet."),
            ]),

        new("zahlungen", "Payments",
            "All running payments from insurance policies, contracts, loans and cards, converted to month and year.",
            [
                ("Mine / Household", "Only entries you are responsible for, or all visible ones."),
                ("Group by", "Groups by area, account or responsible person, each with a total."),
                ("Cancelled only", "Shows what has been cancelled and how much that saves per month. The date next to it limits the period."),
                ("Select", "Edit several entries together."),
            ]),

        new("steuern", "Taxes",
            "Collects all documents relevant for taxes, year by year.",
            [
                ("Tax year", "Switches the year."),
                ("Download", "Fetches a single document as the original file."),
                ("Download as ZIP", "All documents of the year in one file, for example for your tax advisor."),
                ("Suggestions", "Documents that look relevant by type and text. **Accept** marks them, **Not for taxes** removes the suggestion."),
                ("Entries of the year", "Entries that belong to this tax year."),
            ]),

        new("in-bearbeitung", "Being edited",
            "Files you are currently editing in the desktop client. Nobody else can change them in the meantime.",
            [
                ("Open", "Opens the file again in its program. Every save goes into the draft."),
                ("Done: check in", "Uploads the latest state and releases the file."),
                ("Discard changes", "Releases the file without taking over anything not yet uploaded."),
                ("Waiting for upload", "The server cannot be reached right now; the client uploads later by itself."),
            ]),

        new("offline", "Available offline",
            "Entries stored encrypted on this computer, readable without a connection.",
            [
                ("Update now", "Fetches the current state from the server."),
                ("Remove offline copy", "Removes the copy from this computer; the entry in myDocs stays."),
            ]),

        new("posteingang", "Inbox",
            "Everything new waits here until you assign it to an entry. The list is on the left, preview and details on the right.",
            [
                ("New", "Creates a document from a template; you can assign it later."),
                ("Camera", "Takes photos of pages and turns them into one PDF."),
                ("Upload", "Uploads one or more files. With **Into the household inbox** all members see them, otherwise only you."),
                ("Download", "Fetches the original file, even if there is no preview."),
                ("Title, document type, date", "What is recorded for the document. Take over dates found in the text with one click."),
                ("Entries", "What the document belongs to, one entry or several. Matching suggestions appear below."),
                ("Create a task for it", "Creates a task while assigning, such as paying the bill."),
                ("Follow-up", "Reminds you of the document while it is here. It is removed when you assign the document."),
                ("Assign", "Files the document with the chosen entries; it leaves the inbox."),
                ("Give to the household / Take it over", "Makes a private document visible to all members, or takes a shared one over to you."),
                ("Discard", "Puts the document in the trash for 30 days, after which it is deleted."),
                ("Assigned automatically", "What inbox rules filed without asking in the last 30 days, with a way back."),
            ]),

        new("kamera", "Capture with the camera",
            "Turns photographed pages into a single PDF in the inbox.",
            [
                ("Take a photo / Choose photos", "Takes a picture of a page or picks existing ones."),
                ("Move up, Move down", "Changes the order of the pages."),
                ("Rotate and crop", "Straightens the page and removes the edges."),
                ("Pages as PDF into the inbox", "Combines all pages and files them."),
            ]),

        new("bereich", "Area",
            "The entries of this area. Click a row to open the entry with its details, documents and tasks.",
            [
                ("New", "Creates an entry. If there are several types, you choose one first."),
                ("Current, Archive, Trash", "Switches between current, finished and deleted entries."),
                ("Filter", "Shows only rows containing the text."),
                ("Column heading", "Click to sort by this column, click again to reverse the order."),
                ("Select", "Shows checkboxes. Ticked entries can be edited or deleted together."),
                ("Rows per page", "This list remembers your choice. The default for all lists is under **Account → Details**."),
            ]),

        new("bereich-vertraege", "Contracts & subscriptions",
            "Running contracts with their next payment and the last day to cancel.",
            [
                ("New", "Creates an entry. If there are several types, you choose one first."),
                ("Import", "Takes over many contracts at once from a CSV file."),
                ("List / Months", "Switches from the list to an overview of what is charged in which month."),
                ("Cancel by", "The last day for notice to arrive. If details are missing, it says **assumed**."),
                ("Current, Archive, Trash", "Active, cancelled and paused contracts are under Current, ended ones in the Archive, deleted ones in the Trash."),
                ("Filter", "Shows only rows containing the text."),
                ("Column heading", "Click to sort by this column, click again to reverse the order."),
                ("Select", "Shows checkboxes. Ticked entries can be edited or deleted together."),
                ("Rows per page", "This list remembers your choice. The default for all lists is under **Account → Details**."),
            ]),

        new("bereich-kontakte", "Contacts & companies",
            "People you need and companies such as insurers, banks and providers. Other entries choose them from this list.",
            [
                ("Contact", "A person, such as your tax advisor or broker. In the **Company** field you choose where they work."),
                ("Company", "Always belongs to the household. If you rename it, its name changes in all linked entries."),
                ("Linked entries", "Shown on the open entry; lists where the contact or company is used."),
                ("New", "Creates an entry. If there are several types, you choose one first."),
                ("Current, Archive, Trash", "Switches between current, finished and deleted entries."),
                ("Filter", "Shows only rows containing the text."),
                ("Column heading", "Click to sort by this column, click again to reverse the order."),
                ("Select", "Shows checkboxes. Ticked entries can be edited or deleted together."),
                ("Rows per page", "This list remembers your choice. The default for all lists is under **Account → Details**."),
            ]),

        new("import", "Import contracts",
            "Takes over contracts from a CSV file with a Name column, up to 2 MB.",
            [
                ("Choose a CSV file", "Drag the file onto the area or click it."),
                ("For all contracts", "Details missing from the file: who the contracts belong to, who is responsible and whether to be reminded to cancel."),
                ("Category and payment account", "Maps the values in the file to a kind of contract and an account in myDocs."),
                ("Continue to review", "Shows all rows. Only ticked ones are imported; use the pencil to change single ones."),
            ]),

        new("eintrag", "Entry",
            "Everything about this entry in one place: details, documents, tasks, comments and changes.",
            [
                ("Edit", "Opens the form with all fields."),
                ("Change state", "Such as cancelled, expired or replaced. myDocs creates matching follow-up tasks."),
                ("Review", "When the entry was last reviewed and when it is due again. **Review now** creates the task right away."),
                ("Linked entries", "All entries that refer to this one, grouped by type. **New** creates another one with this entry already filled in."),
                ("Documents: New / Upload", "Creates a document from a template or uploads files."),
                ("Documents: up arrow", "Replaces a draft with a file. For released documents, scans and PDFs, a new version is added."),
                ("Documents: status", "A **Draft** can be edited, **Released** is read-only. Release, withdraw release, new version and discard draft are in the menu on the row."),
                ("Documents: Download", "Fetches the original file. In the desktop client it goes to your Downloads folder."),
                ("Documents: menu on the row", "Set a follow-up, assign to entries, move, archive, copy to myLife and the **History** of all versions."),
                ("Tasks: New", "Creates a task that belongs to this entry."),
                ("Sharing", "Private entries only: who may read or edit the entry."),
                ("Keep in myLife", "Whether the entry is taken over to myLife when syncing."),
                ("Changes", "Who changed what and when."),
                ("Delete", "Puts the entry in the trash for 30 days."),
            ]),

        new("eintrag-bearbeiten", "Edit entry",
            "The form with the fields of this type. Nothing is saved until you choose **Save**.",
            [
                ("Title", "The name shown for the entry in all lists."),
                ("Belongs to", "The household: everyone sees the entry. A person: only they and those they share it with."),
                ("Responsible", "Who takes care of it and receives its tasks."),
                ("Company or storage place", "Choose from the list. If the company is not listed yet, create it while typing."),
                ("Review every … months", "Empty uses the rule of the type, 0 turns regular reviews off."),
                ("Remind me to cancel", "Creates a task in good time before the last day to cancel."),
            ]),

        new("vorlagen", "Templates",
            "Templates for new documents: files, chapter documents and layouts for PDFs.",
            [
                ("Upload template", "Adds a file of your own as a template, if you like only for you."),
                ("Edit name and details", "Name, description and the document type given to new documents."),
                ("Edit content", "Opens chapter and text templates in the editor, Office files in their program."),
                ("Hide", "Removes the template from the selection without deleting it."),
                ("Reset to the built-in version", "Takes over the version that comes with myDocs."),
                ("View sample PDF", "Shows what a layout looks like in print."),
            ]),

        new("vorlage-bearbeiten", "Edit template",
            "Changes the content of a template. Existing documents stay as they are.",
            [
                ("Save", "Creates a new version of the template."),
                ("Placeholders", "myDocs fills in fields such as `{{Eintrag.policyNumber}}` when a document is created."),
            ]),

        new("kapiteleditor", "Chapter document",
            "Write a document in chapters. **Save** overwrites the draft. A released document is read-only here.",
            [
                ("Outline", "Add, move, indent and delete chapters."),
                ("Toolbar", "Formatting, tables, images, footnotes, references and placeholders. The **?** shows everything Markdown can do, with notation and result."),
                ("Preview (PDF)", "Shows the state in the editor as a PDF with the \"ENTWURF\" (draft) stamp."),
                ("PDF settings", "Layout and, for letters, sender, recipient and subject."),
                ("Save", "Takes your changes over into the draft. myDocs backs up unsaved changes in the background and offers them the next time you open the document."),
                ("Release", "Saves and fixes the version; the stamp in the PDF goes away. Your note appears in the change log of the PDF."),
                ("New version", "Only for released documents: creates the next draft."),
                ("Discard unsaved changes", "Returns to the saved state."),
            ]),

        new("texteditor", "Text file",
            "Edits a text file directly in the browser.",
            [
                ("Download", "Fetches the last saved version of the file."),
                ("Save", "Overwrites the draft. myDocs backs up unsaved changes in the background and offers them the next time you open the file."),
                ("Release", "Saves and fixes the version. After that, continue with **New version**."),
            ]),

        new("haushalt", "Household",
            "All people in the household, including those without an account, such as children.",
            [
                ("New", "Adds a person without an account. Accounts are created by the administrator."),
                ("Pencil", "Changes name, date of birth, address and note. The address is used as the sender in letters."),
                ("Trash icon", "Removes the person. Only an administrator can remove people with an account."),
            ]),

        new("aufraeumen", "Clean up",
            "Documents whose retention period has ended. myDocs never deletes by itself.",
            [
                ("Download", "Fetches the document before you decide."),
                ("1 more year", "Postpones the decision by a year."),
                ("Keep permanently", "The document no longer appears here."),
                ("Move to trash", "Puts the document with all versions in the trash for 30 days, for its other entries too."),
                ("Select", "Decide on several documents at once."),
            ]),

        new("einstellungen", "Settings",
            "Log and trash for everyone; administrators also set up the whole instance here. The help follows the selected tab.",
            [
                ("Tabs", "Each tab has its own settings and its own save button."),
            ]),

        new("einstellungen-allgemein", "General",
            "Basic settings of the instance.",
            [
                ("Address of myDocs", "Needed for links in emails and push messages."),
                ("Largest file (MB)", "myDocs rejects larger files on upload."),
                ("Thin out old versions", "Deletes intermediate versions after the periods you set. The first and current version, released versions and those with a change note always stay."),
                ("Preview", "Shows beforehand how many versions would be removed."),
            ]),

        new("einstellungen-dateinamen", "File names",
            "Defines how myDocs names files.",
            [
                ("Name when downloading", "Also applies when opening and editing, in the tax ZIP and in myLife. Default: entry, title, date."),
                ("Internal name", "Shown in the lists. Entry, entry type and area do not work here."),
                ("Example", "Shows right away what a name looks like with this format."),
                ("Placeholders, formatting", "Everything the format may contain, each with an example."),
                ("Restore default", "Resets both formats; takes effect once you save."),
                ("Save", "If the internal name has changed, renames all existing documents."),
            ]),

        new("einstellungen-mail", "Email",
            "The mailbox myDocs uses to send emails.",
            [
                ("SMTP server, port, encryption", "The details from your mail provider."),
                ("Password", "If left empty, the stored password stays in use."),
                ("Save and send me a test email", "Saves and checks right away whether sending works."),
            ]),

        new("einstellungen-mail-eingang", "Mail intake",
            "A separate mailbox to which members forward invoices and letters.",
            [
                ("IMAP server, user name, folder", "Where myDocs fetches the mails from."),
                ("Checking mail server", "Tells myDocs whose sender check to trust. If empty, the topmost entry in the mail counts."),
                ("Save and test the mailbox", "Saves and shows how many mails are waiting."),
            ]),

        new("einstellungen-posteingangsregeln", "Inbox rules",
            "Rules process new documents by themselves, on arrival and again after text recognition.",
            [
                ("New", "Creates a rule: conditions under **If**, effects under **Then**."),
                ("Order", "Rules apply from top to bottom; move them with the arrows."),
                ("Activate / Deactivate", "Turns a rule off without deleting it."),
                ("Apply to the inbox now", "Applies all rules to your inbox and the household inbox."),
            ]),

        new("einstellungen-ntfy", "ntfy",
            "Push messages to phones through an ntfy server, optional.",
            [
                ("ntfy server and access token", "Address and, if needed, access to the server. Everyone chooses their own topic."),
                ("Save and test", "Sends a message to the test topic."),
            ]),

        new("einstellungen-verarbeitung", "Processing",
            "State of the worker that recognises text and creates previews.",
            [
                ("Worker and scan folder", "Whether both are ready."),
                ("Waiting, done, failed", "How many files are in which state."),
                ("Process failed ones again", "Tries again, for example after an outage."),
            ]),

        new("einstellungen-formate", "Formats",
            "Which formats are offered when creating a new document.",
            [
                ("Switch", "Shows or hides a format in the selection."),
                ("Add format", "Adds a format of your own with extension and name; it is edited in the desktop client."),
            ]),

        new("einstellungen-dokumentarten", "Document types",
            "Names, retention periods and availability of document types for the whole household.",
            [
                ("New", "Creates a document type of your own."),
                ("Click a row", "Changes the name and retention period."),
                ("Deactivate", "Removes the type from the selection lists; existing documents keep it."),
                ("Reset", "Restores name and period of built-in types."),
            ]),

        new("einstellungen-pdf", "PDF",
            "Defaults for PDFs made from chapter documents.",
            [
                ("Default layout template", "Used when neither the template nor the document names a layout."),
                ("Other settings", "Templates and single documents can override them."),
            ]),

        new("einstellungen-sicherung", "Backup",
            "myDocs backs up the database, files and keys every day, encrypted.",
            [
                ("Time", "When the daily backup runs."),
                ("Days, weeks, months to keep", "How many older backups are kept."),
                ("Include documents", "Without this switch, the backup does not contain the files."),
                ("Back up now", "Creates a backup right away, for example before an update."),
                ("Show master key", "After entering a code, shows 24 words to print. Without them or the key on the server, the files cannot be read."),
            ]),

        new("einstellungen-benutzer", "Users",
            "The accounts in the household.",
            [
                ("New", "Creates an account and an activation link to pass on."),
                ("Menu: Edit", "Changes name, role in the household and administrator rights."),
                ("Menu: Lock", "Prevents signing in; entries are kept."),
                ("Menu: Reset access", "For forgotten passwords: creates a new activation link."),
            ]),

        new("einstellungen-protokoll", "Log",
            "What you have done and what others have done with your private entries.",
            [
                ("Filter", "Shows only rows containing the text."),
                ("Column heading", "Sorts by time or person."),
                ("Link in the row", "Opens the entry concerned."),
            ]),

        new("einstellungen-papierkorb", "Trash",
            "Deleted entries and documents, kept for 30 days.",
            [
                ("Restore", "Returns the entry or document to its place."),
                ("Select", "Restore several at once."),
            ]),

        new("einstellungen-gesamtes-protokoll", "Full log",
            "All logged actions of the instance, for administrators only.",
            [
                ("Filter", "Searches for a person, action or entry."),
                ("IP", "The address the action came from."),
            ]),

        new("benachrichtigungen", "Notifications",
            "When and how myDocs reminds you of due tasks.",
            [
                ("Daily summary", "One email a day with what is overdue or coming up. Choose time and language below."),
                ("Topic", "Your topic for push messages. Anyone who knows the name can read along; **Random** suggests a safe one."),
                ("Incoming mail", "The address to forward invoices to, and your permitted sender addresses."),
                ("Save and test", "Saves and sends you a test message."),
            ]),

        new("kalender", "Calendar subscription",
            "Shows contract dates and follow-ups in your calendar app.",
            [
                ("Turn on calendar subscription", "Creates a secret address. It is shown only once; add it to your calendar app as a subscription."),
                ("Choice of dates", "Turn days to cancel, contract ends, payments and follow-ups on or off one by one."),
                ("New address", "Makes the old one invalid, for example if someone else knows it."),
                ("Turn off", "Ends the subscription."),
            ]),

        new("sicherheit", "Security",
            "Password, passkeys and recovery codes of your account.",
            [
                ("Change password", "Signs out other browsers and desktop clients."),
                ("Add passkey", "From then on, after the password a fingerprint, face or PIN replaces the code from the app."),
                ("Last used", "Shows which passkey is still in use. Delete the ones you no longer need."),
                ("Recovery codes", "How many are left. Each works once when the authenticator app is missing."),
            ]),

        new("details", "Details",
            "Your name, your picture and the default for lists.",
            [
                ("Choose picture", "Appears at the top right instead of the account icon, JPEG or PNG."),
                ("Last name and first name", "Change and confirm with **Save**. The email address is changed by the administrator."),
                ("Rows per page", "How many rows lists show, including **All**. Applies to all lists right away; whatever you then choose in a list is remembered for that list."),
            ]),

        new("geraete", "Devices",
            "The desktop clients signed in with your account.",
            [
                ("Revoke", "The device loses access at once, for example after a loss."),
                ("Last active", "Helps you spot old devices."),
                ("Download the desktop client", "Packages for Windows, macOS and Linux, with notes on the first start."),
            ]),

        new("mylife", "myLife",
            "Connects myDocs to myLife. Nothing is taken over until you confirm it in myLife.",
            [
                ("Connect to myLife", "Creates a read-only token and opens myLife."),
                ("New token", "Replaces the old one, which then stops working."),
                ("What goes to myLife", "All entries included in the next sync. Turn off **Keep in myLife** on the entry."),
                ("Disconnect", "myLife receives nothing new; what was taken over stays there."),
            ]),

        new("geraet-anmelden", "Sign in a device",
            "A desktop client wants to sign in with your account.",
            [
                ("Allow", "Only choose this if you have just started the client yourself."),
                ("Deny", "The device gets no access."),
            ]),

        new("anleitungen", "Guides",
            "All guides on one page, grouped by topic.",
            [
                ("Search the guides", "Shows only guides containing all the words."),
                ("Open in the panel on the right", "Opens the guide in the help panel, so that it stays visible while you work."),
            ]),

        new("dialog-preis", "Price",
            "Records a changed amount.",
            [
                ("New price", "Applies from the date; the previous one stays in the history."),
                ("Correction only", "Corrects a typo without adding to the history."),
            ]),

        new("dialog-dokumentart", "Document type",
            "Name and retention period of a document type.",
            [
                ("Name", "Leave empty for built-in types to use the translated name."),
                ("Retention", "In years; 0 means until the entry ends. After that, the document appears under **Clean up**."),
                ("Active", "Whether the type is offered in selection lists."),
            ]),

        new("dialog-zuordnen", "Entries of the document",
            "Sets which entries a document belongs to. It is stored only once.",
            [
                ("Add entry", "Finds and adds more entries."),
                ("Move: From / To", "Takes the document from one entry and files it with another."),
            ]),

        new("dialog-vorgang", "Task",
            "A task with a due date, a responsible person and a note. The buttons to complete or postpone it appear once it has been created.",
            [
                ("Responsible and Due", "Who receives the task and by when. myDocs sends a reminder before it is due."),
                ("Important", "Highlights the task in the lists."),
                ("Concerns", "The entries it is about."),
                ("Complete", "Closes the task. Reviews and deadlines need an outcome."),
                ("Start / Waiting for others", "Shows the others how far it is."),
                ("Postpone", "Moves the due date with a reason, 30 days at most."),
                ("Discard", "Ends the task without an outcome."),
            ]),

        new("dialog-pdf", "PDF settings",
            "Appearance of the PDF and, for letters, the addresses.",
            [
                ("Layout template", "The design; if empty, the default layout template applies."),
                ("Sender and recipient", "Appear in the letterhead, each with an address."),
                ("Subject", "If empty, the title is used; placeholders are allowed."),
            ]),

        new("dialog-zustand", "Change state",
            "Records that something fundamental about the entry has changed.",
            [
                ("New state", "Determines which tasks myDocs creates."),
                ("Replaced by", "Points to the successor, such as the new contract."),
            ]),

        new("dialog-aktivierungslink", "Activation link",
            "With this link, the person sets up their password and second factor.",
            [
                ("Copy link", "Pass it on safely: whoever has it can activate the account."),
            ]),

        new("dialog-dokument", "Document details",
            "Changes the details, not the content of the file.",
            [
                ("Title and document type", "The type also determines how long the document should be kept."),
                ("Relevant for taxes", "Adds the document under **Taxes**, with year and category."),
                ("Note", "Free text that the search also finds."),
            ]),

        new("dialog-person", "Person",
            "Details of a person in the household.",
            [
                ("Address", "Several lines; used as the sender in letters."),
                ("Last name", "If the person has an account, their name changes there too."),
            ]),

        new("dialog-wiedervorlage", "Follow-up",
            "Brings a file back to you on a certain day, when it becomes a task.",
            [
                ("Date and interval", "Once or repeating every few months."),
                ("Responsible and note", "Who receives the task and what needs doing."),
                ("Remove follow-up", "Deletes it; the file stays."),
            ]),

        new("dialog-vorlage", "Template details",
            "What the template is called and what it gives new documents.",
            [
                ("Document type when creating", "Given to new documents automatically."),
                ("For the whole household", "If turned off, only you see the template."),
                ("Layout template", "Design for the PDF."),
            ]),

        new("dialog-regel", "Inbox rule",
            "Says which documents are meant and what happens to them.",
            [
                ("Channel", "Limits the rule, for example to mail or scanner."),
                ("Keywords", "Separated by commas; searched in title, subject, file name and recognised text."),
                ("Set title", "Placeholders such as {YYYY} are filled from the date of arrival."),
                ("Suggest entries", "Preselected when assigning."),
                ("Assign automatically", "Files matching documents without asking. Listed under **Inbox → Assigned automatically**."),
            ]),

        new("dialog-mehrere-eintraege", "Edit several entries",
            "Changes all selected entries at once.",
            [
                ("Checkbox in front of a field", "Only ticked fields change. A ticked field left empty is cleared."),
            ]),

        new("dialog-mehrere-vorgaenge", "Edit several tasks",
            "Changes all selected tasks at once.",
            [
                ("Checkbox in front of a field", "Only ticked fields change. A ticked field left empty is cleared."),
            ]),

        new("dialog-mehrere-dokumente", "Edit several documents",
            "Changes all selected documents at once.",
            [
                ("Checkbox in front of a field", "Only ticked fields change. A ticked field left empty is cleared."),
                ("Assign to entries", "Files all selected documents with the chosen entries."),
            ]),

        new("dialog-benutzer", "User",
            "Details and rights of an account.",
            [
                ("Role in the household", "Members change the shared records, guests only read."),
                ("Administrator", "May create accounts and set up the instance. Private entries of others are visible only through the logged admin view."),
            ]),

        new("dialog-verweis", "Insert reference",
            "Inserts a reference, a bookmark or a placeholder into the text.",
            [
                ("Search", "Finds chapters, figures and bookmarks."),
                ("Number and title", "How the reference appears in the text."),
                ("Placeholder", "The PDF shows the value there, such as the title."),
            ]),

        new("dialog-bild", "Insert image",
            "Adds an image to the chapter.",
            [
                ("Choose image", "PNG or JPEG."),
                ("Caption", "Appears below the image; myDocs assigns the number."),
            ]),

        new("dialog-neues-dokument", "New document",
            "Creates a document from a template.",
            [
                ("Template", "Determines format and content."),
                ("Letter: sender and recipient", "Senders are people in the household, recipients are chosen from the contacts."),
                ("Create", "Creates the document with its placeholders filled in."),
            ]),

        new("dialog-schon-vorhanden", "Already there",
            "The file you are uploading is probably already there.",
            [
                ("Same content", "It is certainly the same file."),
                ("Same file name", "Only the name matches, the content is different."),
                ("Store as new version", "Stores the file as a new version of the document found."),
                ("Upload anyway", "Creates a separate document."),
                ("Do not upload", "Leaves this file out; other selected files follow."),
            ]),

        new("dialog-vorlagenversionen", "Template versions",
            "All saved versions of a template.",
            [
                ("Download", "Fetches exactly this version."),
                ("Restore", "Makes an earlier version the current one again."),
            ]),

        new("dialog-freigabe", "Release",
            "Fixes a version. After that, it is read-only.",
            [
                ("What has changed?", "Optional note for the history and, for chapter documents, for the change log in the PDF."),
                ("Release", "Sets the status to **Released** and removes the \"ENTWURF\" (draft) stamp from the PDF."),
            ]),

        new("dialog-historie", "History",
            "All versions of a document, the latest first.",
            [
                ("Status", "Whether the version is released, by whom and when. Scans and PDFs have no status."),
                ("View", "Shows exactly this version."),
                ("Download", "Fetches exactly this version as the original file."),
            ]),
    ];
}
