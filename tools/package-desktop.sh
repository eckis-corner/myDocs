#!/usr/bin/env bash
# Baut den Desktop-Client für eine Plattform und packt ihn mit Velopack (241).
#   tools/package-desktop.sh <rid> <version> <ausgabeordner>
# rid: win-x64, osx-arm64, osx-x64, linux-x64; je Plattform ein Velopack-Kanal gleichen Namens.
# Ergebnis: Installer (Windows Setup.exe, macOS .pkg, Linux AppImage), portable Fassung, Voll- und Delta-Paket
# und die Feeds, aus denen sich installierte Clients aktualisieren. Nicht signiert (161).
set -euo pipefail
rid="$1"; version="$2"; out="$(mkdir -p "$3" && cd "$3" && pwd)"
root="$(cd "$(dirname "$0")/.." && pwd)"
build="$(mktemp -d)"
releases="$build/releases"
repo="https://github.com/eckis-corner/myDocs"

dotnet publish "$root/src/MyDocs.Desktop/MyDocs.Desktop.csproj" -c Release -r "$rid" --self-contained \
    -p:Version="$version" -p:PublishSingleFile=false -p:DebugType=none -o "$build/myDocs"

(cd "$root" && dotnet tool restore > /dev/null)

# Das letzte Release dieses Kanals, damit ein Delta-Paket entsteht; beim ersten Release gibt es keins.
(cd "$root" && dotnet vpk download github --repoUrl "$repo" --channel "$rid" --outputDir "$releases") \
    || echo "Kein früheres Release für $rid: nur Vollpaket."

# Icons aus dem myDocs-Logo (tools/make-desktop-icons.sh): je Plattform das Format, das Velopack erwartet.
icons="$root/src/MyDocs.Desktop"
extra=()
case "$rid" in
  win-*) exe="myDocs.exe"; extra=(--icon "$icons/wwwroot/icon.ico") ;;
  osx-*) exe="myDocs"; extra=(--bundleId de.eckis-corner.mydocs --icon "$icons/Packaging/icon.icns") ;;
  *)     exe="myDocs"; extra=(--icon "$icons/wwwroot/icon.png") ;;
esac

(cd "$root" && dotnet vpk pack --packId myDocs --packVersion "$version" --packDir "$build/myDocs" --mainExe "$exe" \
    --packTitle myDocs --packAuthors "Ecki's Corner" --channel "$rid" --runtime "$rid" --outputDir "$releases" "${extra[@]}")

# Ältere Pakete liegen schon in ihrem Release; mit hoch gehen nur die dieser Version, Installer und Feeds.
for file in "$releases"/*; do
  name="$(basename "$file")"
  case "$name" in
    *.nupkg) [[ "$name" == *"-$version-"* ]] || continue ;;
  esac
  cp -R "$file" "$out/"
done

rm -rf "$build"
echo "$out"
ls -l "$out"
