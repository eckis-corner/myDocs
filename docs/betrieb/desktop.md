# Desktop-Client einrichten

Der Desktop-Client zeigt dieselbe Oberfläche wie der Browser und kann zusätzlich Office-Dateien **bearbeiten** (Check-out und Check-in) und einen **Eingangsordner** beobachten. Er läuft unter Windows, macOS und Linux.

## 1. Installieren

Am einfachsten in der Web-App unter **Konto → Geräte → Desktop-Client herunterladen**: Dort liegen die Installer passend zur Version des Servers (`update.sh` holt sie, siehe installation.md, Abschnitt 8). Sonst GitHub → `eckis-corner/myDocs` → **Releases** → das Release mit der Version, die auf eurem Server läuft (unten in der Web-App steht „v…“):

| System | Datei | Installieren |
| --- | --- | --- |
| Windows 10/11 (x64) | `myDocs-win-x64-Setup.exe` | Starten. Windows SmartScreen warnt, weil das Programm nicht signiert ist: **Weitere Informationen → Trotzdem ausführen**. Installiert wird ohne Administratorrechte nach `%LOCALAPPDATA%\myDocs`, mit Eintrag im Startmenü. WebView2 ist in Windows 11 enthalten; unter Windows 10 ggf. die „WebView2 Runtime“ von Microsoft installieren. |
| macOS 12+ (Apple Silicon) | `myDocs-osx-arm64-Setup.pkg` | Doppelklicken. Weil das Paket nicht signiert ist, blockiert macOS es zunächst: **Systemeinstellungen → Datenschutz & Sicherheit → Trotzdem öffnen**, dann installieren. myDocs liegt danach unter „Programme“. |
| macOS (Intel) | `myDocs-osx-x64-Setup.pkg` | wie oben |
| Linux (x64) | `myDocs-linux-x64.AppImage` | `chmod +x myDocs-linux-x64.AppImage` und starten. Gebraucht werden FUSE 2, WebKitGTK 4.1, GTK 3, libnotify und für das Token `secret-tool`, unter Debian/Ubuntu: `sudo apt install libfuse2 libwebkit2gtk-4.1-0 libgtk-3-0 libnotify4 libsecret-tools` |

Ohne Installation gibt es je System eine portable Fassung (`…-Portable.zip`); sie aktualisiert sich nicht selbst.

### Aktualisieren

Der installierte Client aktualisiert sich selbst: beim Start und alle 6 Stunden sucht er ein neueres Release, **aber höchstens bis zur Version des Servers**. So passen Client und Server immer zusammen, auch wenn ein neues Release schon da ist und die Synology noch nicht aktualisiert wurde. Das Update wird im Hintergrund geladen (meist nur die Unterschiede), dann erscheint oben **„Version … ist geladen“** mit **Jetzt neu starten**. Wer nicht neu startet, bekommt es beim nächsten Start. Ausgecheckte Dateien bleiben dabei ausgecheckt.

Welche Version läuft, steht oben neben dem Logo (Client) und unten in der Fußzeile: **„Client 1.7.4 · Server 1.7.4“**. Menüs und Seiten kommen vom Client; fehlt dort etwas Neues, ist meist er noch älter als der Server. Ein Server mit dem Image `latest` zeigt eine Vorabnummer wie `1.7.5-ci.97`: der Stand aus `main` nach dem letzten Release.

## 2. Verbinden

1. Adresse der Instanz eingeben, etwa `https://mydocs.eckis-corner.de`, und **Im Browser anmelden**.
2. Im Browser wie gewohnt anmelden (Passwort und zweiter Faktor) und bei „Gerät anmelden“ **Erlauben**.
3. Zurück im Client erscheint die Übersicht. Das Gerät steht nun unter **Konto → Geräte** in der Web-App und lässt sich dort widerrufen.

Der Client merkt sich die Anmeldung im Schlüsselspeicher des Systems (Anmeldeinformationsverwaltung, Schlüsselbund bzw. GNOME-Schlüsselbund/KWallet). **Abmelden** (Konto-Menü oben rechts oder **Konto → Abmelden**) widerruft das Gerät.

## 3. Office-Dateien bearbeiten

- Bei einem Dokument **Bearbeiten** (Stift-Symbol): Die Datei wird ausgecheckt und mit der Standard-App geöffnet. Andere sehen „In Bearbeitung von …“.
- **Jedes Speichern** überschreibt den Entwurf auf dem Server; eine Benachrichtigung bestätigt es. Ein freigegebenes Dokument braucht zuerst **Neue Fassung**.
- Ohne Netz weiterarbeiten geht: Die Änderung wird hochgeladen, sobald myDocs erreichbar ist, auch nach einem Neustart des Clients.
- **Fertig** (Menü am Dokument oder Seite **In Bearbeitung**) lädt die letzte Fassung hoch und gibt das Dokument frei.
- Hat jemand das Dokument in der Zwischenzeit geändert (etwa nach Aufheben der Sperre), wird nichts überschrieben: Die eigene Fassung erscheint als „… (Konflikt …)“ daneben.
- Die Sperre läuft nach 24 Stunden ohne Lebenszeichen ab. Wer sie hält, kann sie auch in der Web-App aufheben, ebenso jeder Administrator.

## 4. Eingangsordner

Unter **Posteingang** einen Ordner wählen. Dateien, die dort abgelegt werden (Scan-Software, Downloads), gehen in den eigenen Posteingang und wandern danach in den Unterordner `hochgeladen`. Der Ordner wird nur beobachtet, solange der Client läuft.

## 5. Offline lesen

Am Eintrag oben **Offline verfügbar** anklicken. Datenblatt und die aktuelle Version jedes Dokuments liegen dann verschlüsselt auf dem Rechner und werden stündlich abgeglichen; die Seite **Offline verfügbar** zeigt alle markierten Einträge. Ist die Synology nicht erreichbar, zeigt der Client diese Einträge nur zum Lesen. Abmelden löscht die Kopien.

## 6. Wo die Daten liegen

| System | Ordner |
| --- | --- |
| Windows | `%APPDATA%\myDocs` |
| macOS | `~/.config/myDocs` |
| Linux | `~/.config/myDocs` |

Darin `settings.json` (Adresse, Gerät, Eingangsordner; **keine** Tokens), `checkouts.json` und der Ordner `work` mit den ausgecheckten Dateien im Klartext. Der Ordner ist nur für das eigene Konto lesbar; die Festplatte sollte verschlüsselt sein (BitLocker, FileVault, LUKS). Schreibgeschützt geöffnete Kopien in `open` löscht der Client beim nächsten Start. Im Ordner `offline` liegen die Offline-Kopien, verschlüsselt mit einem Schlüssel aus dem Schlüsselspeicher des Systems (Eintrag `offline-key` unter „myDocs“).

## 7. Entfernen

Erst **Abmelden** (widerruft das Gerät), dann das Programm entfernen (Windows: **Einstellungen → Apps**; macOS: `myDocs.app` aus „Programme“ löschen; Linux: die AppImage löschen) und den Datenordner löschen. Ist der Rechner weg: in der Web-App unter **Geräte** widerrufen und ggf. als Administrator die Sperren seiner Dokumente aufheben.
