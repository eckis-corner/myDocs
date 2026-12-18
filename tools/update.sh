#!/bin/sh
# Aktualisiert myDocs auf der Synology (Entscheidung 228):
#   1. sichert vorher (wie „Jetzt sichern“ in den Einstellungen),
#   2. vergleicht docker-compose.yml und .env mit dem Stand im Repository und bietet die neue docker-compose.yml an,
#   3. holt die neuen Images (App und Worker) und startet das Projekt neu; Migrationen laufen beim Start,
#   4. wartet, bis myDocs wieder bereit ist, und zeigt die neue Version,
#   5. holt die Installationspakete des Desktop-Clients passend zur neuen Version (Konto → Geräte).
#
# Aufruf per SSH im Projektordner (dort, wo docker-compose.yml und .env liegen):
#   cd /volume1/docker/mydocs
#   sudo sh update.sh
# Anderer Ordner: MYDOCS_DIR=/pfad/zum/projekt sudo -E sh update.sh

set -eu

repo_raw="https://raw.githubusercontent.com/eckis-corner/myDocs"

cd "${MYDOCS_DIR:-.}"
if [ ! -f docker-compose.yml ] || [ ! -f .env ]; then
    echo "Keine docker-compose.yml oder .env in $(pwd). Bitte im Projektordner von myDocs aufrufen oder MYDOCS_DIR setzen." >&2
    exit 2
fi

# Wert aus der .env (letzte Zeile gewinnt), ohne Anführungszeichen.
env_value() {
    sed -n "s/^$1=//p" .env | tail -n 1 | tr -d '"\r' | sed "s/'//g"
}

ask() {
    printf '%s [ja/nein] ' "$1"
    read -r answer
    [ "$answer" = "ja" ]
}

version="$(env_value MYDOCS_VERSION)"
version="${version:-latest}"
port="$(env_value MYDOCS_PORT)"
port="${port:-8090}"
desktop_dir="$(env_value MYDOCS_DESKTOP_DIR)"
desktop_dir="${desktop_dir:-./desktop}"
has_curl=false
command -v curl >/dev/null 2>&1 && has_curl=true

current_version() {
    if $has_curl; then
        curl -fsS --max-time 5 "http://localhost:$port/api/info" 2>/dev/null | sed -n 's/.*"version":"\([^"]*\)".*/\1/p'
    fi
}

app_running() {
    [ -n "$(docker compose ps --status running --quiet app 2>/dev/null)" ]
}

# Befehl im App-Container: im laufenden, sonst in einem Einmal-Container mit denselben Volumes.
# Ohne Eingabe, sonst liest docker compose die Antworten auf die folgenden Rückfragen mit.
in_app() {
    if app_running; then
        docker compose exec -T app "$@" </dev/null
    else
        entry="$1"
        shift
        docker compose run --rm -T --entrypoint "$entry" app "$@" </dev/null
    fi
}

before="$(current_version || true)"
echo "myDocs in $(pwd)"
echo "Läuft jetzt: ${before:-unbekannt (App nicht erreichbar)}, eingestellte Version: $version"
if ! ask "Jetzt aktualisieren? myDocs ist dabei etwa eine Minute nicht erreichbar."; then
    echo "Abgebrochen, nichts geändert."
    exit 1
fi

# 1. Sicherung. Ältere Versionen kennen den Befehl „backup“ noch nicht; dann von Hand in den Einstellungen.
echo
echo "== Sicherung"
if in_app env LC_ALL=C grep -a -q BackupNowAsync MyDocs.Server.dll 2>/dev/null; then
    if in_app dotnet MyDocs.Server.dll backup; then
        :
    else
        code=$?
        if [ "$code" -eq 3 ]; then
            ask "Ohne Sicherung weitermachen? (Empfohlen: MYDOCS_BACKUP_KEY einrichten, siehe installation.md)" || { echo "Abgebrochen, nichts geändert."; exit 1; }
        else
            ask "Die Sicherung ist fehlgeschlagen. Trotzdem weitermachen?" || { echo "Abgebrochen, nichts geändert."; exit 1; }
        fi
    fi
else
    echo "Diese Version kann noch nicht von der Kommandozeile sichern."
    echo "Bitte jetzt in myDocs unter Einstellungen → Sicherung auf „Jetzt sichern“ klicken und warten, bis die Sicherung in der Liste steht."
    ask "Gesichert, weitermachen?" || { echo "Abgebrochen, nichts geändert."; exit 1; }
fi

