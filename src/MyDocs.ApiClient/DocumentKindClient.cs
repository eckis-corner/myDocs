using MyDocs.Shared.Documents;

namespace MyDocs.ApiClient;

/// <summary>Dokumentarten (253): Liste für alle, Verwaltung für Admins.</summary>
public sealed class DocumentKindClient(HttpClient http)
{
    public Task<List<DocumentKindDto>> ListAsync(CancellationToken ct = default) => http.GetAsync<List<DocumentKindDto>>("api/document-kinds", ct);

    public Task<List<DocumentKindDto>> AdminListAsync(CancellationToken ct = default) => http.GetAsync<List<DocumentKindDto>>("api/admin/document-kinds", ct);

    public Task<DocumentKindDto> CreateAsync(DocumentKindRequest request, CancellationToken ct = default) =>
        http.SendAsync<DocumentKindRequest, DocumentKindDto>(HttpMethod.Post, "api/admin/document-kinds", request, ct);

    public Task<DocumentKindDto> UpdateAsync(string key, DocumentKindRequest request, CancellationToken ct = default) =>
        http.SendAsync<DocumentKindRequest, DocumentKindDto>(HttpMethod.Put, $"api/admin/document-kinds/{Uri.EscapeDataString(key)}", request, ct);

    public Task<DocumentKindImpactDto> ImpactAsync(string key, DocumentKindRequest request, CancellationToken ct = default) =>
        http.SendAsync<DocumentKindRequest, DocumentKindImpactDto>(HttpMethod.Post, $"api/admin/document-kinds/{Uri.EscapeDataString(key)}/impact", request, ct);

    public Task<DocumentKindDto> ResetAsync(string key, CancellationToken ct = default) =>
        http.PostForAsync<DocumentKindDto>($"api/admin/document-kinds/{Uri.EscapeDataString(key)}/reset", ct);

    public Task DeleteAsync(string key, CancellationToken ct = default) =>
        http.SendAsync(HttpMethod.Delete, $"api/admin/document-kinds/{Uri.EscapeDataString(key)}", ct);
}
