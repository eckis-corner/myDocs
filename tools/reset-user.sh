#!/bin/sh
# Setzt ein Konto in myDocs zurück: Passwort, Authenticator-App, Wiederherstellungscodes und Passkeys werden gelöscht,
# alle Sitzungen und Geräte abgemeldet. Ausgegeben wird ein Aktivierungslink (7 Tage), mit dem die Person ein neues
# Passwort und einen neuen zweiten Faktor einrichtet. Geht auch für den letzten Administrator (Entscheidung 227).
#
# Aufruf auf der Synology per SSH im Projektordner (dort, wo docker-compose.yml und .env liegen):
#   cd /volume1/docker/mydocs
#   sudo sh reset-user.sh name@example.org
# Anderer Ordner: MYDOCS_DIR=/pfad/zum/projekt sudo -E sh reset-user.sh name@example.org

set -eu

if [ "$#" -ne 1 ]; then
    echo "Aufruf: sh reset-user.sh <E-Mail-Adresse>" >&2
    exit 2
fi

email="$1"
cd "${MYDOCS_DIR:-.}"
if [ ! -f docker-compose.yml ]; then
    echo "Keine docker-compose.yml in $(pwd). Bitte im Projektordner von myDocs aufrufen oder MYDOCS_DIR setzen." >&2
    exit 2
fi

printf 'Passwort, zweiten Faktor und Passkeys von %s zurücksetzen? Alle Sitzungen und Geräte werden abgemeldet. [ja/nein] ' "$email"
read -r answer
if [ "$answer" != "ja" ]; then
    echo "Abgebrochen, nichts geändert."
    exit 1
fi

# Läuft die App, im laufenden Container; sonst in einem Einmal-Container mit denselben Volumes.
if [ -n "$(docker compose ps --status running --quiet app 2>/dev/null)" ]; then
    docker compose exec -T app dotnet MyDocs.Server.dll user reset "$email" --confirm
else
    docker compose run --rm -T app user reset "$email" --confirm
fi
