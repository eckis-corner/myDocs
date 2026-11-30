#!/usr/bin/env bash
# Version eines CI-Laufs (242): bei einem Tag v1.2.3 genau 1.2.3, sonst eine Vorabversion nach dem letzten Tag,
# etwa 1.2.4-ci.57. So liegt ein Server aus main immer über dem letzten Release, und Desktop-Clients, die der
# Version des Servers folgen, bekommen dieses Release. Braucht die Tags im Checkout (fetch-depth: 0).
set -euo pipefail
ref="${GITHUB_REF:-}"
run="${GITHUB_RUN_NUMBER:-0}"
if [[ "$ref" == refs/tags/v* ]]; then
  echo "${ref#refs/tags/v}"
  exit 0
fi
last="$(git describe --tags --abbrev=0 --match 'v[0-9]*' 2>/dev/null || echo v0.0.0)"
IFS=. read -r major minor patch <<< "${last#v}"
patch="${patch%%-*}"
echo "${major}.${minor}.$((patch + 1))-ci.${run}"
