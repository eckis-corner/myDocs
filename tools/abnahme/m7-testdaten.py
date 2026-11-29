#!/usr/bin/env python3
"""Testdateien für die Abnahme von M7 (docs/betrieb/abnahme.md, Teil 21).

Erzeugt ohne weitere Pakete:
  Kündigung (Abnahme).dotx      Dateivorlage (Word) mit Platzhaltern für Absender, Empfänger und Policennummer
  Abnahme-Layout v1.dotx        Layoutvorlage mit blauem Logo (Kopfzeile und Deckblatt), deutsche Formatvorlagen-IDs
  Abnahme-Layout v2.dotx        dieselbe Vorlage mit orangem Logo, als neue Version hochzuladen
  Heizung und Haustechnik.md    fremde Markdown-Datei mit allem, was beim Übernehmen wegfällt oder Anlage wird

Aufruf: python3 tools/abnahme/m7-testdaten.py [Zielordner]   (Standard: TestResults/abnahme-m7)
"""

import base64
import struct
import sys
import zlib
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

W = ('xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main" '
     'xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships" '
     'xmlns:wp="http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing" '
     'xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" '
     'xmlns:pic="http://schemas.openxmlformats.org/drawingml/2006/picture"')
REL = "http://schemas.openxmlformats.org/officeDocument/2006/relationships"
TEMPLATE_MAIN = "application/vnd.openxmlformats-officedocument.wordprocessingml.template.main+xml"
EMU_PER_PX = 9525


# ---------------------------------------------------------------- Bilder

def png(width: int, height: int, pixel) -> bytes:
    """PNG (RGB) aus einer Funktion pixel(x, y) -> (r, g, b)."""
    rows = bytearray()
    for y in range(height):
        rows.append(0)
        for x in range(width):
            rows.extend(pixel(x, y))

    def chunk(kind: bytes, data: bytes) -> bytes:
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)

    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(bytes(rows), 9)) + chunk(b"IEND", b""))


def logo_v1(x: int, y: int):
    """Blaues Feld mit drei weißen Balken."""
    if 30 <= x <= 150 and any(b <= y <= b + 14 for b in (30, 63, 96)):
        return (255, 255, 255)
    return (31, 78, 160)


def logo_v2(x: int, y: int):
    """Orangefarbenes Feld mit weißem Kreis."""
    if (x - 90) ** 2 + (y - 70) ** 2 <= 45 ** 2:
        return (255, 255, 255)
    return (230, 120, 20)


def logo_png(version: int) -> bytes:
    return png(360, 140, logo_v1 if version == 1 else logo_v2)


def small_picture() -> bytes:
    """Kleines Bild für die .md (eingebettet als data:, wird beim Bearbeiten Anlage)."""
    return png(120, 60, lambda x, y: (200, 40, 40) if x < 60 else (40, 140, 60))


# ---------------------------------------------------------------- Word

def run(text: str, rpr: str = "") -> str:
    return f'<w:r>{f"<w:rPr>{rpr}</w:rPr>" if rpr else ""}<w:t xml:space="preserve">{text}</w:t></w:r>'


TAB = "<w:r><w:tab/></w:r>"


def para(content: str = "", ppr: str = "") -> str:
    return f'<w:p>{f"<w:pPr>{ppr}</w:pPr>" if ppr else ""}{content}</w:p>'


def inline_image(rel_id: str, width_px: int, height_px: int, pic_id: int, name: str) -> str:
    cx, cy = width_px * EMU_PER_PX, height_px * EMU_PER_PX
    return f'''<w:r><w:drawing><wp:inline distT="0" distB="0" distL="0" distR="0">
      <wp:extent cx="{cx}" cy="{cy}"/><wp:docPr id="{pic_id}" name="{name}" descr="{name}"/>
      <a:graphic><a:graphicData uri="http://schemas.openxmlformats.org/drawingml/2006/picture">
        <pic:pic><pic:nvPicPr><pic:cNvPr id="{pic_id}" name="{name}"/><pic:cNvPicPr/></pic:nvPicPr>
          <pic:blipFill><a:blip r:embed="{rel_id}"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill>
          <pic:spPr><a:xfrm><a:off x="0" y="0"/><a:ext cx="{cx}" cy="{cy}"/></a:xfrm><a:prstGeom prst="rect"><a:avLst/></a:prstGeom></pic:spPr>
        </pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing></w:r>'''


