using System.Net.Http.Headers;
using MyDocs.Shared.Documents;

namespace MyDocs.ApiClient;

/// <summary>Dokumente an Objekten.</summary>
public sealed class DocumentClient(HttpClient http)
{
    public Task<List<DocumentDto>> ListAsync(Guid objectId, CancellationToken ct = default) => http.GetAsync<List<DocumentDto>>($"api/objects/{objectId}/documents", ct);

    public Task<DocumentDto> GetAsync(Guid id, CancellationToken ct = default) => http.GetAsync<DocumentDto>($"api/documents/{id}", ct);

    /// <param name="check">Vorher prüfen, ob die Datei schon vorhanden ist (300); dann <see cref="ApiException"/> mit den Treffern.</param>
    public Task<DocumentDto> UploadAsync(Guid objectId, Stream content, string fileName, string contentType, bool check = false, CancellationToken ct = default) =>
        PostFileAsync($"api/objects/{objectId}/documents{(check ? "?check=true" : string.Empty)}", content, fileName, contentType, ct);

    public Task<DocumentDto> AddVersionAsync(Guid id, Stream content, string fileName, string contentType, CancellationToken ct = default) =>
        PostFileAsync($"api/documents/{id}/versions", content, fileName, contentType, ct);

    public Task<DocumentDto> UpdateAsync(Guid id, DocumentUpdateRequest request, CancellationToken ct = default) =>
        http.SendAsync<DocumentUpdateRequest, DocumentDto>(HttpMethod.Put, $"api/documents/{id}", request, ct);

    /// <summary>Vorschlag „steuerlich relevant?“ übernehmen oder ablehnen (207).</summary>
    public Task<DocumentDto> DecideTaxSuggestionAsync(Guid id, bool accept, CancellationToken ct = default) =>
        http.SendAsync<TaxSuggestionDecision, DocumentDto>(HttpMethod.Put, $"api/documents/{id}/tax-suggestion", new TaxSuggestionDecision(accept), ct);

    /// <summary>Posteingangsregeln noch einmal anwenden (258).</summary>
    public Task<DocumentAnalysisDto> AnalyzeAsync(Guid id, CancellationToken ct = default) => http.PostForAsync<DocumentAnalysisDto>($"api/documents/{id}/analyze", ct);

    public Task<DocumentDto> SetObjectsAsync(Guid id, IReadOnlyList<Guid> objectIds, CancellationToken ct = default) =>
        http.SendAsync<DocumentObjectsRequest, DocumentDto>(HttpMethod.Put, $"api/documents/{id}/objects", new DocumentObjectsRequest(objectIds), ct);

    /// <summary>Ins Archiv legen oder zurückholen (259).</summary>
    public Task SetArchivedAsync(Guid id, bool archived, CancellationToken ct = default) =>
        http.SendAsync(HttpMethod.Put, $"api/documents/{id}/archive", new DocumentArchiveRequest(archived), ct);

    /// <summary>Freigeben, mit Änderungsnotiz (310).</summary>
    public Task<DocumentDto> ReleaseAsync(Guid id, string? note = null, CancellationToken ct = default) =>
        http.SendAsync<ReleaseRequest, DocumentDto>(HttpMethod.Post, $"api/documents/{id}/release", new ReleaseRequest(note), ct);

    /// <summary>Freigabe zurücknehmen: Dieselbe Fassung ist wieder Entwurf.</summary>
    public Task<DocumentDto> WithdrawReleaseAsync(Guid id, CancellationToken ct = default) => http.PostForAsync<DocumentDto>($"api/documents/{id}/release/withdraw", ct);

    /// <summary>Neue Fassung aus einem freigegebenen Dokument.</summary>
    public Task<DocumentDto> NewDraftAsync(Guid id, CancellationToken ct = default) => http.PostForAsync<DocumentDto>($"api/documents/{id}/draft", ct);

