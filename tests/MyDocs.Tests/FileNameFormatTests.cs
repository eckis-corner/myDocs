using MyDocs.Shared.Documents;

namespace MyDocs.Tests;

/// <summary>Format der Dateinamen (299).</summary>
public sealed class FileNameFormatTests
{
    private static readonly FileNameValues Values = new()
    {
        Entry = "Hausrat", EntryType = "Versicherung", Area = "Versicherungen", Title = "Prämie für das neue Jahr", DocumentDate = new DateOnly(2026, 3, 9),
        UploadedAt = new DateTime(2026, 3, 11, 14, 5, 30, DateTimeKind.Unspecified), Kind = "Rechnung", Number = "D-000123", OriginalName = "RE-4711",
    };

    private static string Build(string format, FileNameValues? values = null)
    {
        var (parsed, error) = FileNameFormat.Parse(format, allowEntry: true);
        Assert.Null(error);
        return parsed!.Build(values ?? Values);
    }

    [Theory]
    [InlineData(FileNameSettingsDto.DefaultDownload, "Hausrat - Prämie für das neue Jahr - 2026-03-09")]
    [InlineData(FileNameSettingsDto.DefaultStored, "Prämie für das neue Jahr - 2026-03-09")]
    [InlineData("{Bereich}_{Objektart}_{Dokumentart}_{Nummer}_{Originalname}", "Versicherungen_Versicherung_Rechnung_D-000123_RE-4711")]
    [InlineData("{entry} {OriginalName} {TITLE:upper}", "Hausrat RE-4711 PRÄMIE FÜR DAS NEUE JAHR")]
    [InlineData("{Datum:TT.MM.JJ}", "09.03.26")]
    [InlineData("{Datum:TT.MM.JJJJ}", "09.03.2026")]
    [InlineData("{Datum:JJJJ-MM-TT HH.MM.SS}", "2026-03-09 14.05.30")]
    [InlineData("{Datum:JJJJ-MM-TT HH.MM.SSS}", "2026-03-09 14.05.30")]
    [InlineData("{Datum:JJJJ-MM-TT HH-mm}", "2026-03-09 14-05")]
    [InlineData("{Datum:T. MMMM JJJJ}", "9. März 2026")]
    [InlineData("{Date:YYYYMMDD}", "20260309")]
    [InlineData("{Titel:GROSS}", "PRÄMIE FÜR DAS NEUE JAHR")]
    [InlineData("{Titel:groß,erste 3}", "PRÄ")]
    [InlineData("{Titel:klein}", "prämie für das neue jahr")]
    [InlineData("{Titel:Wortanfang}", "Prämie Für Das Neue Jahr")]
    [InlineData("{Titel:erste 8}", "Prämie f")]
    [InlineData("{Titel:letzte 4}", "Jahr")]
    [InlineData("{Titel:max 12}", "Prämie für")]
    [InlineData("{Titel:max 10}", "Prämie für")]
    [InlineData("{Titel:max 3}", "Prä")]
    [InlineData("{Titel:ohne Umlaute, Unterstrich}", "Praemie_fuer_das_neue_Jahr")]
    [InlineData("{Titel:ohne Leerzeichen}", "PrämiefürdasneueJahr")]
    public void PlaceholdersAndOptions(string format, string expected) => Assert.Equal(expected, Build(format));

    [Theory]
    [InlineData("", FileNameErrors.Required)]
    [InlineData("Datei", FileNameErrors.NoPlaceholder)]
    [InlineData("{Titel", FileNameErrors.Syntax)]
    [InlineData("Titel}", FileNameErrors.Syntax)]
    [InlineData("{{Titel}}", FileNameErrors.Syntax)]
    [InlineData("{Name}", FileNameErrors.UnknownPlaceholder)]
    [InlineData("{Titel:bunt}", FileNameErrors.UnknownOption)]
    [InlineData("{Titel:}", FileNameErrors.UnknownOption)]
    [InlineData("{Titel:erste 0}", FileNameErrors.UnknownOption)]
    [InlineData("{Titel:erste}", FileNameErrors.UnknownOption)]
    [InlineData("{Datum:HH:MM}", FileNameErrors.UnknownOption)]
    [InlineData("{Datum:XX}", FileNameErrors.UnknownOption)]
    [InlineData("{Objekt}/{Titel}", FileNameErrors.InvalidCharacter)]
    public void WrongFormatsNameTheError(string format, string error) => Assert.Equal(error, FileNameFormat.Validate(format, allowEntry: true));

