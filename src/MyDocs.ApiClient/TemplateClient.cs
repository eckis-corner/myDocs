using System.Net.Http.Headers;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Templates;

namespace MyDocs.ApiClient;

/// <summary>Vorlagen (187–190), Formatkatalog (186) und „Neues Dokument“ (184).</summary>
public sealed class TemplateClient(HttpClient http)
{
    public Task<List<FormatDto>> FormatsAsync(CancellationToken ct = default) => http.GetAsync<List<FormatDto>>("api/formats", ct);

    public Task<FormatSettingsDto> FormatSettingsAsync(CancellationToken ct = default) => http.GetAsync<FormatSettingsDto>("api/admin/formats", ct);

    public Task<FormatSettingsDto> SaveFormatSettingsAsync(FormatSettingsDto settings, CancellationToken ct = default) =>
        http.SendAsync<FormatSettingsDto, FormatSettingsDto>(HttpMethod.Put, "api/admin/formats", settings, ct);

    public Task<List<TemplateDto>> ListAsync(string? kind = null, CancellationToken ct = default) =>
        http.GetAsync<List<TemplateDto>>(kind is null ? "api/templates" : $"api/templates?kind={Uri.EscapeDataString(kind)}", ct);

    /// <summary>Gelöschte Vorlagen (259).</summary>
    public Task<List<TemplateDto>> TrashAsync(CancellationToken ct = default) => http.GetAsync<List<TemplateDto>>("api/templates?deleted=true", ct);

    public Task RestoreAsync(Guid id, CancellationToken ct = default) => http.SendAsync(HttpMethod.Post, $"api/templates/{id}/restore", ct);

    public Task<TemplateDto> GetAsync(Guid id, CancellationToken ct = default) => http.GetAsync<TemplateDto>($"api/templates/{id}", ct);

    public Task<TemplateDto> UploadAsync(Stream content, string fileName, string kind, bool household, CancellationToken ct = default) =>
        PostFileAsync($"api/templates?kind={Uri.EscapeDataString(kind)}&household={(household ? "true" : "false")}", content, fileName, ct);

    public Task<TemplateDto> AddVersionAsync(Guid id, Stream content, string fileName, CancellationToken ct = default) =>
        PostFileAsync($"api/templates/{id}/versions", content, fileName, ct);

    public Task<TemplateDto> UpdateAsync(Guid id, TemplateUpdateRequest request, CancellationToken ct = default) =>
        http.SendAsync<TemplateUpdateRequest, TemplateDto>(HttpMethod.Put, $"api/templates/{id}", request, ct);

    public Task<TemplateDto> SetHiddenAsync(Guid id, bool hidden, CancellationToken ct = default) =>
        http.SendAsync<TemplateHiddenRequest, TemplateDto>(HttpMethod.Put, $"api/templates/{id}/hidden", new TemplateHiddenRequest(hidden), ct);

    public Task DeleteAsync(Guid id, CancellationToken ct = default) => http.SendAsync(HttpMethod.Delete, $"api/templates/{id}", ct);

    public Task<List<RecipientDto>> RecipientsAsync(Guid? objectId, CancellationToken ct = default) =>
        http.GetAsync<List<RecipientDto>>(objectId is { } id ? $"api/templates/recipients?objectId={id}" : "api/templates/recipients", ct);

    /// <summary>Neues Dokument aus einer Vorlage, am Eintrag oder im eigenen Posteingang.</summary>
    public Task<DocumentDto> CreateDocumentAsync(NewDocumentRequest request, CancellationToken ct = default) =>
        http.SendAsync<NewDocumentRequest, DocumentDto>(HttpMethod.Post, "api/documents/new", request, ct);

    public Task<PdfDefaultsDto> PdfDefaultsAsync(CancellationToken ct = default) => http.GetAsync<PdfDefaultsDto>("api/admin/pdf", ct);

    public Task<PdfDefaultsDto> SavePdfDefaultsAsync(PdfDefaultsDto defaults, CancellationToken ct = default) =>
        http.SendAsync<PdfDefaultsDto, PdfDefaultsDto>(HttpMethod.Put, "api/admin/pdf", defaults, ct);

    /// <summary>PDF-Einstellungen einer Layoutvorlage (199).</summary>
    public Task<MyDocs.Shared.Documents.PdfSettingsDto> SetPdfSettingsAsync(Guid id, MyDocs.Shared.Documents.PdfSettingsDto settings, CancellationToken ct = default) =>
        http.SendAsync<MyDocs.Shared.Documents.PdfSettingsDto, MyDocs.Shared.Documents.PdfSettingsDto>(HttpMethod.Put, $"api/templates/{id}/pdf-settings", settings, ct);

    /// <summary>Probe-PDF der Prüfung einer Layoutvorlage (223).</summary>
    public static string ProbeUrl(Guid id) => $"api/templates/{id}/probe";

    /// <summary>Adresse zum Herunterladen einer Version, ohne Nummer der aktuellen (Muster für eigene Vorlagen).</summary>
    public static string ContentUrl(Guid id, int? version = null) => version is { } number ? $"api/templates/{id}/content?version={number}" : $"api/templates/{id}/content";

    public Task<List<TemplateVersionDto>> VersionsAsync(Guid id, CancellationToken ct = default) => http.GetAsync<List<TemplateVersionDto>>($"api/templates/{id}/versions", ct);

    public Task<TemplateDto> RestoreVersionAsync(Guid id, int number, CancellationToken ct = default) =>
        http.PostForAsync<TemplateDto>($"api/templates/{id}/versions/{number}/restore", ct);

    /// <summary>Mitgelieferte Vorlage auf den Stand von myDocs zurücksetzen (264).</summary>
    public Task<TemplateDto> ResetAsync(Guid id, CancellationToken ct = default) => http.PostForAsync<TemplateDto>($"api/templates/{id}/reset", ct);

    public Task<TemplateContentDto> EditorAsync(Guid id, CancellationToken ct = default) => http.GetAsync<TemplateContentDto>($"api/templates/{id}/editor", ct);

    public Task<TemplateContentDto> SaveEditorAsync(Guid id, TemplateContentDto content, CancellationToken ct = default) =>
        http.SendAsync<TemplateContentDto, TemplateContentDto>(HttpMethod.Put, $"api/templates/{id}/editor", content, ct);

    /// <summary>Adresse zum Bearbeiten in Office oder LibreOffice (252, 264).</summary>
    public Task<WebDavLinkDto> StartWebDavAsync(Guid id, CancellationToken ct = default) => http.PostForAsync<WebDavLinkDto>($"api/templates/{id}/webdav", ct);

    private async Task<TemplateDto> PostFileAsync(string path, Stream content, string fileName, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent();
        var file = new StreamContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", fileName);
        using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(path, UriKind.Relative)) { Content = form };
        using var response = await http.SendAsync(message, ct);
        await ApiException.EnsureSuccessAsync(response, ct);
        return (await System.Net.Http.Json.HttpContentJsonExtensions.ReadFromJsonAsync<TemplateDto>(response.Content, ct))!;
    }
}
