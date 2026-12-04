using MyDocs.Shared.Dashboard;

namespace MyDocs.ApiClient;

/// <summary>Startseite.</summary>
public sealed class DashboardClient(HttpClient http)
{
    public Task<DashboardDto> GetAsync(bool mine, CancellationToken ct = default) => http.GetAsync<DashboardDto>($"api/dashboard?scope={(mine ? "mine" : "household")}", ct);

    /// <summary>Preisänderung zum Vorjahr auf der eigenen Startseite ein- oder ausblenden (262).</summary>
    public Task ShowPriceTrendAsync(bool show, CancellationToken ct = default) => http.SendAsync(HttpMethod.Put, $"api/dashboard/price-trend/{(show ? "true" : "false")}", ct);
}