    /// <summary>Neue Fassung verwerfen: Es gilt wieder die vorige.</summary>
    public Task<DocumentDto> DiscardDraftAsync(Guid id, CancellationToken ct = default) => http.PostForAsync<DocumentDto>($"api/documents/{id}/draft/discard", ct);

    public Task RestoreAsync(Guid id, CancellationToken ct = default) => http.SendAsync(HttpMethod.Post, $"api/documents/{id}/restore", ct);

    /// <summary>Archiv oder Papierkorb (<see cref="ListViews"/>), eingegrenzt wie die Liste (259).</summary>
    public Task<List<ShelfDocumentDto>> ShelfAsync(string view, ShelfFilter filter, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var parts = new List<string> { $"view={view}" };
        void Add(string name, object? value)
        {
            if (value is not null && Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) is { Length: > 0 } text)
            {
                parts.Add($"{name}={Uri.EscapeDataString(text)}");
            }
        }

        Add("q", filter.Query);
        Add("area", filter.Area);
        Add("taxYear", filter.TaxYear);
        Add("kind", filter.Kind);
        Add("taxCategory", filter.TaxCategory);
        Add("objectId", filter.ObjectId);
        return http.GetAsync<List<ShelfDocumentDto>>($"api/documents/shelf?{string.Join('&', parts)}", ct);
    }

    public Task DeleteAsync(Guid id, CancellationToken ct = default) => http.SendAsync(HttpMethod.Delete, $"api/documents/{id}", ct);

    /// <summary>Check-out (Desktop-Client): Sperre setzen und die ausgecheckte Versionsnummer erfahren.</summary>
    /// <param name="entry">Eintrag, an dem geöffnet wird; er steht im Dateinamen (299).</param>
    public Task<CheckoutDto> CheckOutAsync(Guid id, Guid? entry = null, CancellationToken ct = default) =>
        http.PostForAsync<CheckoutDto>(WithEntry($"api/documents/{id}/checkout", entry), ct);

    public Task RenewCheckoutAsync(Guid id, CancellationToken ct = default) => http.SendAsync(HttpMethod.Put, $"api/documents/{id}/checkout", ct);

    /// <summary>Einchecken bzw. Sperre aufheben (Person mit der Sperre oder Administrator).</summary>
    /// <summary>Adresse zum Bearbeiten über WebDAV (252); sperrt das Dokument für die Person.</summary>
    public Task<WebDavLinkDto> StartWebDavAsync(Guid id, Guid? entry = null, CancellationToken ct = default) =>
        http.PostForAsync<WebDavLinkDto>(WithEntry($"api/documents/{id}/webdav", entry), ct);

    public Task CheckInAsync(Guid id, CancellationToken ct = default) => http.SendAsync(HttpMethod.Delete, $"api/documents/{id}/checkout", ct);

    public async Task<CheckoutUploadResult> UploadCheckoutAsync(Guid id, int baseVersion, int? baseRevision, Stream content, string fileName, string contentType, CancellationToken ct = default)
    {
        using var form = new MultipartFormDataContent();
        var file = new StreamContent(content);
        file.Headers.ContentType = MediaTypeHeaderValue.TryParse(contentType, out var type) ? type : new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", fileName);
        using var message = new HttpRequestMessage(HttpMethod.Post, new Uri($"api/documents/{id}/checkout/versions?baseVersion={baseVersion}{(baseRevision is { } revision ? $"&baseRevision={revision}" : string.Empty)}", UriKind.Relative)) { Content = form };
        using var response = await http.SendAsync(message, ct);
        await ApiException.EnsureSuccessAsync(response, ct);
        return (await System.Net.Http.Json.HttpContentJsonExtensions.ReadFromJsonAsync<CheckoutUploadResult>(response.Content, ct))!;
    }

    /// <summary>Inhalt einer Version in eine Datei schreiben.</summary>
    public async Task DownloadAsync(Guid id, int? version, string path, CancellationToken ct = default)
    {
        using var response = await http.GetAsync(new Uri(ContentUrl(id, version, download: true), UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, ct);
        await ApiException.EnsureSuccessAsync(response, ct);
        await using var file = File.Create(path);
        await response.Content.CopyToAsync(file, ct);
    }

    /// <summary>Adresse des Inhalts (für Vorschau und Download direkt im Browser, mit dem Sitzungs-Cookie).</summary>
    /// <param name="entry">Eintrag, an dem heruntergeladen wird; er steht im Dateinamen (299).</param>
    public static string ContentUrl(Guid id, int? version = null, bool download = false, Guid? entry = null)
    {
        var query = new List<string>();
        if (version is { } v)
        {
            query.Add($"version={v}");
        }

        if (download)
        {
            query.Add("download=true");
        }

        if (entry is { } e)
        {
            query.Add($"entry={e}");
        }

        return $"api/documents/{id}/content{(query.Count > 0 ? "?" + string.Join('&', query) : string.Empty)}";
    }

    internal static string WithEntry(string path, Guid? entry) => entry is { } e ? $"{path}?entry={e}" : path;

    /// <summary>Vorschau: PDF aus dem Worker oder das Original, wenn der Browser es zeigen darf.</summary>
    public static string PreviewUrl(Guid id, int? version = null) => $"api/documents/{id}/preview{(version is { } v ? $"?version={v}" : string.Empty)}";

    public static string ThumbnailUrl(Guid id, int? version = null) => $"api/documents/{id}/thumbnail{(version is { } v ? $"?version={v}" : string.Empty)}";

    private async Task<DocumentDto> PostFileAsync(string path, Stream content, string fileName, string contentType, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent();
        var file = new StreamContent(content);
        file.Headers.ContentType = MediaTypeHeaderValue.TryParse(contentType, out var type) ? type : new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", fileName);
        using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(path, UriKind.Relative)) { Content = form };
        using var response = await http.SendAsync(message, ct);
        await ApiException.EnsureSuccessAsync(response, ct);
        return (await System.Net.Http.Json.HttpContentJsonExtensions.ReadFromJsonAsync<DocumentDto>(response.Content, ct))!;
    }

    /// <summary>Wiedervorlage (266) setzen, ändern oder (ohne Datum) entfernen.</summary>
    public Task<DocumentDto> SetReminderAsync(Guid id, DocumentReminderRequest request, CancellationToken ct = default) =>
        http.SendAsync<DocumentReminderRequest, DocumentDto>(HttpMethod.Put, $"api/documents/{id}/reminder", request, ct);

    /// <summary>Wer zuständig sein kann und wie viele der Dokumente schon eine Wiedervorlage haben.</summary>
    public Task<ReminderOptionsDto> ReminderOptionsAsync(IReadOnlyList<Guid> ids, CancellationToken ct = default) =>
        http.SendAsync<ReminderOptionsRequest, ReminderOptionsDto>(HttpMethod.Post, "api/documents/reminder-options", new ReminderOptionsRequest(ids), ct);

    /// <summary>Geplante Wiedervorlagen (269): eigene oder alle sichtbaren.</summary>
    public Task<List<PlannedReminderDto>> RemindersAsync(bool mine, CancellationToken ct = default) =>
        http.GetAsync<List<PlannedReminderDto>>($"api/documents/reminders?scope={(mine ? "mine" : "all")}", ct);

    /// <summary>Dokumente mit abgelaufener Aufbewahrung (M6.2).</summary>
    public Task<List<CleanupItemDto>> CleanupAsync(CancellationToken ct = default) => http.GetAsync<List<CleanupItemDto>>("api/cleanup", ct);

    /// <summary>Aufbewahrung von Hand: bis zu einem Tag, dauerhaft oder (beides leer) wieder nach der Regel.</summary>
    public Task SetRetentionAsync(Guid id, DateOnly? until, bool forever = false, CancellationToken ct = default) =>
        http.SendAsync(HttpMethod.Put, $"api/documents/{id}/retention", new RetentionRequest(until, forever), ct);
}
