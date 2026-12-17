using System.Globalization;
using MyDocs.Shared;

namespace MyDocs.UI.Help;

/// <summary>
/// Erste Schritte (früher Tutorial) und Anleitung von myDocs, aufgebaut wie in myLife (Entscheidung 224). Anders als die kurzen Texte der
/// Oberfläche stehen sie nicht in <c>tools/resources.py</c>, sondern je Sprache in einer eigenen Datei
/// (<c>HelpContent.De.cs</c>, <c>HelpContent.En.cs</c>). Beide Sprachen haben dieselben Kapitel, Teile und Themen mit
/// denselben Kurznamen; ein Test hält das fest. Wer einen Ablauf ändert, ändert ihn in den Ersten Schritten und in der Anleitung,
/// in beiden Sprachen.
/// </summary>
public static partial class HelpContent
{
    /// <summary>Kurzname des Teils der Anleitung, der immer zuletzt steht.</summary>
    public const string AdministrationPart = "verwaltung";

    /// <summary>Kurzname des Kapitels der Ersten Schritte, das immer zuletzt steht.</summary>
    public const string AdministrationChapter = "verwaltung";

    /// <summary>Kurzname des Kapitels, das bei der ersten Anmeldung von selbst aufgeht.</summary>
    public const string WelcomeChapter = "willkommen";

    private static readonly Lazy<HelpTexts> GermanTexts = new(() => Ordered(German()));
    private static readonly Lazy<HelpTexts> EnglishTexts = new(() => Ordered(English()));

    /// <summary>Die Texte in der Sprache der Oberfläche.</summary>
    public static HelpTexts Current => For(CultureInfo.CurrentUICulture.Name);

    /// <summary>Ein Thema der Anleitung nach seinem Kurznamen; null, wenn es keins gibt.</summary>
    public static GuideTopic? Topic(string id) => Current.Guide.SelectMany(p => p.Topics).FirstOrDefault(t => t.Id == id);

    /// <summary>Die Teile mit den Themen, in denen alle Begriffe vorkommen, wie in der Volltextsuche; ohne Suche alle.</summary>
    public static IReadOnlyList<(GuidePart Part, GuideTopic[] Topics)> Search(string? search)
    {
        var terms = (search ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return [.. Current.Guide.Select(p => (p, p.Topics.Where(t => Matches(t, terms)).ToArray())).Where(x => x.Item2.Length > 0)];
    }

    private static bool Matches(GuideTopic topic, string[] terms)
    {
        string[] texts = [topic.Title, topic.Who, topic.Intro, .. topic.Steps, .. topic.Notes];
        return terms.All(term => texts.Any(t => t.Contains(term, StringComparison.CurrentCultureIgnoreCase)));
    }

    /// <summary>Die Texte für eine Sprache wie „de“ oder „en-GB“; für unbekannte Sprachen Deutsch.</summary>
    public static HelpTexts For(string? culture) =>
        SupportedCultures.Resolve(culture) == "en" ? EnglishTexts.Value : GermanTexts.Value;

    /// <summary>Alle Sprachen, für Tests.</summary>
    public static IReadOnlyDictionary<string, HelpTexts> All => new Dictionary<string, HelpTexts>
    {
        ["de"] = GermanTexts.Value,
        ["en"] = EnglishTexts.Value,
    };

    /// <summary>Die Verwaltung steht in Ersten Schritten und Anleitung immer am Ende: Sie betrifft nur Administratoren.</summary>
    private static HelpTexts Ordered(HelpTexts texts) => new(
        [.. texts.Tutorial.Where(c => c.Id != AdministrationChapter), .. texts.Tutorial.Where(c => c.Id == AdministrationChapter)],
        [.. texts.Guide.Where(p => p.Id != AdministrationPart), .. texts.Guide.Where(p => p.Id == AdministrationPart)]);
}