    [Theory]
    [InlineData("{Objekt} {Titel}")]
    [InlineData("{Objektart} {Titel}")]
    [InlineData("{Bereich} {Titel}")]
    public void InternalNamesCannotNameTheEntry(string format)
    {
        Assert.Equal(FileNameErrors.EntryNotAllowed, FileNameFormat.Validate(format, allowEntry: false));
        Assert.Null(FileNameFormat.Validate(format, allowEntry: true));
    }

    /// <summary>Was fehlt, fällt samt Trennzeichen und leeren Klammern weg.</summary>
    [Theory]
    [InlineData("{Objekt} - {Titel} - {Datum}", "Police - 2026-03-11")]
    [InlineData("{Titel} - {Objekt} - {Datum}", "Police - 2026-03-11")]
    [InlineData("{Titel} - {Datum} - {Dokumentart}", "Police - 2026-03-11")]
    [InlineData("{Titel} ({Dokumentart}) - {Datum}", "Police - 2026-03-11")]
    [InlineData("{Titel} ({Dokumentart})", "Police")]
    [InlineData("{Objekt}_{Dokumentart}_{Titel}", "Police")]
    [InlineData("{Objekt}", "Dokument")]
    public void MissingPartsDisappear(string format, string expected) =>
        Assert.Equal(expected, Build(format, Values with { Title = "Police", Entry = null, Kind = null, DocumentDate = null }));

    [Fact]
    public void EqualPartsAppearOnce()
    {
        Assert.Equal("Hausrat - 2026-03-09", Build(FileNameSettingsDto.DefaultDownload, Values with { Title = "hausrat", Entry = "Hausrat" }));
        Assert.Equal("Hau - Hausrat", Build("{Objekt:erste 3} - {Titel}", Values with { Title = "Hausrat" }));
        Assert.Equal("PO Police", Build("{Titel:erste 2,GROSS} {Titel}", Values with { Title = "Police" }));
    }

    [Fact]
    public void NamesWorkOnEverySystem()
    {
        Assert.Equal("Strom-Gas 2026 wichtig", Build("{Titel}", Values with { Title = " Strom/Gas: 2026?\t\"wichtig\" " }));
        Assert.Equal("CON_", Build("{Titel}", Values with { Title = "con" }).ToUpperInvariant());
        Assert.Equal("Dokument", Build("{Titel}", Values with { Title = "..." }));
        Assert.Equal("Police.pdf", FileNameFormat.Parse("{Titel}", true).Format!.Build(Values with { Title = "Police" }, ".PDF"));
        Assert.Equal("Police (Version 2)", FileNameFormat.Parse("{Titel}", true).Format!.Build(Values with { Title = "Police" }, "", " (Version 2)"));
    }

    /// <summary>Zu lange Titel kürzen sich, Datum und Nummer bleiben.</summary>
    [Fact]
    public void LongNamesKeepTheDate()
    {
        var name = Build("{Objekt} - {Titel} - {Datum} {Nummer}", Values with { Entry = new string('a', 200), Title = new string('b', 200) });

        Assert.InRange(name.Length, 100, FileNameFormat.MaxNameLength);
        Assert.Contains("aaa - bbb", name, StringComparison.Ordinal);
        Assert.EndsWith("bbb - 2026-03-09 D-000123", name, StringComparison.Ordinal);
    }

    [Fact]
    public void EmojisAreNotCutInHalf() => Assert.Equal("ab", Build("{Titel:erste 3}", Values with { Title = "ab😀cd" }));
}
