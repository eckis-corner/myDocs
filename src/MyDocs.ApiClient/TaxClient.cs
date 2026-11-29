using System.Globalization;
using MyDocs.Shared.Documents;

namespace MyDocs.ApiClient;

/// <summary>Seite „Steuern“ (180).</summary>
public sealed class TaxClient(HttpClient http)
{
    public Task<TaxOverviewDto> OverviewAsync(int? year, CancellationToken ct = default) =>
        http.GetAsync<TaxOverviewDto>(year is { } y ? $"api/taxes?year={y.ToString(CultureInfo.InvariantCulture)}" : "api/taxes", ct);

    /// <summary>ZIP mit allen Dokumenten des Jahres (208), Ordner und Übersicht in der Sprache der Oberfläche.</summary>
    public static string ExportUrl(int year, string language) =>
        $"api/taxes/{year.ToString(CultureInfo.InvariantCulture)}/export?lang={Uri.EscapeDataString(language)}";
}
