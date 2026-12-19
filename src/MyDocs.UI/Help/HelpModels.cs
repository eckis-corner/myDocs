namespace MyDocs.UI.Help;

/// <summary>Eine Aufgabe im Tutorial (275, 276), zum Abhaken.</summary>
/// <param name="Id">Kurzname, unter dem der Fortschritt gespeichert wird (<c>kapitel:schritt</c>); in allen Sprachen gleich, nie umbenennen.</param>
/// <param name="Text">Was zu tun ist, in eingeschränktem Markdown (<see cref="HelpMarkdown"/>).</param>
/// <param name="Page">Wohin „Hier hin“ führt, relativ zur Basisadresse; <c>./</c> für die Übersicht (aus einer leeren Adresse macht MudBlazor keinen Link), null ohne Knopf.</param>
/// <param name="Check">
/// Woran sich die Aufgabe von selbst abhakt: eine Aktion des Protokolls wie <c>task-closed</c>, für neue Einträge mit Art
/// wie <c>object-created:insurance</c>, mehrere durch <c>|</c> getrennt. <see cref="TutorialStep.HelpOpened"/> hakt beim Öffnen
/// der Anleitung ab. Null: nur von Hand.
/// </param>
/// <param name="Role">Die Rolle, ohne die sich die Aufgabe nicht ausführen lässt; angemeldet sieht sie nur, wer sie hat.</param>
public sealed record TutorialStep(string Id, string Title, string Text, string? Page = null, string? Check = null, string? Role = null)
{
    /// <summary>Hakt ab, sobald die Anleitung im Hilfefenster aufgeht.</summary>
    public const string HelpOpened = "help";
}

/// <summary>Ein Kapitel des Tutorials, auf dem Weg vom ersten Anmelden bis zum gepflegten Bestand.</summary>
/// <param name="Id">Kurzname für den Einsprung über <c>tutorial?chapter=…</c>; in allen Sprachen gleich.</param>
/// <param name="Intro">Der Kernsatz des Kapitels, in eingeschränktem Markdown (<see cref="HelpMarkdown"/>).</param>
/// <param name="Steps">Die Aufgaben in ihrer Reihenfolge.</param>
/// <param name="Topics">Kurznamen der Themen der Anleitung, in denen es ausführlicher steht.</param>
/// <param name="Role">Die Rolle, ohne die sich das Kapitel nicht ausführen lässt; angemeldet sieht es nur, wer sie hat. Leer: für alle.</param>
public sealed record TutorialChapter(string Id, string Title, string Icon, string Intro, TutorialStep[] Steps, string[] Topics, string? Role = null);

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

/// <summary>Tutorial und Anleitung in einer Sprache.</summary>
public sealed record HelpTexts(TutorialChapter[] Tutorial, GuidePart[] Guide);
