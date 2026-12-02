#!/usr/bin/env bash
# Erzeugt die PNG-Icons der Web-App aus dem myDocs-Logo (docs/design/logo/icon.svg). Nur auf macOS (sips),
# gerendert mit einem Chromium-Browser im Headless-Modus (Pfad über CHROME überschreibbar).
#   tools/make-web-icons.sh
# Ergebnis, eingecheckt in src/MyDocs.Web/wwwroot:
#   favicon.ico            16/32/48 für Browser ohne SVG-Favicon und Anfragen an /favicon.ico
#   apple-touch-icon.png   180×180, randlos (iOS rundet die Ecken selbst und füllt Transparenz schwarz)
#   icon-192.png, icon-512.png  Manifest, purpose "any" (Logo mit runden Ecken)
#   icon-maskable-512.png  Manifest, purpose "maskable" (randlos, Inhalt in der sicheren Zone von 80 %)
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
svg="$root/docs/design/logo/icon.svg"
web="$root/src/MyDocs.Web/wwwroot"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

chrome="${CHROME:-}"
if [[ -z "$chrome" ]]; then
  for candidate in "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome" \
                   "/Applications/Brave Browser.app/Contents/MacOS/Brave Browser" \
                   "/Applications/Microsoft Edge.app/Contents/MacOS/Microsoft Edge" \
                   "/Applications/Chromium.app/Contents/MacOS/Chromium"; do
    [[ -x "$candidate" ]] && chrome="$candidate" && break
  done
fi
[[ -n "$chrome" ]] || { echo "Kein Chromium-Browser gefunden; CHROME setzen." >&2; exit 1; }

# Varianten des Logos: randlos (Hintergrund ohne runde Ecken) und maskierbar (zusätzlich Inhalt auf 80 % verkleinert).
python3 - "$svg" "$work" <<'PY'
import re, sys
source, work = sys.argv[1], sys.argv[2]
text = open(source, encoding="utf-8").read()
square = text.replace(' rx="112"', '', 1)
open(f"{work}/square.svg", "w", encoding="utf-8").write(square)
head, rest = square.split('fill="url(#bg)"/>', 1)
body, tail = rest.rsplit("</svg>", 1)
maskable = f'{head}fill="url(#bg)"/>\n  <g transform="translate(51.2 51.2) scale(0.8)">{body}</g>\n</svg>{tail}'
open(f"{work}/maskable.svg", "w", encoding="utf-8").write(maskable)
PY
cp "$svg" "$work/any.svg"

# render <quelle.svg> <ausgabe.png>: Logo füllend auf transparenter Fläche 1024×1024.
render() {
  cat > "$work/page.html" <<EOF
<!DOCTYPE html><html><head><style>
html,body{margin:0;width:1024px;height:1024px;background:transparent}
img{display:block;width:1024px;height:1024px}</style></head><body><img src="file://$1"></body></html>
EOF
  "$chrome" --headless=new --disable-gpu --hide-scrollbars --force-device-scale-factor=1 \
    --default-background-color=00000000 --window-size=1024,1024 --allow-file-access-from-files \
    --screenshot="$2" "file://$work/page.html" > /dev/null 2>&1
}

render "$work/any.svg" "$work/any.png"
render "$work/square.svg" "$work/square.png"
render "$work/maskable.svg" "$work/maskable.png"

sips -z 192 192 "$work/any.png" --out "$web/icon-192.png" > /dev/null
sips -z 512 512 "$work/any.png" --out "$web/icon-512.png" > /dev/null
sips -z 512 512 "$work/maskable.png" --out "$web/icon-maskable-512.png" > /dev/null
# iOS verlangt ein Bild ohne Alphakanal; der Hintergrund ist randlos, also geht beim Entfernen nichts verloren.
sips -z 180 180 -s format jpeg "$work/square.png" --out "$work/touch.jpg" > /dev/null
sips -s format png "$work/touch.jpg" --out "$web/apple-touch-icon.png" > /dev/null

# favicon.ico mit PNG-Einträgen (ab Vista zulässig).
sizes=(16 32 48)
for s in "${sizes[@]}"; do sips -z "$s" "$s" "$work/any.png" --out "$work/ico-$s.png" > /dev/null; done
python3 - "$web/favicon.ico" "${sizes[@]/#/$work/ico-}" <<'PY'
import struct, sys
out, files = sys.argv[1], [f + ".png" for f in sys.argv[2:]]
images = [open(f, "rb").read() for f in files]
sizes = [struct.unpack(">II", data[16:24])[0] for data in images]
header = struct.pack("<HHH", 0, 1, len(images))
offset = 6 + 16 * len(images)
entries = b""
for size, data in zip(sizes, images):
    entries += struct.pack("<BBBBHHII", size, size, 0, 0, 1, 32, len(data), offset)
    offset += len(data)
open(out, "wb").write(header + entries + b"".join(images))
PY

ls -l "$web"/favicon.ico "$web"/apple-touch-icon.png "$web"/icon-*.png
