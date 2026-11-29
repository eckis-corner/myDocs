// Der Kapitel-Editor von cleverDocs.
//
// Er kennt genau die Elemente, die sich ins PDF übernehmen lassen – nicht mehr. Was das Schema
// nicht kennt, kann gar nicht erst entstehen, auch nicht über Einfügen aus Word.
//
// Markdown kennt er nicht: Der Server liefert HTML (aus Markdig) und bekommt die Dokumentstruktur
// als JSON zurück. Daraus schreibt er selbst das Markdown. So gibt es nur eine Stelle, die
// Markdown liest und schreibt – dieselbe, die auch das PDF erzeugt.

import { Editor, Mark, Node, mergeAttributes } from '@tiptap/core'
import StarterKit from '@tiptap/starter-kit'
import { Table, TableRow, TableHeader, TableCell } from '@tiptap/extension-table'
import Highlight from '@tiptap/extension-highlight'
import { selectedRect } from '@tiptap/pm/tables'

// ---- Eigene Elemente ------------------------------------------------------------------------

/** Ein Tastenbefehl: „Strg+S“ als Taste. Im Markdown ++Strg+S++. */
const Taste = Mark.create({
  name: 'taste',
  excludes: '_',
  code: true,
  parseHTML: () => [{ tag: 'kbd' }],
  renderHTML: ({ HTMLAttributes }) => ['kbd', mergeAttributes(HTMLAttributes), 0],
  addKeyboardShortcuts() {
    return { 'Mod-Shift-k': () => this.editor.commands.toggleMark(this.name) }
  }
})

/**
 * Eine Fußnote: eine Marke im Text, der Text der Note steckt im Attribut. Die Nummer zählt das
 * CSS – so stimmt sie auch nach dem Verschieben eines Absatzes.
 */
const Fussnote = Node.create({
  name: 'fussnote',
  group: 'inline',
  inline: true,
  atom: true,
  selectable: true,
  addAttributes: () => ({
    text: {
      default: '',
      parseHTML: el => el.getAttribute('data-fussnote') ?? '',
      renderHTML: a => ({ 'data-fussnote': a.text, title: a.text })
    }
  }),
  parseHTML: () => [{ tag: 'sup[data-fussnote]' }],
  renderHTML: ({ HTMLAttributes }) => ['sup', mergeAttributes(HTMLAttributes, { class: 'fussnote-marke' })]
})

/**
 * Eine Abbildung: ein Bild aus den Anlagen der Fassung mit Beschriftung und Breite. Die Nummer
 * vor der Beschriftung zählt das CSS, wie bei den Fußnoten.
 */
const Abbildung = Node.create({
  name: 'abbildung',
  group: 'block',
  atom: true,
  draggable: true,
  addAttributes: () => ({
    datei: { default: null, parseHTML: el => el.getAttribute('data-datei') },
    breite: { default: 100, parseHTML: el => parseInt(el.getAttribute('data-breite') ?? '100', 10) },
    beschriftung: { default: '', parseHTML: el => el.querySelector('figcaption')?.textContent ?? '' },
    src: { default: null, parseHTML: el => el.querySelector('img')?.getAttribute('src') ?? null }
  }),
  parseHTML: () => [{ tag: 'figure[data-datei]' }],
  renderHTML: ({ node }) => {
    const { datei, breite, beschriftung, src } = node.attrs
    const bild = src
      ? ['img', { src, alt: beschriftung }]
      : ['div', { class: 'abbildung-fehlt' }, 'Bild nicht verfügbar']
    return ['figure', { class: `abbildung abbildung-${breite}`, 'data-datei': datei, 'data-breite': breite },
      bild, ['figcaption', {}, beschriftung]]
  }
})

/**
 * Ein Verweis auf ein Kapitel, eine Textmarke oder ein anderes Dokument. Gespeichert wird nur
 * das Ziel; den angezeigten Text liefert der Server, der weiß, welche Nummer ein Kapitel hat.
 */
