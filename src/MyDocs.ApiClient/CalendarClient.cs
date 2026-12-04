using MyDocs.Shared.Payments;

namespace MyDocs.ApiClient;

/// <summary>Kalender-Abo des eigenen Kontos (263).</summary>
public sealed class CalendarClient(HttpClient http)
{
    private const string Path = "api/account/calendar";

    public Task<CalendarFeedDto> GetAsync(CancellationToken ct = default) => http.GetAsync<CalendarFeedDto>(Path, ct);

    /// <summary>Einschalten oder eine neue Adresse holen; die bisherige gilt danach nicht mehr.</summary>
    public Task<CalendarFeedDto> RenewAsync(CancellationToken ct = default) => http.SendAsync<object?, CalendarFeedDto>(HttpMethod.Post, Path, null, ct);

    public Task<CalendarFeedDto> SaveAsync(CalendarFeedOptions options, CancellationToken ct = default) =>
        http.SendAsync<CalendarFeedOptions, CalendarFeedDto>(HttpMethod.Put, Path, options, ct);

    public Task DeleteAsync(CancellationToken ct = default) => http.SendAsync(HttpMethod.Delete, Path, ct);
}
