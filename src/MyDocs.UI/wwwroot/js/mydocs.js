// Kleine Hilfsfunktionen für JS-Interop. Kein Inline-Skript, damit die Content Security Policy strikt bleiben kann.
window.myDocs = {
    getStoredCulture: () => window.localStorage.getItem("mydocs.culture"),
    setStoredCulture: (culture) => window.localStorage.setItem("mydocs.culture", culture),
    // Hilfefenster: Ansicht und Fortschritt der Ersten Schritte, je Konto, nur in diesem Browser.
    getHelpState: (user) => window.localStorage.getItem("mydocs.help." + user),
    setHelpState: (user, state) => window.localStorage.setItem("mydocs.help." + user, state),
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
