using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.VisualBasic.FileIO;
using MyCommon.Catalog;

namespace MyDocs.Shared.Objects;

/// <summary>Was die CSV-Datei nicht hergibt und deshalb einmal für alle Zeilen gefragt wird (260).</summary>
public sealed class ContractImportAnswers
{
    /// <summary>Felder mit demselben Wert in jedem Vertrag, etwa die Kündigungsfrist.</summary>
    public ObjectData Common { get; } = new();

    /// <summary>Kategorie der Datei → Art des Vertrags.</summary>
    public Dictionary<string, string> Kinds { get; } = [];

    /// <summary>Zahlungskonto der Datei → Konto in myDocs.</summary>
    public Dictionary<string, Guid?> Accounts { get; } = [];
}

/// <summary>Liest eine Abo-Liste als CSV mit deutschen Spaltennamen und macht daraus Verträge (260).</summary>
public static partial class ContractImport
{
    public const string TypeKey = "contract";
    public const string CategoryColumn = "Kategorie";
    public const string AccountColumn = "Zahlungskonto";
    private const string NameColumn = "Name", CurrencyColumn = "Währung", PriceColumn = "Preis", CycleColumn = "Zyklus", StartColumn = "Beginn", EndColumn = "Ende", NotesColumn = "Notizen";

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Felder, die für alle Verträge gleich sein können und nicht in der Datei stehen.</summary>
    public static IReadOnlyList<string> CommonFields { get; } = ["holder", "renewal", "noticePeriod", "specialTerminationOnDeath"];

    /// <summary>Die Zeilen als Spaltenname → Wert; null, wenn es keine lesbare CSV-Datei mit der Spalte „Name“ ist.</summary>
    public static List<Dictionary<string, string>>? Read(string csv)
    {
        ArgumentNullException.ThrowIfNull(csv);
        using var parser = new TextFieldParser(new StringReader(csv.TrimStart('﻿')));
        parser.SetDelimiters(csv.Split('\n')[0].Contains(';', StringComparison.Ordinal) ? ";" : ",");
        try
        {
            var header = parser.ReadFields();
            if (header is null || !header.Contains(NameColumn) || header.Distinct().Count() != header.Length)
            {
                return null;
            }

            var rows = new List<Dictionary<string, string>>();
            while (parser.ReadFields() is { } values)
            {
                var row = header.Zip(values).ToDictionary(p => p.First, p => p.Second.Trim());
                if (row.Values.Any(v => v.Length > 0))
                {
                    rows.Add(row);
                }
            }

            return rows;
        }
        catch (MalformedLineException)
        {
            return null;
        }
    }

    /// <summary>Vorschlag für die Art des Vertrags; der Benutzer kann ihn ändern.</summary>
    public static string SuggestKind(string category) => category switch
    {
        "Streaming" => "streaming",
        "Magazin" => "newspaper",
        "Fitness" => "gym",
        "Kommunikation" => "mobile",
        "Internetdienst" => "software",
        "Sozial" => "membership",
        _ => "other",
    };

    /// <summary>Ein Vertrag aus einer Zeile. Was kein eigenes Feld hat, kommt als „Spalte: Wert“ in die Notizen, damit nichts verloren geht.</summary>
    public static ObjectData ToContract(IReadOnlyDictionary<string, string> row, ContractImportAnswers answers)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(answers);
        string Cell(string column) => row.GetValueOrDefault(column, string.Empty);

        var data = answers.Common.Clone();
        var used = new HashSet<string> { NameColumn, NotesColumn };
        data.Title = Cell(NameColumn);
        // „Strato - eckis-corner.de“ und „Cinema (Magazin)“: Der Anbieter steht vorn.
        data.Set("provider", ProviderEnd().Split(data.Title)[0]);
        data.Set("contractKind", answers.Kinds.GetValueOrDefault(Cell(CategoryColumn)) ?? SuggestKind(Cell(CategoryColumn)));
        data.Set("paymentAccount", answers.Accounts.GetValueOrDefault(Cell(AccountColumn))?.ToString());