def styles(color: str) -> str:
    """Formatvorlagen mit deutschen IDs wie aus einem deutschen Word („berschrift1“), gefunden über die internen Namen."""
    def p(sid: str, name: str, ppr: str, rpr: str, based: str = "Standard") -> str:
        return (f'<w:style w:type="paragraph" w:styleId="{sid}"><w:name w:val="{name}"/><w:basedOn w:val="{based}"/>'
                f'<w:next w:val="Standard"/><w:qFormat/><w:pPr>{ppr}</w:pPr><w:rPr>{rpr}</w:rPr></w:style>')

    toc = '<w:tabs><w:tab w:val="right" w:leader="dot" w:pos="9070"/></w:tabs>'
    return f'''<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<w:styles {W}>
  <w:docDefaults>
    <w:rPrDefault><w:rPr><w:rFonts w:ascii="Arial" w:hAnsi="Arial" w:eastAsia="Arial" w:cs="Arial"/><w:sz w:val="21"/><w:szCs w:val="21"/><w:lang w:val="de-DE"/></w:rPr></w:rPrDefault>
    <w:pPrDefault><w:pPr><w:spacing w:after="140" w:line="276" w:lineRule="auto"/></w:pPr></w:pPrDefault>
  </w:docDefaults>
  <w:style w:type="paragraph" w:default="1" w:styleId="Standard"><w:name w:val="Normal"/><w:qFormat/></w:style>
  {p("berschrift1", "heading 1", f'<w:keepNext/><w:keepLines/><w:spacing w:before="360" w:after="160"/><w:outlineLvl w:val="0"/>', f'<w:b/><w:color w:val="{color}"/><w:sz w:val="34"/>')}
  {p("berschrift2", "heading 2", '<w:keepNext/><w:keepLines/><w:spacing w:before="280" w:after="120"/><w:outlineLvl w:val="1"/>', f'<w:b/><w:color w:val="{color}"/><w:sz w:val="28"/>')}
  {p("berschrift3", "heading 3", '<w:keepNext/><w:keepLines/><w:spacing w:before="240" w:after="80"/><w:outlineLvl w:val="2"/>', '<w:b/><w:color w:val="404040"/><w:sz w:val="24"/>')}
  {p("berschrift4", "heading 4", '<w:keepNext/><w:keepLines/><w:spacing w:before="200" w:after="60"/><w:outlineLvl w:val="3"/>', '<w:b/><w:i/><w:color w:val="404040"/>')}
  {p("Titel", "Title", '<w:spacing w:before="480" w:after="240" w:line="240" w:lineRule="auto"/>', f'<w:b/><w:color w:val="{color}"/><w:sz w:val="56"/>')}
  {p("Untertitel", "Subtitle", '<w:spacing w:after="160"/>', '<w:color w:val="595959"/><w:sz w:val="30"/>')}
  {p("Inhaltsverzeichnisberschrift", "TOC Heading", '<w:outlineLvl w:val="9"/>', "", based="berschrift1")}
  {p("Verzeichnis1", "toc 1", toc + '<w:spacing w:before="120" w:after="40"/>', "<w:b/>")}
  {p("Verzeichnis2", "toc 2", toc + '<w:spacing w:after="40"/><w:ind w:left="220"/>', "")}
  {p("Verzeichnis3", "toc 3", toc + '<w:spacing w:after="40"/><w:ind w:left="440"/>', "")}
  {p("Beschriftung", "caption", '<w:spacing w:before="60" w:after="240"/>', '<w:i/><w:color w:val="595959"/><w:sz w:val="18"/>')}
  {p("Funotentext", "footnote text", '<w:spacing w:after="0" w:line="240" w:lineRule="auto"/>', '<w:sz w:val="17"/>')}
  {p("Zitat", "Quote", f'<w:pBdr><w:left w:val="single" w:sz="18" w:space="8" w:color="{color}"/></w:pBdr><w:ind w:left="284"/>', '<w:i/><w:color w:val="404040"/>')}
  {p("Listenabsatz", "List Paragraph", '<w:spacing w:after="60"/><w:ind w:left="720"/><w:contextualSpacing/>', "")}
  {p("Kopfzeile", "header", '<w:tabs><w:tab w:val="right" w:pos="9070"/></w:tabs><w:spacing w:after="0"/>', '<w:color w:val="7F7F7F"/><w:sz w:val="16"/>')}
  {p("Fuzeile", "footer", '<w:tabs><w:tab w:val="right" w:pos="9070"/></w:tabs><w:spacing w:after="0"/>', '<w:color w:val="7F7F7F"/><w:sz w:val="16"/>')}
  <w:style w:type="character" w:default="1" w:styleId="Absatz-Standardschriftart"><w:name w:val="Default Paragraph Font"/><w:uiPriority w:val="1"/><w:semiHidden/></w:style>
  <w:style w:type="character" w:styleId="Funotenzeichen"><w:name w:val="footnote reference"/><w:rPr><w:vertAlign w:val="superscript"/></w:rPr></w:style>
  <w:style w:type="character" w:styleId="Hyperlink"><w:name w:val="Hyperlink"/><w:rPr><w:color w:val="{color}"/><w:u w:val="single"/></w:rPr></w:style>
  <w:style w:type="table" w:default="1" w:styleId="NormaleTabelle"><w:name w:val="Normal Table"/><w:uiPriority w:val="99"/><w:semiHidden/><w:tblPr><w:tblInd w:w="0" w:type="dxa"/><w:tblCellMar><w:top w:w="0" w:type="dxa"/><w:left w:w="108" w:type="dxa"/><w:bottom w:w="0" w:type="dxa"/><w:right w:w="108" w:type="dxa"/></w:tblCellMar></w:tblPr></w:style>
  <w:style w:type="table" w:styleId="Tabellenraster"><w:name w:val="Table Grid"/><w:basedOn w:val="NormaleTabelle"/><w:uiPriority w:val="39"/><w:pPr><w:spacing w:after="0" w:line="240" w:lineRule="auto"/></w:pPr><w:tblPr><w:tblBorders><w:top w:val="single" w:sz="4" w:space="0" w:color="auto"/><w:left w:val="single" w:sz="4" w:space="0" w:color="auto"/><w:bottom w:val="single" w:sz="4" w:space="0" w:color="auto"/><w:right w:val="single" w:sz="4" w:space="0" w:color="auto"/><w:insideH w:val="single" w:sz="4" w:space="0" w:color="auto"/><w:insideV w:val="single" w:sz="4" w:space="0" w:color="auto"/></w:tblBorders></w:tblPr></w:style>
</w:styles>'''


