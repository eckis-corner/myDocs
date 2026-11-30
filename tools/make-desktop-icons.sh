#!/usr/bin/env bash
# Erzeugt die Icons des Desktop-Clients aus dem myDocs-Logo (docs/design/logo/icon.svg). Nur auf macOS (sips, iconutil),
# gerendert mit einem Chromium-Browser im Headless-Modus (Pfad über CHROME überschreibbar).
#   tools/make-desktop-icons.sh
# Ergebnis, eingecheckt:
#   src/MyDocs.Desktop/wwwroot/icon.png   Fenster-Icon (Photino) und Linux-AppImage
#   src/MyDocs.Desktop/wwwroot/icon.ico   Windows: Programmdatei und Installer
#   src/MyDocs.Desktop/Packaging/icon.icns macOS: App-Bundle (mit Rand nach Apples Raster)
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
svg="$root/docs/design/logo/icon.svg"
desktop="$root/src/MyDocs.Desktop"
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

# render <ausgabe.png> <logogröße>: Logo mittig auf transparenter Fläche 1024×1024.
render() {
  cat > "$work/page.html" <<EOF
<!DOCTYPE html><html><head><style>
html,body{margin:0;width:1024px;height:1024px;background:transparent;display:flex;align-items:center;justify-content:center}
img{width:$2px;height:$2px}</style></head><body><img src="file://$svg"></body></html>
EOF
  "$chrome" --headless=new --disable-gpu --hide-scrollbars --force-device-scale-factor=1 \
    --default-background-color=00000000 --window-size=1024,1024 --allow-file-access-from-files \
    --screenshot="$1" "file://$work/page.html" > /dev/null 2>&1
}

render "$work/full.png" 1024
render "$work/mac.png" 824

mkdir -p "$desktop/wwwroot" "$desktop/Packaging"
sips -z 512 512 "$work/full.png" --out "$desktop/wwwroot/icon.png" > /dev/null

# Windows-ICO mit PNG-Einträgen (ab Vista zulässig) in den üblichen Größen.
sizes=(16 24 32 48 64 128 256)
for s in "${sizes[@]}"; do sips -z "$s" "$s" "$work/full.png" --out "$work/ico-$s.png" > /dev/null; done
python3 - "$desktop/wwwroot/icon.ico" "${sizes[@]/#/$work/ico-}" <<'PY'
import struct, sys
out, files = sys.argv[1], [f + ".png" for f in sys.argv[2:]]
images = [open(f, "rb").read() for f in files]
sizes = [struct.unpack(">II", data[16:24])[0] for data in images]
header = struct.pack("<HHH", 0, 1, len(images))
offset = 6 + 16 * len(images)
entries = b""
for size, data in zip(sizes, images):
    dim = 0 if size >= 256 else size
    entries += struct.pack("<BBBBHHII", dim, dim, 0, 0, 1, 32, len(data), offset)
    offset += len(data)
open(out, "wb").write(header + entries + b"".join(images))
PY

# macOS-ICNS über iconutil.
iconset="$work/icon.iconset"
mkdir -p "$iconset"
for s in 16 32 128 256 512; do
  sips -z "$s" "$s" "$work/mac.png" --out "$iconset/icon_${s}x${s}.png" > /dev/null
  sips -z $((s * 2)) $((s * 2)) "$work/mac.png" --out "$iconset/icon_${s}x${s}@2x.png" > /dev/null
done
iconutil -c icns "$iconset" -o "$desktop/Packaging/icon.icns"

ls -l "$desktop/wwwroot/icon.png" "$desktop/wwwroot/icon.ico" "$desktop/Packaging/icon.icns"
