using MyDocs.Server.Infrastructure.Inbox;

namespace MyDocs.Tests;

/// <summary>Datumsangaben im erkannten Text als Vorschläge für das Dokumentdatum (256).</summary>
public sealed class DateSuggestionTests
{
    private static readonly DateOnly Today = new(2026, 12, 2);

    [Theory]
    [InlineData("8. Juli 2026", 2026, 7, 8)]
    [InlineData("8 Juli 2026", 2026, 7, 8)]
    [InlineData("08. Jul. 26", 2026, 7, 8)]
    [InlineData("Jan 5, 26", 2026, 1, 5)]
    [InlineData("Jan. 5, 2026", 2026, 1, 5)]
    [InlineData("January 5th, 2026", 2026, 1, 5)]
    [InlineData("5 January 2026", 2026, 1, 5)]
    [InlineData("5-Jan-2026", 2026, 1, 5)]
    [InlineData("3. März 2025", 2025, 3, 3)]
    [InlineData("3. Maerz 2025", 2025, 3, 3)]
    [InlineData("12. Jänner 2025", 2025, 1, 12)]
    [InlineData("Dez 24, '25", 2025, 12, 24)]
    [InlineData("1.4.26", 2026, 4, 1)]
    [InlineData("01.04.2026", 2026, 4, 1)]
    [InlineData("1-4-2026", 2026, 4, 1)]
    [InlineData("1/4/2026", 2026, 4, 1)]
    [InlineData("4/25/2026", 2026, 4, 25)]
    [InlineData("2026-04-01", 2026, 4, 1)]
    [InlineData("Datum: 31.12.99", 1999, 12, 31)]
    public void FindsDatesInManyNotations(string text, int year, int month, int day) =>
        Assert.Equal([new DateOnly(year, month, day)], DateSuggestions.For($"Musterstadt, {text}\nSehr geehrte Damen und Herren", Today));

    [Theory]
    [InlineData("31.02.2026")]
    [InlineData("Version 1.2.3")]
    [InlineData("IBAN DE12 3456 7890 1234 5678 90")]
    [InlineData("Bitte per Mail 5 2026 antworten")]
    [InlineData("12.13.2026")]
    [InlineData("01.01.1890")]
    public void IgnoresWhatIsNoDate(string text) => Assert.Empty(DateSuggestions.For(text, Today));

    [Fact]
    public void KeepsTheOrderOfTheTextWithoutDuplicatesAndAtMostFive()
    {
        var text = "Rechnung vom 2. März 2026, Leistung 01.02.2026 bis 28.02.2026, fällig 16.03.2026, Rechnungsdatum 02.03.2026, "
            + "Mahnung ab 1.4.26, Kündigung zum 31.12.2026";

        Assert.Equal(
            [new DateOnly(2026, 3, 2), new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28), new DateOnly(2026, 3, 16), new DateOnly(2026, 4, 1)],
            DateSuggestions.For(text, Today));
    }
}