SETTINGS = f'''<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<w:settings {W}><w:defaultTabStop w:val="709"/><w:characterSpacingControl w:val="doNotCompress"/>
  <w:compat><w:compatSetting w:name="compatibilityMode" w:uri="http://schemas.microsoft.com/office/word" w:val="15"/></w:compat></w:settings>'''

FOOTNOTES = f'''<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<w:footnotes {W}>
  <w:footnote w:type="separator" w:id="-1"><w:p><w:pPr><w:spacing w:after="0" w:line="240" w:lineRule="auto"/></w:pPr><w:r><w:separator/></w:r></w:p></w:footnote>
  <w:footnote w:type="continuationSeparator" w:id="0"><w:p><w:pPr><w:spacing w:after="0" w:line="240" w:lineRule="auto"/></w:pPr><w:r><w:continuationSeparator/></w:r></w:p></w:footnote>
</w:footnotes>'''


def package(path: Path, document: str, style_xml: str, parts: dict[str, str], doc_rels: list[tuple[str, str, str]],
            part_rels: dict[str, list[tuple[str, str, str]]], media: dict[str, bytes]) -> None:
    """Schreibt eine .dotx: document, styles, settings und weitere Teile (Pfad unter word/ → XML)."""
    overrides = {
        "/word/document.xml": TEMPLATE_MAIN,
        "/word/styles.xml": "application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml",
        "/word/settings.xml": "application/vnd.openxmlformats-officedocument.wordprocessingml.settings+xml",
    }
    for name in parts:
        kind = "header" if name.startswith("header") else "footer" if name.startswith("footer") else "footnotes"
        overrides[f"/word/{name}"] = f"application/vnd.openxmlformats-officedocument.wordprocessingml.{kind}+xml"

    content_types = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
                     '<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">'
                     '<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>'
                     '<Default Extension="xml" ContentType="application/xml"/>'
                     '<Default Extension="png" ContentType="image/png"/>'
                     + "".join(f'<Override PartName="{k}" ContentType="{v}"/>' for k, v in overrides.items())
                     + "</Types>")

    def rels(items: list[tuple[str, str, str]]) -> str:
        return ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
                '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
                + "".join(f'<Relationship Id="{i}" Type="{REL}/{t}" Target="{target}"/>' for i, t, target in items)
                + "</Relationships>")

    all_doc_rels = [("rIdStyles", "styles", "styles.xml"), ("rIdSettings", "settings", "settings.xml"), *doc_rels]
    with ZipFile(path, "w", ZIP_DEFLATED) as z:
        z.writestr("[Content_Types].xml", content_types)
        z.writestr("_rels/.rels", rels([("rId1", "officeDocument", "word/document.xml")]))
        z.writestr("word/document.xml", document)
        z.writestr("word/styles.xml", style_xml)
        z.writestr("word/settings.xml", SETTINGS)
        z.writestr("word/_rels/document.xml.rels", rels(all_doc_rels))
        for name, xml in parts.items():
            z.writestr(f"word/{name}", xml)
        for name, items in part_rels.items():
            z.writestr(f"word/_rels/{name}.rels", rels(items))
        for name, data in media.items():
            z.writestr(f"word/media/{name}", data)


