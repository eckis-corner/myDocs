using System.Globalization;
using MyDocs.Shared;

namespace MyDocs.UI.Help;

/// <summary>
/// Erste Schritte, Anleitungen und Hilfe von myDocs (224, 293). Anders als die kurzen Texte der Oberfläche stehen sie nicht
/// in <c>tools/resources.py</c>, sondern je Sprache in eigenen Dateien: <c>HelpFirstSteps.*.cs</c>, <c>HelpContent.*.cs</c>
/// (Anleitungen) und <c>HelpWindows.*.cs</c> (Hilfe je Fenster). Beide Sprachen sind gleich gegliedert, mit denselben
/// Kurznamen; ein Test hält das fest. Wer ein Fenster ändert, ändert auch seine Hilfe, in beiden Sprachen.
/// </summary>
public static partial class HelpContent
{
    /// <summary>Kurzname des Teils der Anleitung, der immer zuletzt steht.</summary>
    public const string AdministrationPart = "verwaltung";

    private static readonly Lazy<HelpTexts> GermanTexts = new(() => Ordered(German()));
    private static readonly Lazy<HelpTexts> EnglishTexts = new(() => Ordered(English()));

    /// <summary>Die Texte in der Sprache der Oberfläche.</summary>
    public static HelpTexts Current => For(CultureInfo.CurrentUICulture.Name);

    /// <summary>Ein Thema der Anleitung nach seinem Kurznamen; null, wenn es keins gibt.</summary>
    public static GuideTopic? Topic(string id) => Current.Guide.SelectMany(p => p.Topics).FirstOrDefault(t => t.Id == id);

    /// <summary>Die Hilfe zu einem Fenster nach seinem Kurznamen; null, wenn es keine gibt.</summary>
    public static HelpWindow? Window(string? id) => Current.Windows.FirstOrDefault(w => w.Id == id);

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

    /// <summary>Die Einstellungen stehen in den Anleitungen immer am Ende: Sie betreffen nur Administratoren.</summary>
    private static HelpTexts Ordered(HelpTexts texts) =>
        texts with { Guide = [.. texts.Guide.Where(p => p.Id != AdministrationPart), .. texts.Guide.Where(p => p.Id == AdministrationPart)] };
}