        // Beträge führt myDocs nur in Euro; andere Währungen bleiben in den Notizen.
        if (Cell(CurrencyColumn) is "" or "EUR" && Price(Cell(PriceColumn)) is { } price)
        {
            var times = TimesPerYear(Cell(CycleColumn));
            var frequency = times switch
            {
                52 => "weekly", 13 => "fourWeekly", 12 => "monthly", 6 => "twoMonthly", 4 => "quarterly", 2 => "halfYearly", 1 => "yearly", 0.5m => "twoYearly", 0 => "once", _ => null,
            };
            if (frequency is null && times is { } odd)
            {
                // Rhythmus, den myDocs nicht kennt (alle 3 Jahre): auf das Jahr umgerechnet, das Original bleibt in den Notizen.
                price = Math.Round(price * odd, 2, MidpointRounding.AwayFromZero);
                frequency = "yearly";
            }
            else if (frequency is not null)
            {
                used.UnionWith([PriceColumn, CycleColumn]);
            }

            used.Add(CurrencyColumn);
            data.Set("cost", FieldValues.FromNumber(price));
            data.Set("frequency", frequency);
        }

        if (DateOnly.TryParseExact(Cell(StartColumn), "d.M.yyyy", German, DateTimeStyles.None, out var start))
        {
            data.Set("startDate", FieldValues.FromDate(start));
            used.Add(StartColumn);
        }

        if (DateOnly.TryParseExact(Cell(EndColumn), "d.M.yyyy", German, DateTimeStyles.None, out var end))
        {
            data.ExpiresOn = end;
            used.Add(EndColumn);
        }

        var rest = row.Where(c => c.Value.Length > 0 && !used.Contains(c.Key)).Select(c => $"{c.Key}: {c.Value}");
        data.Notes = string.Join('\n', rest.Prepend(Cell(NotesColumn).Trim('"')).Where(l => l.Length > 0));
        return data;
    }

    /// <summary>„17,70 €“, „1.234,50“ und „12.50“.</summary>
    private static decimal? Price(string text)
    {
        var number = NotNumeric().Replace(text, string.Empty);
        var culture = number.Contains(',', StringComparison.Ordinal) || Thousands().IsMatch(number) ? German : CultureInfo.InvariantCulture;
        return decimal.TryParse(number, NumberStyles.Number, culture, out var price) ? price : null;
    }

    /// <summary>Zahlungen je Jahr, 0 für einmalig, null für einen unbekannten Rhythmus.</summary>
    private static decimal? TimesPerYear(string cycle)
    {
        switch (cycle.ToLowerInvariant())
        {
            case "wöchentlich": return 52;
            case "monatlich": return 12;
            case "vierteljährlich": return 4;
            case "halbjährlich": return 2;
            case "jährlich": return 1;
            case "lebensdauer" or "einmalig": return 0;
        }

        if (Every().Match(cycle) is not { Success: true } match || !int.TryParse(match.Groups[1].Value, out var count) || count == 0)
        {
            return null;
        }

        var perYear = match.Groups[2].Value.ToLowerInvariant() switch { "tag" => 365m, "woche" => 52m, "monat" => 12m, _ => 1m };
        return perYear / count;
    }

    [GeneratedRegex(@"\s+[-–]\s+|\s+\(")]
    private static partial Regex ProviderEnd();

    [GeneratedRegex(@"[^0-9.,\-]")]
    private static partial Regex NotNumeric();

    [GeneratedRegex(@"^-?\d{1,3}(\.\d{3})+$")]
    private static partial Regex Thousands();

    [GeneratedRegex(@"^Alle (\d+) (Tag|Woche|Monat|Jahr)e?n?$", RegexOptions.IgnoreCase)]
    private static partial Regex Every();
}
