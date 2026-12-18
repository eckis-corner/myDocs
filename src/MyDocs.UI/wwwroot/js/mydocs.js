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