def layout(path: Path, version: int) -> None:
    color = "1F4EA0" if version == 1 else "B85C00"
    label = f"Logo {version}"
    header = f'''<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<w:hdr {W}>
  {para(inline_image("rIdLogo", 77, 30, 1, label) + TAB + run(f"Haushalt Muster · {label} · ") + run("{{Titel}}", "<w:b/>"),
        f'<w:pStyle w:val="Kopfzeile"/><w:pBdr><w:bottom w:val="single" w:sz="4" w:space="4" w:color="{color}"/></w:pBdr>')}
</w:hdr>'''
    header_first = f'<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:hdr {W}><w:p/></w:hdr>'
    footer = f'''<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<w:ftr {W}>
  <w:p><w:pPr><w:pStyle w:val="Fuzeile"/></w:pPr>{run("Fassung {{Fassung}} · {{Datum}}")}{TAB}{run("Seite ")}
    <w:fldSimple w:instr=" PAGE "><w:r><w:t>1</w:t></w:r></w:fldSimple>{run(" von ")}
    <w:fldSimple w:instr=" NUMPAGES "><w:r><w:t>1</w:t></w:r></w:fldSimple></w:p>
</w:ftr>'''
    footer_first = f'<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:ftr {W}><w:p/></w:ftr>'
    document = f'''<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<w:document {W}><w:body>
  {para(inline_image("rIdLogo", 360, 140, 2, label), '<w:spacing w:before="1800"/>')}
  {para(run("{{Titel}}"), '<w:pStyle w:val="Titel"/>')}
  {para(run("{{Untertitel}}"), '<w:pStyle w:val="Untertitel"/>')}
  {para(run("{{Autor}} · {{Datum}} · Fassung {{Fassung}}"), f'<w:pBdr><w:top w:val="single" w:sz="24" w:space="8" w:color="{color}"/></w:pBdr><w:spacing w:before="480"/>')}
  {para(run(f"Abnahme-Layout, Vorlagenversion {version}", '<w:color w:val="7F7F7F"/><w:sz w:val="16"/>'))}
  <w:p><w:r><w:br w:type="page"/></w:r></w:p>
  {para(run("{{Inhalt}}"))}
  <w:sectPr>
    <w:headerReference w:type="default" r:id="rIdHeader"/><w:headerReference w:type="first" r:id="rIdHeaderFirst"/>
    <w:footerReference w:type="default" r:id="rIdFooter"/><w:footerReference w:type="first" r:id="rIdFooterFirst"/>
    <w:pgSz w:w="11906" w:h="16838"/><w:pgMar w:top="1814" w:right="1418" w:bottom="1418" w:left="1418" w:header="709" w:footer="709" w:gutter="0"/>
    <w:titlePg/>
  </w:sectPr>
</w:body></w:document>'''
    package(path, document, styles(color),
            {"header1.xml": header, "header2.xml": header_first, "footer1.xml": footer, "footer2.xml": footer_first, "footnotes.xml": FOOTNOTES},
            [("rIdHeader", "header", "header1.xml"), ("rIdHeaderFirst", "header", "header2.xml"),
             ("rIdFooter", "footer", "footer1.xml"), ("rIdFooterFirst", "footer", "footer2.xml"),
             ("rIdFootnotes", "footnotes", "footnotes.xml"), ("rIdLogo", "image", "media/logo.png")],
            {"header1.xml": [("rIdLogo", "image", "media/logo.png")]},
            {"logo.png": logo_png(version)})


