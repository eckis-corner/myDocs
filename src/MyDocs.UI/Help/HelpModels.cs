namespace MyDocs.UI.Help;

/// <summary>Woran die Ersten Schritte einen Schritt selbst als erledigt erkennen.</summary>
public enum StepCheck
{
    /// <summary>Nur von Hand abhaken.</summary>
    Manual,

    /// <summary>Abgehakt, sobald eine Seite aus <see cref="TutorialStep.Page"/> geöffnet wird.</summary>
    PageOpened,

    /// <summary>Abgehakt, sobald im Hilfefenster der Reiter „Hilfe“ geöffnet wird.</summary>
    HelpOpened,
}

/// <summary>Ein Schritt der Ersten Schritte zum Abhaken.</summary>
/// <param name="Text">Was zu tun ist, in eingeschränktem Markdown (<see cref="HelpMarkdown"/>).</param>
/// <param name="Page">
/// Für <see cref="StepCheck.PageOpened"/>: die Adresse relativ zur Basis, leer für die Übersicht. Mehrere stehen durch
/// <c>|</c> getrennt, <c>*</c> steht für genau einen Abschnitt, etwa eine Id.
/// </param>
public sealed record TutorialStep(string Title, string Text, StepCheck Check = StepCheck.Manual, string? Page = null);

/// <summary>Ein Modul der Ersten Schritte: ein Kapitel auf dem Weg von der Einrichtung bis zum aufgeräumten Haushalt.</summary>
/// <param name="Id">Kurzname für den Einsprung über <c>tutorial?chapter=…</c> und den Fortschritt; in allen Sprachen gleich.</param>
/// <param name="Intro">Der Kernsatz des Moduls, in eingeschränktem Markdown (<see cref="HelpMarkdown"/>).</param>
/// <param name="Steps">Die Schritte in ihrer Reihenfolge. Der Fortschritt merkt sich ihre Nummer: neue Schritte hinten anfügen.</param>
/// <param name="Topics">Kurznamen der Themen der Anleitung, in denen es ausführlicher steht.</param>
/// <param name="Role">Die Rolle, ohne die sich das Modul nicht ausführen lässt; angemeldet sieht es nur, wer sie hat. Leer: für alle.</param>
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

/// <summary>Erste Schritte und Anleitung in einer Sprache.</summary>
public sealed record HelpTexts(TutorialChapter[] Tutorial, GuidePart[] Guide);
