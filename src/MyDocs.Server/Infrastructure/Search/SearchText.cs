using System.Globalization;
using System.Text;
using MyCommon.Catalog;
using MyDocs.Server.Data;
using MyDocs.Shared.Objects;

namespace MyDocs.Server.Infrastructure.Search;

/// <summary>
/// Suchtext eines Objekts oder Dokuments (25): Titel, Art, Feldwerte und Notizen. Auswahlwerte stehen mit ihrer
/// deutschen und englischen Bezeichnung darin, IBANs auch gruppiert, Beträge auch mit Komma, damit die Suche nach dem
/// fragt, was Menschen sehen, nicht nach den gespeicherten Schlüsseln. Ein Ja/Nein-Feld mit „Ja“ steht mit seiner
/// Bezeichnung darin (etwa „Steuerlich relevant“), Dokumente mit Dokumentart, Steuerkategorie und Steuerjahr (180).
/// </summary>
internal static class SearchText
{
    private static readonly System.Resources.ResourceManager Texts = new(typeof(MyDocs.UI.Resources.SharedResource));

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de");
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

    public static string For(DocObject item)
    {
        var text = new StringBuilder();
        Add(text, item.Title);
        var type = MyDocsCatalog.Lookup(item.TypeKey);
        if (type is not null)
        {
            Add(text, CatalogTexts.Find($"Type_{type.Key}", German));
            Add(text, CatalogTexts.Find($"Type_{type.Key}", English));
        }

        foreach (var (key, value) in item.Fields)
        {
            var field = type?.Field(key);
            switch (field?.Type)
            {
                case FieldType.Choice when field.OptionSet is not null:
                    Add(text, CatalogTexts.Find($"Option_{field.OptionSet}_{value}", German));
                    Add(text, CatalogTexts.Find($"Option_{field.OptionSet}_{value}", English));
                    break;
                case FieldType.YesNo:
                    if (value == "true")
                    {
                        Add(text, CatalogTexts.Find($"Field_{key}", German));
                        Add(text, CatalogTexts.Find($"Field_{key}", English));
                    }

                    break;
                case FieldType.Reference:
                    // Verweise sind IDs.
                    break;
                case FieldType.Iban:
                    Add(text, value);
                    Add(text, FieldValues.GroupIban(value));
                    break;
                case FieldType.Money or FieldType.Number or FieldType.Percent when FieldValues.TryNumber(value, out var number):
                    Add(text, value);
                    Add(text, number.ToString("0.##", German));
                    break;
                default:
                    Add(text, value);
                    break;
            }
        }

        Add(text, item.Notes);
        return text.ToString().Trim();
    }

    /// <param name="kindName">Eigener Name der Dokumentart (253); ersetzt die eingebaute Übersetzung.</param>
    public static string For(Document document, IEnumerable<string> fileNames, string? kindName = null)
    {
        var text = new StringBuilder();
        Add(text, document.Title);
        Add(text, document.Note);
        if (kindName is not null)
        {
            Add(text, kindName);
        }
        else if (document.Kind is { } kind && MyDocs.Shared.Documents.DocumentKinds.IsBuiltIn(kind))
        {
            Both(text, $"DocumentKind_{kind}");
        }

        if (document.TaxYear is { } year)
        {
            Add(text, string.Format(German, "{0} {1}", Texts.GetString("TaxYearLabel", German), year));
            Add(text, string.Format(English, "{0} {1}", Texts.GetString("TaxYearLabel", English), year));
            Both(text, $"TaxCategory_{document.TaxCategory ?? MyDocs.Shared.Documents.TaxCategories.Other}");
        }

        foreach (var name in fileNames.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            Add(text, name);
        }

        return text.ToString().Trim();
    }

    /// <summary>Ein Text der Oberfläche auf Deutsch und Englisch.</summary>
    private static void Both(StringBuilder text, string key)
    {
        Add(text, Texts.GetString(key, German));
        Add(text, Texts.GetString(key, English));
    }

    private static void Add(StringBuilder text, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            text.Append(value.Trim()).Append('\n');
        }
    }
}

/// <summary>Funktion <c>word_similarity</c> aus <c>pg_trgm</c> für Abfragen in EF Core (Teilwörter und Tippfehler).</summary>
public static class SearchFunctions
{
    public static double WordSimilarity(string query, string text) => throw new InvalidOperationException("Nur in Abfragen.");
}
