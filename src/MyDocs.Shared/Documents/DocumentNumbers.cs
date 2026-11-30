using System.Globalization;

namespace MyDocs.Shared.Documents;

/// <summary>
/// Dokumentnummer (234): ein Zähler über alle Dokumente, angezeigt als <c>D-000123</c>. Vergeben beim Anlegen, nie neu
/// vergeben, auch nicht nach dem Löschen.
/// </summary>
public static class DocumentNumbers
{
    public const string Prefix = "D-";

    public static string Format(long number) => Prefix + number.ToString("000000", CultureInfo.InvariantCulture);

    /// <summary>Liest <c>D-000123</c>, <c>d-123</c> oder <c>D123</c>; eine Zahl ohne Präfix ist keine Dokumentnummer.</summary>
    public static bool TryParse(string? text, out long number)
    {
        number = 0;
        var value = text?.Trim();
        if (value is null || value.Length < 2 || char.ToUpperInvariant(value[0]) != 'D')
        {
            return false;
        }

        var digits = value[1] == '-' ? value[2..] : value[1..];
        return digits.Length is > 0 and <= 12 && digits.All(char.IsAsciiDigit)
            && long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number > 0;
    }
}

/// <summary>Ziel eines Links <c>[[dokument:…]]</c> (195): die Kennung oder die Dokumentnummer (234).</summary>
public sealed record DocumentLinkTarget(Guid? Id, long? Number)
{
    public static DocumentLinkTarget? Parse(string? text) =>
        Guid.TryParse(text, out var id) ? new DocumentLinkTarget(id, null)
        : DocumentNumbers.TryParse(text, out var number) ? new DocumentLinkTarget(null, number)
        : null;
}
