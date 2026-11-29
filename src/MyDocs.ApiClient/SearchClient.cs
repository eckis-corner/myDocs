using System.Globalization;
using MyDocs.Shared.Search;

namespace MyDocs.ApiClient;

/// <summary>Suche über Objekte und Dokumente, mit Filtern für Dokumente (180).</summary>
public sealed class SearchClient(HttpClient http)
{
    public Task<List<SearchHitDto>> SearchAsync(string query, CancellationToken ct = default) => SearchAsync(new SearchFilter(query), ct);

    public Task<List<SearchHitDto>> SearchAsync(SearchFilter filter, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var parts = new List<string> { $"q={Uri.EscapeDataString(filter.Query ?? string.Empty)}" };
        if (filter.Kind is { } kind)
        {
            parts.Add($"kind={Uri.EscapeDataString(kind)}");
        }

        if (filter.Area is { } area)
        {
            parts.Add($"area={area.ToString(CultureInfo.InvariantCulture)}");
        }

        if (filter.TaxYear is { } year)
        {
            parts.Add($"taxYear={year.ToString(CultureInfo.InvariantCulture)}");
        }

        if (filter.TaxCategory is { } category)
        {
            parts.Add($"taxCategory={Uri.EscapeDataString(category)}");
        }

        return http.GetAsync<List<SearchHitDto>>($"api/search?{string.Join('&', parts)}", ct);
    }
}
