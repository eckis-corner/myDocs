"""Stempel „ENTWURF“ schräg über jede Seite eines PDF (311).

Aufruf: python3 stamp.py <in.pdf> <out.pdf>
pikepdf kommt mit OCRmyPDF. Der Stempel ist Vektortext in Helvetica-Bold (Standardschrift, nichts einzubetten),
grau und halbtransparent über dem Inhalt, passend zu Größe und Drehung jeder Seite.
"""
import math
import sys

import pikepdf
from pikepdf import Dictionary, Name

TEXT = b"ENTWURF"
# Breite von „ENTWURF“ in Helvetica-Bold, in Tausendsteln der Schriftgröße (AFM: E T/N W U R F).
WIDTH = (667 + 722 + 611 + 944 + 722 + 722 + 611) / 1000
CAP_HEIGHT = 0.718


def stamp(pdf, page, font, state):
    x0, y0, x1, y1 = (float(v) for v in page.cropbox)
    x0, x1, y0, y1 = min(x0, x1), max(x0, x1), min(y0, y1), max(y0, y1)
    width, height = x1 - x0, y1 - y0
    rotate = int(page.obj.get("/Rotate", 0) or 0) % 360
    seen = (height, width) if rotate in (90, 270) else (width, height)
    # Entlang der Diagonale der sichtbaren Seite, von links unten nach rechts oben.
    slope = math.atan2(seen[1], seen[0])
    size = 0.72 * math.hypot(*seen) / WIDTH
    # Bei sehr breiten Seiten darf die Schrift nicht höher werden als ein Drittel der kurzen Seite.
    size = min(size, min(seen) / 3 / CAP_HEIGHT)
    angle = slope + math.radians(rotate)
    cos, sin = math.cos(angle), math.sin(angle)
    dx, dy = -WIDTH * size / 2, -CAP_HEIGHT * size / 2
    x = (x0 + x1) / 2 + dx * cos - dy * sin
    y = (y0 + y1) / 2 + dx * sin + dy * cos

    font_name = page.add_resource(font, Name.Font)
    state_name = page.add_resource(state, Name.ExtGState)
    content = b"q %s gs 0.45 g BT %s %.3f Tf %.5f %.5f %.5f %.5f %.3f %.3f Tm (%s) Tj ET Q" % (
        str(state_name).encode(), str(font_name).encode(), size, cos, sin, -sin, cos, x, y, TEXT)
    # Der bisherige Inhalt bekommt eigene Klammern, damit seine Transformationen den Stempel nicht verschieben.
    page.contents_add(pdf.make_stream(b"q\n"), prepend=True)
    page.contents_add(pdf.make_stream(b"\nQ\n" + content))


def main():
    with pikepdf.open(sys.argv[1]) as pdf:
        font = pdf.make_indirect(Dictionary(Type=Name.Font, Subtype=Name.Type1, BaseFont=Name("/Helvetica-Bold"), Encoding=Name.WinAnsiEncoding))
        state = pdf.make_indirect(Dictionary(Type=Name.ExtGState, ca=0.3, CA=0.3))
        for page in pdf.pages:
            stamp(pdf, page, font, state)
        pdf.save(sys.argv[2])


main()