const Verweis = Node.create({
  name: 'verweis',
  group: 'inline',
  inline: true,
  atom: true,
  selectable: true,
  addAttributes: () => ({
    art: { default: 'kapitel', parseHTML: el => (el.getAttribute('data-verweis') ?? '').split(':')[0] },
    ziel: {
      default: '',
      parseHTML: el => { const v = el.getAttribute('data-verweis') ?? ''; return v.slice(v.indexOf(':') + 1) }
    },
    darstellung: { default: 'beides', parseHTML: el => el.getAttribute('data-darstellung') ?? 'beides' },
    text: { default: '', parseHTML: el => el.textContent ?? '' }
  }),
  parseHTML: () => [{ tag: 'span[data-verweis]' }],
  renderHTML: ({ node }) => {
    const { art, ziel, darstellung, text } = node.attrs
    return ['span', {
      class: 'verweis-knoten',
      'data-verweis': `${art}:${ziel}`,
      'data-darstellung': darstellung,
      title: `Verweis: ${art} „${ziel}“`
    }, text || ziel]
  }
})

/** Ein Feld wie „Gültig ab“ – im PDF der Wert. */
const Feld = Node.create({
  name: 'feld',
  group: 'inline',
  inline: true,
  atom: true,
  selectable: true,
  addAttributes: () => ({
    name: { default: '', parseHTML: el => el.getAttribute('data-feld') ?? '' },
    text: { default: '', parseHTML: el => el.textContent ?? '' }
  }),
  parseHTML: () => [{ tag: 'span[data-feld]' }],
  renderHTML: ({ node }) => ['span', {
    class: 'feld-knoten', 'data-feld': node.attrs.name, title: `Feld „${node.attrs.name}“`
  }, node.attrs.text || node.attrs.name]
})

/** Eine Textmarke – ein Sprungziel. Im PDF unsichtbar, im Editor als kleines Fähnchen. */
const Marke = Node.create({
  name: 'marke',
  group: 'inline',
  inline: true,
  atom: true,
  selectable: true,
  addAttributes: () => ({
    name: { default: '', parseHTML: el => el.getAttribute('data-marke') ?? '' }
  }),
  parseHTML: () => [{ tag: 'span[data-marke]' }],
  renderHTML: ({ node }) => ['span', {
    class: 'marke-knoten', 'data-marke': node.attrs.name, title: `Textmarke „${node.attrs.name}“`
  }, node.attrs.name]
})

/** Ausrichtung einer Tabellenspalte – Markdown kennt sie nur je Spalte, nicht je Zelle. */
const ausrichtung = {
  align: {
    default: null,
    parseHTML: el => el.style.textAlign || el.getAttribute('align') || null,
    renderHTML: a => (a.align ? { style: `text-align: ${a.align}` } : {})
  }
}

// Eine Zelle hält genau einen Absatz: Pipe-Tabellen kennen keine Listen oder Absätze in Zellen.
const Zelle = TableCell.extend({
  content: 'paragraph',
  addAttributes() { return { ...this.parent?.(), ...ausrichtung } }
})

const Kopfzelle = TableHeader.extend({
  content: 'paragraph',
  addAttributes() { return { ...this.parent?.(), ...ausrichtung } }
})

/**
 * Tab wie in Word, soweit Markdown es abbilden kann: in Tabellen zur nächsten Zelle (in der
 * letzten eine neue Zeile), in Listen einrücken, im Codeblock vier Leerzeichen. Anderswo gibt
 * es keinen Einzug – dort springt Tab wie gewohnt zum nächsten Bedienelement, damit man mit der
 * Tastatur aus dem Editor herauskommt.
 * <p>
 * Abgefangen wird ganz vorn, in der Erfassungsphase am Fenster: Der Dialog um den Editor hat
 * eine Fokusfalle, die Tab für sich beansprucht, und ProseMirror übergeht jeden Tastendruck,
 * den schon jemand anderes abgefangen hat. So kam Tab im Editor nie an.
 */
