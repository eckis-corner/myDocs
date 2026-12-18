using MyDocs.Shared.Tutorial;

namespace MyDocs.ApiClient;

/// <summary>Fortschritt im Tutorial des eigenen Kontos (275).</summary>
public sealed class TutorialClient(HttpClient http)
{
    private const string Path = "api/account/tutorial";

    public Task<TutorialProgressDto> GetAsync(CancellationToken ct = default) => http.GetAsync<TutorialProgressDto>(Path, ct);

    /// <summary>Setzt einen Schritt (<c>kapitel:schritt</c>) oder ein ganzes Kapitel auf erledigt, übersprungen oder offen.</summary>
    public Task<TutorialProgressDto> MarkAsync(string key, string state, CancellationToken ct = default) =>
        http.SendAsync<TutorialMarkRequest, TutorialProgressDto>(HttpMethod.Put, $"{Path}/{key}", new TutorialMarkRequest(state), ct);

    /// <summary>Von vorn beginnen.</summary>
    public Task<TutorialProgressDto> ResetAsync(CancellationToken ct = default) => http.PostForAsync<TutorialProgressDto>($"{Path}/reset", ct);
}