def kuendigung(path: Path) -> None:
    """Word-Brief zum Ausfüllen beim Anlegen; mehrzeilige Werte werden Zeilenumbrüche."""
    small = '<w:sz w:val="16"/>'
    body = "".join([
        para(run("{{Absender.Name}}", "<w:b/>"), '<w:jc w:val="right"/><w:spacing w:after="0"/>'),
        para(run("{{Absender.Adresse}}"), '<w:jc w:val="right"/><w:spacing w:after="600"/>'),
        para(run("{{Absender.Zeile}}", small + "<w:u w:val=\"single\"/>"), '<w:spacing w:after="60"/>'),
        para(run("{{Empfänger.Adresse}}"), '<w:spacing w:after="600"/>'),
        para(run("{{Datum}}"), '<w:jc w:val="right"/><w:spacing w:after="360"/>'),
        para(run("Kündigung meiner {{Eintrag.Titel}}, Versicherungsnummer {{Eintrag.policyNumber}}", "<w:b/>"), '<w:spacing w:after="360"/>'),
        para(run("Sehr geehrte Damen und Herren,")),
        para(run("hiermit kündige ich den Vertrag mit der Versicherungsnummer {{Eintrag.policyNumber}} bei der "
                 "{{Eintrag.insurer}} fristgerecht zum nächstmöglichen Termin.")),
        para(run("Bitte bestätigen Sie mir die Kündigung und den Zeitpunkt, zu dem der Vertrag endet, schriftlich.")),
        para(run("Mit freundlichen Grüßen"), '<w:spacing w:before="240" w:after="720"/>'),
        para(run("{{Absender.Name}}")),
    ])
    document = f'''<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<w:document {W}><w:body>{body}
  <w:sectPr><w:pgSz w:w="11906" w:h="16838"/><w:pgMar w:top="1417" w:right="1134" w:bottom="1134" w:left="1417" w:header="709" w:footer="709" w:gutter="0"/></w:sectPr>
</w:body></w:document>'''
    package(path, document, styles("000000"), {}, [], {}, {})


# ---------------------------------------------------------------- Markdown

def markdown() -> str:
    picture = base64.b64encode(small_picture()).decode("ascii")
    return f"""---
title: Export aus einem anderen Programm
tags: [haus, heizung]
---

# Heizung und Haustechnik

Diese Datei stammt aus einem anderen Programm. Beim Übernehmen nach myDocs fallen der Vorspann, das HTML und die
fremden Bilder mit Hinweis weg; das eingebettete Bild bleibt und wird beim Bearbeiten eine Anlage.

## Heizung

Gas-Brennwerttherme im Keller, Baujahr 2014. Wartung jährlich im Herbst[^wartung].

| Teil | Hersteller | Baujahr |
| :--- | :--- | ---: |
| Therme | Musterwärme | 2014 |
| Speicher | Musterwärme | 2014 |
| Pumpe | Pumpenbau | 2019 |

### Sommerbetrieb

- Heizkreis aus
- Warmwasser an
  - Speicher 55 °C

##### Sehr tiefe Überschrift

Sie wird beim Übernehmen fetter Text.

## Elektrik

Unterverteilung im Flur. <span style="color:red">Dieser Satz steht in HTML-Tags</span>, die Tags fallen weg.

![Eingebettetes Bild](data:image/png;base64,{picture})

![Bild von einem fremden Server](https://example.com/bild.png)

![Bild neben der Datei](bilder/zaehler.jpg)

## Wasser

Hauptabsperrhahn hinter der Kellertür.

[^wartung]: Wartungsvertrag mit dem Installateur, Kündigung bis 30.09.
"""


def main() -> None:
    target = Path(sys.argv[1] if len(sys.argv) > 1 else "TestResults/abnahme-m7")
    target.mkdir(parents=True, exist_ok=True)
    kuendigung(target / "Kündigung (Abnahme).dotx")
    layout(target / "Abnahme-Layout v1.dotx", 1)
    layout(target / "Abnahme-Layout v2.dotx", 2)
    (target / "Heizung und Haustechnik.md").write_text(markdown(), encoding="utf-8")
    for file in sorted(target.iterdir()):
        print(file.resolve())


if __name__ == "__main__":
    main()
