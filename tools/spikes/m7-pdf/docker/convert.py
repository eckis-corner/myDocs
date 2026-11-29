"""DOCX -> PDF mit LibreOffice über UNO (Spike M7.0).

Aufruf: python3 convert.py <in.docx> <out.pdf> <plain|update>
  plain   nur laden und als PDF speichern (wie soffice --convert-to pdf)
  update  vorher alle Verzeichnisse und Felder aktualisieren, zweimal, weil das Verzeichnis selbst Seiten verschieben kann
"""
import os
import subprocess
import sys
import time

import uno
from com.sun.star.beans import PropertyValue


def prop(name, value):
    p = PropertyValue()
    p.Name = name
    p.Value = value
    return p


def main():
    source, target, mode = sys.argv[1], sys.argv[2], sys.argv[3]
    pipe = "mydocs%d" % os.getpid()
    office = subprocess.Popen([
        "soffice", "--headless", "--invisible", "--norestore", "--nologo", "--nolockcheck", "--nodefault",
        "-env:UserInstallation=file:///tmp/lo-profile-%d" % os.getpid(),
        "--accept=pipe,name=%s;urp;" % pipe,
    ])
    started = time.time()
    local = uno.getComponentContext()
    resolver = local.ServiceManager.createInstanceWithContext("com.sun.star.bridge.UnoUrlResolver", local)
    ctx = None
    for _ in range(300):
        try:
            ctx = resolver.resolve("uno:pipe,name=%s;urp;StarOffice.ComponentContext" % pipe)
            break
        except Exception:
            time.sleep(0.1)
    if ctx is None:
        raise SystemExit("soffice nicht erreichbar")
    ready = time.time()

    desktop = ctx.ServiceManager.createInstanceWithContext("com.sun.star.frame.Desktop", ctx)
    doc = desktop.loadComponentFromURL(uno.systemPathToFileUrl(os.path.abspath(source)), "_blank", 0,
                                       (prop("Hidden", True), prop("ReadOnly", True)))
    loaded = time.time()
    if mode == "update":
        for _ in range(2):
            indexes = doc.getDocumentIndexes()
            for i in range(indexes.getCount()):
                indexes.getByIndex(i).update()
            doc.getTextFields().refresh()
            doc.refresh()
    updated = time.time()
    doc.storeToURL(uno.systemPathToFileUrl(os.path.abspath(target)), (prop("FilterName", "writer_pdf_Export"),))
    stored = time.time()
    doc.close(True)
    try:
        desktop.terminate()
    except Exception:
        pass
    office.wait(timeout=60)
    print("start=%.2fs load=%.2fs update=%.2fs export=%.2fs" % (ready - started, loaded - ready, updated - loaded, stored - updated))


main()
