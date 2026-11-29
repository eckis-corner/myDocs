#!/usr/bin/env bash
# Spike M7.0: alle Fälle bauen und im Worker-Container (gleiche Grenzen wie in docker-compose.yml) in PDF umwandeln.
#   tools/spikes/m7-pdf/run.sh <ausgabeordner> [pfad/zu/QuACX.dotx]
# Braucht: dotnet, docker, Image mydocs-worker-spike (docker/Dockerfile).
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
out="$(mkdir -p "$1" && cd "$1" && pwd)"
quacx="${2:-}"
run() { dotnet run --project "$here" --no-build -- "$@"; }

dotnet build "$here" -nologo -v q >/dev/null
run templates "$out/templates" >/dev/null
run samples "$out" >/dev/null
cp "$here"/samples/*.md "$out/"

cases=(
  "std|templates/standard-en.dotx|dokumentation.md|"
  "std-fields|templates/standard-en.dotx|dokumentation.md|--update-fields"
  "brief|templates/brief-din5008.dotx|kuendigung.md|"
)
if [[ -n "$quacx" ]]; then
  cp "$quacx" "$out/templates/quacx.dotx"
  sed 's/^tabellenstil: .*/tabellenstil: Grid Table 4 Accent 5/' "$out/dokumentation.md" > "$out/dokumentation-quacx.md"
  fonts="/Users/daniel/Repositories/QuACX/QuACX.cleverDocs/cleverDocs.Server/wwwroot/fonts"
  cases+=("quacx|templates/quacx.dotx|dokumentation-quacx.md|")
  cases+=("quacx-font|templates/quacx.dotx|dokumentation-quacx.md|--font Titillium Web|regular|$fonts/TitilliumWeb-Regular.ttf --font Titillium Web|bold|$fonts/TitilliumWeb-Bold.ttf --font Titillium Web|italic|$fonts/TitilliumWeb-Italic.ttf --font Titillium Web SemiBold|regular|$fonts/TitilliumWeb-SemiBold.ttf")
fi

for c in "${cases[@]}"; do
  IFS='|' read -r name template md extra <<<"${c%%|--font*}"
  args=()
  if [[ "$c" == *"--font "* ]]; then
    rest="${c#*|--font }"
    IFS=$'\n' read -r -d '' -a specs < <(printf '%s' "$rest" | sed 's/ --font /\n/g'; printf '\0') || true
    for s in ${specs[@]+"${specs[@]}"}; do args+=(--font "$s"); done
  elif [[ -n "$extra" ]]; then
    args+=("$extra")
  fi
  echo "== $name: build"
  run build "$out/$template" "$out/$md" "$out/$name.docx" ${args[@]+"${args[@]}"} > "$out/$name.build.json"
  grep -E '"(ElapsedMs|HeadingsNumberedByTemplate)"' "$out/$name.build.json" | tr -d ' ,' | paste -sd ' ' -
  for mode in plain update; do
    start=$(date +%s)
    result=$(docker run --rm --network none --read-only --tmpfs /tmp:size=768m --memory 1536m --memory-swap 1536m \
      -v "$out:/work" --entrypoint sh mydocs-worker-spike \
      -c "python3 /opt/spike/convert.py /work/$name.docx /work/$name-$mode.pdf $mode && echo peak=\$((\$(cat /sys/fs/cgroup/memory.peak)/1048576))MB")
    echo "   $mode: $(echo "$result" | tr '\n' ' ') total=$(( $(date +%s) - start ))s"
  done
done

# Gegenprobe wie im heutigen Worker: soffice --convert-to pdf ohne UNO
echo "== std-fields: soffice --convert-to"
docker run --rm --network none --read-only --tmpfs /tmp:size=768m --memory 1536m -v "$out:/work" --entrypoint sh mydocs-worker-spike \
  -c 'cd /tmp && cp /work/std-fields.docx . && soffice --headless --norestore -env:UserInstallation=file:///tmp/p --convert-to pdf --outdir /tmp std-fields.docx >/dev/null 2>&1; cp /tmp/std-fields.pdf /work/std-fields-convertto.pdf'
echo fertig