function tabulator(editor, event) {
  if (event.key !== 'Tab' || event.ctrlKey || event.metaKey || event.altKey) return false
  if (!editor.view.dom.contains(event.target)) return false

  const zurueck = event.shiftKey

  // editor.commands jedes Mal neu holen: Es hängt am Zustand zum Zeitpunkt des Abrufs.
  if (editor.isActive('table')) {
    if (zurueck) {
      editor.commands.goToPreviousCell()
    } else if (!editor.commands.goToNextCell()) {
      // In der letzten Zelle: eine neue Zeile, wie in Word.
      editor.chain().addRowAfter().goToNextCell().run()
    }
    return true
  }

  if (editor.isActive('codeBlock')) {
    if (!zurueck) editor.commands.insertContent('    ')
    return true
  }

  if (editor.isActive('listItem')) {
    if (zurueck) editor.commands.liftListItem('listItem')
    else editor.commands.sinkListItem('listItem')
    return true
  }

  return false
}

// ---- Einfügen aus Word und dem Browser ------------------------------------------------------

/**
 * Bereitet eingefügtes HTML vor: Überschriften werden fette Absätze, Bilder fallen weg (sie
 * müssen als Anlage hochgeladen werden). Was verloren geht, wird gesammelt und gemeldet.
 */
function eingefuegtesHtml(html, melden) {
  const dok = new DOMParser().parseFromString(html, 'text/html')
  const entfernt = new Set()

  dok.querySelectorAll('h1, h2, h3, h4, h5, h6').forEach(h => {
    const p = dok.createElement('p')
    const b = dok.createElement('strong')
    b.append(...h.childNodes)
    p.append(b)
    h.replaceWith(p)
    entfernt.add('Überschriften wurden zu fettem Text')
  })

  dok.querySelectorAll('img').forEach(img => {
    img.remove()
    entfernt.add('Bilder wurden nicht übernommen – bitte einzeln einfügen')
  })

  dok.querySelectorAll('hr').forEach(hr => {
    hr.remove()
    entfernt.add('Trennlinien wurden entfernt')
  })

  if (dok.querySelector('u, [style*="color"], [style*="font-family"], [style*="font-size"], font')) {
    entfernt.add('Unterstreichung, Farben und Schriftarten wurden entfernt')
  }

  // Verbundene Zellen kennt eine Markdown-Tabelle nicht.
  dok.querySelectorAll('td[colspan], th[colspan], td[rowspan], th[rowspan]').forEach(z => {
    z.removeAttribute('colspan')
    z.removeAttribute('rowspan')
    entfernt.add('verbundene Tabellenzellen wurden getrennt')
  })

  if (entfernt.size > 0) {
    melden([...entfernt].join('; ') + '.')
  }

  return dok.body.innerHTML
}

// ---- Tabellen -------------------------------------------------------------------------------

/** Richtet die Spalten der Auswahl aus – alle Zellen darin, von oben bis unten. */
function spalteAusrichten(editor, align) {
  const { state, view } = editor
  let rect
  try { rect = selectedRect(state) } catch { return false }

  const tr = state.tr
  for (let zeile = 0; zeile < rect.map.height; zeile++) {
    for (let spalte = rect.left; spalte < rect.right; spalte++) {
      const pos = rect.tableStart + rect.map.map[zeile * rect.map.width + spalte]
      const zelle = state.doc.nodeAt(pos)
      if (zelle) {
        tr.setNodeMarkup(pos, null, { ...zelle.attrs, align })
      }
    }
  }

  view.dispatch(tr)
  return true
}

// ---- Schnittstelle zu Blazor ----------------------------------------------------------------

const editoren = new Map()
let naechste = 1

/**
 * Ruft fn erst auf, wenn ms lang Ruhe war. Mit abbrechen() fällt ein ausstehender Aufruf weg –
 * nötig beim Entfernen: Sonst meldete sich der Editor noch bei einer Blazor-Komponente, die es
 * nicht mehr gibt (so geschehen, wenn ein Kapitel kurz nach dem Einfügen eines Bildes gespeichert
 * und der Dialog geschlossen wurde).
 */
function verzoegert(fn, ms) {
  let t
  const aufruf = (...a) => { clearTimeout(t); t = setTimeout(() => fn(...a), ms) }
  aufruf.abbrechen = () => clearTimeout(t)
  return aufruf
}