# 2. docker-compose.yml und .env mit dem Stand im Repository vergleichen (latest: main, sonst das Tag der Version).
echo
echo "== Projektdateien"
if [ "$version" = "latest" ]; then ref="main"; else ref="v$version"; fi
if $has_curl; then
    tmp="$(mktemp -d)"
    trap 'rm -rf "$tmp"' EXIT
    if curl -fsS --max-time 20 -o "$tmp/docker-compose.yml" "$repo_raw/$ref/docker-compose.yml"; then
        if cmp -s docker-compose.yml "$tmp/docker-compose.yml"; then
            echo "docker-compose.yml ist aktuell."
        else
            echo "Die docker-compose.yml im Repository ($ref) weicht von deiner ab:"
            if command -v diff >/dev/null 2>&1; then
                diff -u docker-compose.yml "$tmp/docker-compose.yml" || true
            fi
            if ask "Neue docker-compose.yml übernehmen? Deine bleibt als Kopie mit Datum liegen."; then
                backup_name="docker-compose.yml.$(date +%Y%m%d-%H%M%S).bak"
                cp docker-compose.yml "$backup_name"
                cp "$tmp/docker-compose.yml" docker-compose.yml
                echo "Übernommen, die alte liegt unter $backup_name."
            else
                echo "Behalten."
            fi
        fi
    else
        echo "docker-compose.yml für $ref nicht abrufbar, Vergleich übersprungen."
    fi

    if curl -fsS --max-time 20 -o "$tmp/env.example" "$repo_raw/$ref/.env.example"; then
        missing=""
        for key in $(sed -n 's/^\([A-Z0-9_]*\)=.*/\1/p' "$tmp/env.example"); do
            grep -q "^$key=" .env || missing="$missing $key"
        done
        if [ -n "$missing" ]; then
            echo "Neue Einstellungen in .env.example, die in deiner .env fehlen:$missing"
            echo "Ohne Eintrag gilt der Standardwert; Erklärung in .env.example und installation.md."
        fi
    fi
else
    echo "curl fehlt, Vergleich mit dem Repository übersprungen."
fi

# 3. Neue Images holen und neu starten.
echo
echo "== Update"
docker compose pull </dev/null
# Den Ordner für die Desktop-Pakete vorher anlegen, sonst legt Docker ihn beim Einbinden selbst an.
mkdir -p "$desktop_dir"
docker compose up -d </dev/null

# 4. Warten, bis myDocs bereit ist (Migrationen laufen beim Start).
if $has_curl; then
    printf 'Warte auf myDocs '
    tries=0
    until curl -fsS --max-time 5 "http://localhost:$port/health/ready" >/dev/null 2>&1; do
        tries=$((tries + 1))
        if [ "$tries" -ge 60 ]; then
            echo
            echo "myDocs ist nach 3 Minuten nicht bereit. Protokoll: sudo docker compose logs --tail 100 app" >&2
            exit 1
        fi
        printf '.'
        sleep 3
    done
    echo
    echo "Fertig: ${before:-?} → $(current_version || echo '?')"
else
    echo "Fertig. Bitte kurz anmelden und unter Einstellungen nachsehen, ob Sicherung und Mailversand keinen Fehler zeigen."
fi

# 5. Desktop-Clients: die Installer aus dem GitHub-Release der laufenden Version (bei einer Vorabversion aus main das
#    neueste Release), damit sie unter Konto → Geräte direkt vom Server kommen. Nur neu laden, wenn sich die Version
#    geändert hat; schlägt ein Download fehl, bleibt das alte Paket liegen.
echo
echo "== Desktop-Clients"
running="$(current_version || true)"
if ! $has_curl; then
    echo "curl fehlt, Pakete nicht geholt. Konto → Geräte verweist dann auf GitHub."
elif [ -z "$running" ]; then
    echo "Version unbekannt (App nicht erreichbar), Pakete nicht geholt."
elif [ -f "$desktop_dir/.version" ] && [ "$(cat "$desktop_dir/.version")" = "$running" ]; then
    echo "Pakete für $running sind schon da."
else
    case "$running" in
        *-*) release="https://github.com/eckis-corner/myDocs/releases/latest/download" ;;
        *)   release="https://github.com/eckis-corner/myDocs/releases/download/v$running" ;;
    esac
    mkdir -p "$desktop_dir"
    complete=true
    for file in myDocs-win-x64-Setup.exe myDocs-osx-arm64-Setup.pkg myDocs-osx-x64-Setup.pkg myDocs-linux-x64.AppImage; do
        printf '%s … ' "$file"
        if curl -fsSL --max-time 900 -o "$desktop_dir/$file.part" "$release/$file"; then
            mv -f "$desktop_dir/$file.part" "$desktop_dir/$file"
            chmod 644 "$desktop_dir/$file"
            echo "ok"
        else
            rm -f "$desktop_dir/$file.part"
            complete=false
            echo "fehlgeschlagen"
        fi
    done
    chmod 755 "$desktop_dir"
    if $complete; then
        echo "$running" > "$desktop_dir/.version"
        echo "Pakete für $running liegen in $desktop_dir."
    else
        echo "Nicht alle Pakete geladen; beim nächsten update.sh wird es erneut versucht."
    fi
fi

echo
if ask "Alte, nicht mehr benutzte Images löschen (docker image prune)?"; then
    docker image prune -f </dev/null
fi
