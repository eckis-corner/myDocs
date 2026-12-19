namespace MyDocs.UI.Help;

/// <summary>Ein Punkt der Ersten Schritte (293), zum Abhaken.</summary>
/// <param name="Id">
/// Kurzname, unter dem der Fortschritt gespeichert wird; in allen Sprachen gleich, nie umbenennen. Die Form
/// <c>kapitel:schritt</c> stammt aus dem Tutorial bis 1.8, damit Haken von dort weiter gelten.
/// </param>
/// <param name="Text">Was zu tun ist, in eingeschränktem Markdown (<see cref="HelpMarkdown"/>).</param>
/// <param name="Page">Wohin der Knopf führt, relativ zur Basisadresse; <c>./</c> für die Übersicht (aus einer leeren Adresse macht MudBlazor keinen Link).</param>
/// <param name="PageName">Wie diese Seite im Menü heißt.</param>
/// <param name="Topics">Kurznamen der Anleitungen, in denen es ausführlicher steht.</param>
/// <param name="Check">
/// Woran sich der Punkt von selbst abhakt: eine Aktion des Protokolls wie <c>task-closed</c>, für neue Einträge mit Art
/// wie <c>object-created:insurance</c>, mehrere durch <c>|</c> getrennt. Null: nur von Hand.
/// </param>
/// <param name="Role">Die Rolle, ohne die sich der Punkt nicht ausführen lässt; angemeldet sieht ihn nur, wer sie hat.</param>
public sealed record FirstStep(string Id, string Title, string Icon, string Text, string Page, string PageName, string[] Topics, string? Check = null, string? Role = null);

/// <summary>Die Hilfe zu einem Fenster (293): was darauf steht und was die einzelnen Funktionen tun.</summary>
/// <param name="Id">Kurzname, mit dem Seiten, Reiter und Dialoge sich anmelden (<c>WindowHelp.Window</c>); in allen Sprachen gleich.</param>
/// <param name="Title">Name des Fensters; Seiten und Dialoge mit eigenem Titel zeigen stattdessen diesen.</param>
/// <param name="Intro">Wozu das Fenster da ist, in eingeschränktem Markdown.</param>
/// <param name="Functions">Die Funktionen: Beschriftung wie in der Oberfläche und Erklärung in eingeschränktem Markdown.</param>
public sealed record HelpWindow(string Id, string Title, string Intro, (string Name, string Text)[] Functions);

/// <summary>Ein Thema der Anleitung: ein Ablauf, so wie man ihn in myDocs durchgeht.</summary>
/// <param name="Id">Kurzname für den Einsprung über <c>guide?topic=…</c>; in allen Sprachen gleich.</param>
/// <param name="Who">Wer den Ablauf ausführt, in Worten.</param>
/// <param name="Intro">Worum es geht, in eingeschränktem Markdown.</param>
/// <param name="Steps">Die Schritte in ihrer Reihenfolge, je einer in eingeschränktem Markdown.</param>
/// <param name="Notes">Was überraschen kann, in eingeschränktem Markdown.</param>
/// <param name="Page">Die Seite, auf der der Ablauf beginnt, relativ zur Basisadresse (ohne führenden Schrägstrich).</param>
/// <param name="PageName">Wie diese Seite im Menü heißt.</param>
public sealed record GuideTopic(
    string Id,
    string Title,
    string Icon,
    string Who,
    string Intro,
    string[] Steps,
    string[] Notes,
    string? Page = null,
    string? PageName = null);

/// <summary>Ein Teil der Anleitung mit seinen Themen.</summary>
/// <param name="Id">Kurzname des Teils; in allen Sprachen gleich.</param>
public sealed record GuidePart(string Id, string Title, string Description, GuideTopic[] Topics);

/// <summary>Die drei Bereiche des Hilfefensters in einer Sprache: Erste Schritte, Anleitungen und Hilfe je Fenster.</summary>
public sealed record HelpTexts(FirstStep[] FirstSteps, GuidePart[] Guide, HelpWindow[] Windows);