function zustand(editor) {
  const kann = editor.can()
  return {
    fett: editor.isActive('bold'),
    kursiv: editor.isActive('italic'),
    durchgestrichen: editor.isActive('strike'),
    textmarker: editor.isActive('highlight'),
    code: editor.isActive('code'),
    taste: editor.isActive('taste'),
    verweis: editor.isActive('link'),
    aufzaehlung: editor.isActive('bulletList'),
    nummeriert: editor.isActive('orderedList'),
    zitat: editor.isActive('blockquote'),
    codeblock: editor.isActive('codeBlock'),
    tabelle: editor.isActive('table'),
    rueckgaengig: kann.undo(),
    wiederholen: kann.redo(),
    einruecken: kann.sinkListItem('listItem'),
    ausruecken: kann.liftListItem('listItem')
  }
}

/** Ein Bild aus der Zwischenablage oder per Ziehen: an Blazor zum Hochladen, dann einsetzen. */
async function bildHochladen(eintrag, datei, pos) {
  const ref = globalThis.DotNet.createJSStreamReference(datei)
  const attrs = await eintrag.dotnet.invokeMethodAsync('BildEingefuegt', ref, datei.name || 'Bild.png')
  if (attrs) {
    eintrag.editor.chain().focus().insertContentAt(pos ?? eintrag.editor.state.selection.from,
      { type: 'abbildung', attrs }).run()
  }
}

function bilddateien(liste) {
  return [...(liste ?? [])].filter(d => d.type === 'image/png' || d.type === 'image/jpeg')
}

export function erstellen(element, dotnet, html) {
  const id = naechste++
  const eintrag = { dotnet }

  const melden = text => dotnet.invokeMethodAsync('Hinweis', text)
  const zustandMelden = verzoegert(e => dotnet.invokeMethodAsync('Zustand', zustand(e)), 80)
  const aenderungMelden = verzoegert(() => dotnet.invokeMethodAsync('Geaendert'), 700)
  eintrag.verzoegert = [zustandMelden, aenderungMelden]

  eintrag.editor = new Editor({
    element,
    content: html,
    extensions: [
      StarterKit.configure({
        heading: false,
        horizontalRule: false,
        underline: false,
        link: {
          openOnClick: false,
          autolink: false,
          linkOnPaste: true,
          protocols: ['http', 'https', 'mailto'],
          HTMLAttributes: { rel: 'noopener noreferrer', target: null }
        }
      }),
      Highlight.configure({ multicolor: false }),
      Taste,
      Fussnote,
      Verweis,
      Feld,
      Marke,
      Abbildung,
      Table.configure({ resizable: false }),
      TableRow,
      Kopfzelle,
      Zelle
    ],
    editorProps: {
      attributes: { class: 'markdown-vorschau kapitel-editor', spellcheck: 'true', lang: 'de' },
      transformPastedHTML: h => eingefuegtesHtml(h, melden),
      handlePaste: (view, event) => {
        const bilder = bilddateien(event.clipboardData?.files)
        if (bilder.length === 0) return false
        bilder.forEach(b => bildHochladen(eintrag, b))
        return true
      },
      handleDrop: (view, event) => {
        const bilder = bilddateien(event.dataTransfer?.files)
        if (bilder.length === 0) return false
        const pos = view.posAtCoords({ left: event.clientX, top: event.clientY })?.pos
        bilder.forEach(b => bildHochladen(eintrag, b, pos))
        return true
      },
      handleClickOn: (view, pos, node) => {
        if (node.type.name === 'fussnote') {
          dotnet.invokeMethodAsync('FussnoteBearbeiten', pos, node.attrs.text)
          return true
        }
        return false
      },
      handleDoubleClickOn: (view, pos, node) => {
        if (node.type.name === 'abbildung') {
          dotnet.invokeMethodAsync('AbbildungBearbeiten', pos, node.attrs.beschriftung, node.attrs.breite)
          return true
        }
        return false
      },
      handleKeyDown: (view, event) => {
        if ((event.metaKey || event.ctrlKey) && event.key === 'k') {
          dotnet.invokeMethodAsync('VerweisAnfordern')
          return true
        }
        return false
      }
    },
    onTransaction: ({ editor }) => zustandMelden(editor),
    onUpdate: () => aenderungMelden()
  })

  eintrag.tab = event => {
    if (tabulator(eintrag.editor, event)) {
      event.preventDefault()
      event.stopPropagation()
    }
  }
  window.addEventListener('keydown', eintrag.tab, true)

  editoren.set(id, eintrag)
  return id
}

