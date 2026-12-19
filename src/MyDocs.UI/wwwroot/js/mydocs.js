// Kleine Hilfsfunktionen für JS-Interop. Kein Inline-Skript, damit die Content Security Policy strikt bleiben kann.
window.myDocs = {
    getStoredCulture: () => window.localStorage.getItem("mydocs.culture"),
    setStoredCulture: (culture) => window.localStorage.setItem("mydocs.culture", culture),
    // Hilfefenster: Ansicht, Thema und Kapitel je Konto, nur in diesem Browser; der Fortschritt im Tutorial liegt am Konto (276).
    getHelpState: (user) => window.localStorage.getItem("mydocs.help." + user),
    setHelpState: (user, state) => window.localStorage.setItem("mydocs.help." + user, state),
    // Leseposition im Hilfefenster: je Ansicht, solange die App läuft; die letzte auch über ein Neuladen hinweg.
    keepHelpPosition: (() => {
        const stored = "mydocs.helpPosition";
        const positions = new Map();
        try {
            const last = JSON.parse(window.localStorage.getItem(stored));
            if (last) {
                positions.set(last.key, last.top);
            }
        } catch { /* Unlesbar: Es beginnt oben. */ }
        return (element, key, startsAtTop) => {
            if (!element) {
                return;
            }
            const save = () => {
                positions.set(key, element.scrollTop);
                window.localStorage.setItem(stored, JSON.stringify({ key, top: element.scrollTop }));
            };
            element.onscroll = null;
            element.scrollTop = startsAtTop ? 0 : positions.get(key) ?? 0;
            save();
            let timer = 0;
            element.onscroll = () => {
                window.clearTimeout(timer);
                timer = window.setTimeout(() => { if (element.isConnected && element.dataset.view === key) { save(); } }, 150);
            };
        };
    })(),
    // Breite von Seitenleiste und Hilfefenster: Griff am Rand, Pfeiltasten, Doppelklick für den Anfangswert. Nur in diesem Browser.
    attachResizer: (handle, panel) => {
        if (!handle || handle.dataset.ready) {
            return;
        }
        handle.dataset.ready = "1";
        const size = window.myDocs.panelSizes[panel];
        const fromLeft = panel === "nav";
        const shown = () => Math.round(handle.parentElement.closest(".mud-drawer").getBoundingClientRect().width);
        const announce = () => handle.setAttribute("aria-valuenow", shown());
        const set = (width) => {
            const limit = Math.min(size.max, Math.floor(window.innerWidth * size.share));
            window.myDocs.applyPanelSize(panel, Math.round(Math.min(Math.max(width, size.min), limit)));
            announce();
        };
        const save = () => window.localStorage.setItem("mydocs.width." + panel, shown());
        handle.setAttribute("aria-valuemin", size.min);
        handle.setAttribute("aria-valuemax", size.max);
        announce();
        handle.addEventListener("pointerdown", (event) => {
            if (event.button !== 0) {
                return;
            }
            event.preventDefault();
            const start = event.clientX;
            const before = shown();
            let moved = false;
            handle.setPointerCapture(event.pointerId);
            handle.classList.add("mydocs-resizer-active");
            document.documentElement.classList.add("mydocs-resizing");
            const move = (e) => { moved = true; set(before + (fromLeft ? e.clientX - start : start - e.clientX)); };
            const end = () => {
                handle.removeEventListener("pointermove", move);
                handle.removeEventListener("pointerup", end);
                handle.removeEventListener("pointercancel", end);
                handle.classList.remove("mydocs-resizer-active");
                document.documentElement.classList.remove("mydocs-resizing");
                if (moved) {
                    save();
                }
            };
            handle.addEventListener("pointermove", move);
            handle.addEventListener("pointerup", end);
            handle.addEventListener("pointercancel", end);
        });
        handle.addEventListener("dblclick", () => {
            window.localStorage.removeItem("mydocs.width." + panel);
            window.myDocs.applyPanelSize(panel, null);
            announce();
        });
        handle.addEventListener("keydown", (event) => {
            const step = { ArrowLeft: -20, ArrowRight: 20 }[event.key];
            if (step) {
                event.preventDefault();
                // Ohne Übergang, sonst mäße der nächste Tastendruck eine Zwischenbreite.
                document.documentElement.classList.add("mydocs-resizing");
                set(shown() + (fromLeft ? step : -step));
                save();
                document.documentElement.classList.remove("mydocs-resizing");
            }
        });
    },
    panelSizes: { nav: { min: 200, max: 480, share: 0.35 }, help: { min: 300, max: 800, share: 0.45 } },
    applyPanelSize: (panel, width) => {
        const name = `--mydocs-${panel}-width`;
        if (width) {
            document.documentElement.style.setProperty(name, width + "px");
        } else {
            document.documentElement.style.removeProperty(name);
        }
    },
    hasRoomForHelp: () => window.matchMedia("(min-width: 960px)").matches,
    getBrowserLanguage: () => navigator.language || "de",
    setDocumentLanguage: (culture) => { document.documentElement.lang = culture; },
    // Heller Modus: Orange als Schriftfarbe wird dunkler, damit der Kontrast reicht (app.css).
    setLightMode: (light) => { document.documentElement.classList.toggle("mydocs-light", light); },
    print: () => window.print(),
    copyText: async (text) => {
        try {
            await navigator.clipboard.writeText(text);
            return true;
        } catch {
            return false;
        }
    },
    // Aktivierungslink: Das Token steht hinter #, damit es in keinem Server-Protokoll landet.
    getFragment: () => window.location.hash.length > 1 ? window.location.hash.substring(1) : null
};

// Gemerkte Breiten gelten schon vor dem ersten Zeichnen, damit nichts springt.
for (const panel of Object.keys(window.myDocs.panelSizes)) {
    const width = Number(window.localStorage.getItem("mydocs.width." + panel));
    if (width > 0) {
        window.myDocs.applyPanelSize(panel, width);
    }
}
