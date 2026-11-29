using System.Globalization;
using MyDocs.Shared.Documents;

namespace MyDocs.ApiClient;

/// <summary>Seite „Steuern“ (180).</summary>
public sealed class TaxClient(HttpClient http)
{
    public Task<TaxOverviewDto> OverviewAsync(int? year, CancellationToken ct = default) =>
        http.GetAsync<TaxOverviewDto>(year is { } y ? $"api/taxes?year={y.ToString(CultureInfo.InvariantCulture)}" : "api/taxes", ct);
}