export function setzen(id, html) {
  editoren.get(id)?.editor.commands.setContent(html, { emitUpdate: false })
}

/** Die Dokumentstruktur als JSON-Text – daraus schreibt der Server das Markdown. */
export function inhalt(id) {
  return JSON.stringify(editoren.get(id)?.editor.getJSON() ?? {})
}

/** Setzt die Schreibmarke an eine Stelle im Dokument. */
export function markeSetzen(id, pos) {
  editoren.get(id)?.editor.commands.setTextSelection(pos)
}

export function fokus(id) {
  editoren.get(id)?.editor.commands.focus()
}

export function entfernen(id) {
  const eintrag = editoren.get(id)
  eintrag?.verzoegert?.forEach(v => v.abbrechen())
  if (eintrag?.tab) window.removeEventListener('keydown', eintrag.tab, true)
  eintrag?.editor.destroy()
  editoren.delete(id)
}

/** Die Adresse des Verweises an der Schreibmarke – leer, wenn dort keiner ist. */
export function verweis(id) {
  return editoren.get(id)?.editor.getAttributes('link').href ?? ''
}

export function befehl(id, name, wert) {
  const editor = editoren.get(id)?.editor
  if (!editor) return false
  const c = editor.chain().focus()

  switch (name) {
    case 'rueckgaengig': return c.undo().run()
    case 'wiederholen': return c.redo().run()
    case 'fett': return c.toggleBold().run()
    case 'kursiv': return c.toggleItalic().run()
    case 'durchgestrichen': return c.toggleStrike().run()
    case 'textmarker': return c.toggleHighlight().run()

    // Ein Verweis, ein Feld oder eine Textmarke: { type, attrs } von Blazor.
    case 'knoten': return c.insertContent(wert).run()
    case 'code': return c.toggleCode().run()
    case 'taste': return c.toggleMark('taste').run()
    case 'aufzaehlung': return c.toggleBulletList().run()
    case 'nummeriert': return c.toggleOrderedList().run()
    case 'einruecken': return c.sinkListItem('listItem').run()
    case 'ausruecken': return c.liftListItem('listItem').run()
    case 'zitat': return c.toggleBlockquote().run()
    case 'codeblock': return c.toggleCodeBlock().run()

    case 'verweis':
      return wert
        ? c.extendMarkRange('link').setLink({ href: wert }).run()
        : c.extendMarkRange('link').unsetLink().run()

    case 'tabelle': return c.insertTable({ rows: 3, cols: 3, withHeaderRow: true }).run()
    case 'zeileOben': return c.addRowBefore().run()
    case 'zeileUnten': return c.addRowAfter().run()
    case 'spalteLinks': return c.addColumnBefore().run()
    case 'spalteRechts': return c.addColumnAfter().run()
    case 'zeileLoeschen': return c.deleteRow().run()
    case 'spalteLoeschen': return c.deleteColumn().run()
    case 'tabelleLoeschen': return c.deleteTable().run()
    case 'ausrichten': return spalteAusrichten(editor, wert || null)

    case 'abbildung': return c.insertContent({ type: 'abbildung', attrs: wert }).run()
    case 'abbildungSetzen':
      return editor.chain().command(({ tr }) => {
        const knoten = tr.doc.nodeAt(wert.pos)
        if (knoten?.type.name !== 'abbildung') return false
        tr.setNodeMarkup(wert.pos, null, { ...knoten.attrs, beschriftung: wert.beschriftung, breite: wert.breite })
        return true
      }).run()

    case 'fussnote': return c.insertContent({ type: 'fussnote', attrs: { text: wert } }).run()
    case 'fussnoteSetzen':
      return editor.chain().command(({ tr }) => {
        const knoten = tr.doc.nodeAt(wert.pos)
        if (knoten?.type.name !== 'fussnote') return false
        if (wert.text) {
          tr.setNodeMarkup(wert.pos, null, { text: wert.text })
        } else {
          tr.delete(wert.pos, wert.pos + knoten.nodeSize)
        }
        return true
      }).run()

    default: return false
  }
}
