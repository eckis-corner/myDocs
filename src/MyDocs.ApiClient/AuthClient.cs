using System.Net;
using System.Net.Http.Json;
using MyDocs.Shared.Auth;

namespace MyDocs.ApiClient;

/// <summary>Einrichtung, Anmeldung und eigenes Konto.</summary>
public sealed class AuthClient(HttpClient http)
{
    public async Task<SetupStatusDto> GetSetupStatusAsync(CancellationToken ct = default) =>
        await http.GetFromJsonAsync<SetupStatusDto>("api/setup/status", ct) ?? new SetupStatusDto(false);

    public Task<TotpSetupDto> StartSetupAsync(SetupStartRequest request, CancellationToken ct = default) =>
        PostAsync<SetupStartRequest, TotpSetupDto>("api/setup/start", request, ct);

    public Task<RecoveryCodesDto> FinishSetupAsync(SetupFinishRequest request, CancellationToken ct = default) =>
        PostAsync<SetupFinishRequest, RecoveryCodesDto>("api/setup/finish", request, ct);

    public Task<ActivationInfoDto> GetActivationAsync(string token, CancellationToken ct = default) =>
        PostAsync<ActivationTokenRequest, ActivationInfoDto>("api/activation/info", new(token), ct);

    public Task<TotpSetupDto> StartActivationAsync(ActivationStartRequest request, CancellationToken ct = default) =>
        PostAsync<ActivationStartRequest, TotpSetupDto>("api/activation/start", request, ct);

    public Task<RecoveryCodesDto> FinishActivationAsync(ActivationFinishRequest request, CancellationToken ct = default) =>
        PostAsync<ActivationFinishRequest, RecoveryCodesDto>("api/activation/finish", request, ct);

    public Task<LoginResultDto> LoginAsync(LoginRequest request, CancellationToken ct = default) =>
        PostAsync<LoginRequest, LoginResultDto>("api/auth/login", request, ct);

    public Task<PasskeyOptionsDto> PasskeyLoginOptionsAsync(CancellationToken ct = default) => http.PostForAsync<PasskeyOptionsDto>("api/auth/login/passkey/options", ct);

    public async Task LoginPasskeyAsync(string credentialJson, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("api/auth/login/passkey", new PasskeyCredentialRequest(credentialJson), ct);
        await ApiException.EnsureSuccessAsync(response, ct);
    }

    public Task<List<PasskeyDto>> PasskeysAsync(CancellationToken ct = default) => http.GetAsync<List<PasskeyDto>>("api/account/passkeys", ct);

    public Task<PasskeyOptionsDto> PasskeyCreationOptionsAsync(CancellationToken ct = default) => http.PostForAsync<PasskeyOptionsDto>("api/account/passkeys/options", ct);

    public Task<PasskeyDto> AddPasskeyAsync(string credentialJson, string name, CancellationToken ct = default) =>
        http.SendAsync<PasskeyCredentialRequest, PasskeyDto>(HttpMethod.Post, "api/account/passkeys", new PasskeyCredentialRequest(credentialJson, name), ct);

    public Task RemovePasskeyAsync(string id, CancellationToken ct = default) => http.SendAsync(HttpMethod.Delete, $"api/account/passkeys/{Uri.EscapeDataString(id)}", ct);

    /// <summary>Profilbild hochladen (232); liefert die neue Kennung.</summary>
    public async Task<ProfilePictureDto> SetPictureAsync(Stream content, string fileName, CancellationToken ct = default)
    {
        using var form = new MultipartFormDataContent();
        var file = new StreamContent(content);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", fileName);
        using var message = new HttpRequestMessage(HttpMethod.Put, new Uri("api/account/picture", UriKind.Relative)) { Content = form };
        using var response = await http.SendAsync(message, ct);
        await ApiException.EnsureSuccessAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<ProfilePictureDto>(ct))!;
    }

    public Task RemovePictureAsync(CancellationToken ct = default) => http.SendAsync(HttpMethod.Delete, "api/account/picture", ct);

    /// <summary>Eigenes Passwort ändern (246); andere Sitzungen und Geräte werden abgemeldet.</summary>
    public Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct = default) =>
        http.SendAsync(HttpMethod.Post, "api/account/password", request, ct);

    /// <summary>Eigene Details speichern (245): Name und Vorname.</summary>
    public Task UpdateProfileAsync(UpdateProfileRequest request, CancellationToken ct = default) =>
        http.SendAsync(HttpMethod.Put, "api/account/profile", request, ct);

    /// <summary>Vorgabe für Zeilen je Seite (296); einzeln gewählte Werte entfallen.</summary>
    public Task SetDefaultListRowsAsync(int rows, CancellationToken ct = default) =>
        http.SendAsync(HttpMethod.Put, "api/account/list-rows", new ListRowsRequest(rows), ct);

    /// <summary>Zeilen je Seite für eine Liste (296).</summary>
    public Task SetListRowsAsync(string list, int rows, CancellationToken ct = default) =>
        http.SendAsync(HttpMethod.Put, $"api/account/list-rows/{list}", new ListRowsRequest(rows), ct);

    /// <summary>Adresse des eigenen Profilbilds; die Kennung aus <see cref="MeDto.Picture"/> hält den Browser-Cache aktuell.</summary>
    public static string PictureUrl(string picture) => $"api/account/picture?v={Uri.EscapeDataString(picture)}";

    public async Task LoginTwoFactorAsync(LoginTwoFactorRequest request, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("api/auth/login/2fa", request, ct);
        await ApiException.EnsureSuccessAsync(response, ct);
    }

    public async Task LogoutAsync(CancellationToken ct = default)
    {
        using var response = await http.PostAsync(new Uri("api/auth/logout", UriKind.Relative), content: null, ct);
        await ApiException.EnsureSuccessAsync(response, ct);
    }

    /// <summary>Das angemeldete Konto oder null ohne Anmeldung.</summary>
    public async Task<MeDto?> GetMeAsync(CancellationToken ct = default)
    {
        using var response = await http.GetAsync(new Uri("api/auth/me", UriKind.Relative), ct);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return null;
        }

        await ApiException.EnsureSuccessAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<MeDto>(ct);
    }

    private async Task<TResponse> PostAsync<TRequest, TResponse>(string path, TRequest request, CancellationToken ct)
    {
        using var response = await http.PostAsJsonAsync(path, request, ct);
        await ApiException.EnsureSuccessAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<TResponse>(ct))!;
    }
}
