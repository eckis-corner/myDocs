// Schreibt die Lizenztexte aller Laufzeitpakete neben das Bündel. Läuft mit jedem Bau – nach
// einem Paket-Update stimmt die Liste damit von selbst.
import fs from 'node:fs'
import path from 'node:path'

const lock = JSON.parse(fs.readFileSync('package-lock.json', 'utf8'))
const aus = ['Lizenzhinweise der im Kapitel-Editor (editor.js) gebündelten Bibliotheken.',
  'Erzeugt aus editor/package-lock.json.', '']

for (const [ordner, info] of Object.entries(lock.packages)) {
  if (!ordner || info.dev) continue
  const datei = ['LICENSE', 'LICENSE.md', 'LICENSE.txt', 'license']
    .map(f => path.join(ordner, f)).find(f => fs.existsSync(f))
  aus.push('='.repeat(72), `${ordner.replace(/^node_modules\//, '')} ${info.version} – ${info.license ?? '?'}`,
    '='.repeat(72), datei ? fs.readFileSync(datei, 'utf8').trim() : '(kein Lizenztext im Paket)', '')
}

fs.writeFileSync('../../src/MyDocs.UI/wwwroot/lib/editor/LIZENZEN.txt', aus.join('\n'))
