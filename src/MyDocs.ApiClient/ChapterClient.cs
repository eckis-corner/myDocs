using System.Net.Http.Headers;
using MyDocs.Shared.Documents;

namespace MyDocs.ApiClient;

/// <summary>Kapiteldokumente und Textdateien (M7.2): Sperre, Arbeitsstand, Fassung, Bilder, Texteditor.</summary>
public sealed class ChapterClient(HttpClient http)
{
    /// <summary>Editor öffnen: sperrt wie ein Check-out (193).</summary>
    public Task<DocumentDto> LockAsync(Guid id, CancellationToken ct = default) => http.PostForAsync<DocumentDto>($"api/documents/{id}/editor", ct);

    public Task HeartbeatAsync(Guid id, CancellationToken ct = default) => http.SendAsync(HttpMethod.Put, $"api/documents/{id}/editor", ct);

    /// <summary>Sperre aufheben; der Arbeitsstand bleibt.</summary>
    public Task ReleaseAsync(Guid id, CancellationToken ct = default) => http.SendAsync(HttpMethod.Delete, $"api/documents/{id}/checkout", ct);

    public Task<ChapterDocumentDto> GetAsync(Guid id, CancellationToken ct = default) => http.GetAsync<ChapterDocumentDto>($"api/documents/{id}/chapters", ct);

    public Task<ChapterDocumentDto> SaveAsync(Guid id, ChapterSaveRequest request, CancellationToken ct = default) =>
        http.SendAsync<ChapterSaveRequest, ChapterDocumentDto>(HttpMethod.Put, $"api/documents/{id}/chapters", request, ct);

    public Task<ChapterDocumentDto> CommitAsync(Guid id, string? note = null, CancellationToken ct = default) =>
        http.SendAsync<ChapterCommitRequest, ChapterDocumentDto>(HttpMethod.Post, $"api/documents/{id}/chapters/commit", new ChapterCommitRequest(note), ct);

    public async Task<ChapterDocumentDto> DiscardAsync(Guid id, CancellationToken ct = default)
    {
        using var response = await http.DeleteAsync(new Uri($"api/documents/{id}/chapters", UriKind.Relative), ct);
        await ApiException.EnsureSuccessAsync(response, ct);
        return (await System.Net.Http.Json.HttpContentJsonExtensions.ReadFromJsonAsync<ChapterDocumentDto>(response.Content, ct))!;
    }

    public Task<ChapterDocumentDto> RestoreAsync(Guid id, int version, CancellationToken ct = default) =>
        http.PostForAsync<ChapterDocumentDto>($"api/documents/{id}/chapters/restore?version={version}", ct);

    public async Task<AttachmentDto> UploadImageAsync(Guid id, Stream content, string fileName, CancellationToken ct = default)
    {
        using var form = new MultipartFormDataContent();
        var file = new StreamContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", fileName);
        using var message = new HttpRequestMessage(HttpMethod.Post, new Uri($"api/documents/{id}/attachments", UriKind.Relative)) { Content = form };
        using var response = await http.SendAsync(message, ct);
        await ApiException.EnsureSuccessAsync(response, ct);
        return (await System.Net.Http.Json.HttpContentJsonExtensions.ReadFromJsonAsync<AttachmentDto>(response.Content, ct))!;
    }

    /// <summary>Vorschau des Arbeitsstands als PDF mit „Entwurf“ (199).</summary>
    public static string DraftPreviewUrl(Guid id) => $"api/documents/{id}/chapters/preview";

    /// <summary>
    /// Entwurfs-PDF erzeugen lassen; ein Fehler (Worker nicht erreichbar, Sperre abgelaufen) kommt als
    /// <see cref="ApiException"/>, das PDF danach unter <see cref="DraftPreviewUrl(Guid, Guid, bool)"/>.
    /// </summary>
    public async Task<Guid> CreateDraftPreviewAsync(Guid id, CancellationToken ct = default) =>
        (await http.PostForAsync<DraftPreviewDto>(DraftPreviewUrl(id), ct)).Token;

    /// <summary>Abgelegtes Entwurfs-PDF: im Rahmen oder mit <paramref name="download"/> als Datei.</summary>
    public static string DraftPreviewUrl(Guid id, Guid token, bool download = false) =>
        $"{DraftPreviewUrl(id)}/{token}{(download ? "?download=true" : string.Empty)}";

    public static string PdfUrl(Guid id, Guid? entry = null) => DocumentClient.WithEntry($"api/documents/{id}/pdf", entry);

    public static string DocxUrl(Guid id, Guid? entry = null) => DocumentClient.WithEntry($"api/documents/{id}/docx", entry);

    /// <summary>PDF als eigenes, festes Dokument ablegen (198).</summary>
    public Task<DocumentDto> FreezePdfAsync(Guid id, CancellationToken ct = default) => http.PostForAsync<DocumentDto>($"api/documents/{id}/pdf/freeze", ct);

    /// <summary>PDF mit der aktuellen Version der Layoutvorlage neu erzeugen (189).</summary>
    public async Task RefreshPdfAsync(Guid id, CancellationToken ct = default)
    {
        using var response = await http.PostAsync(new Uri($"api/documents/{id}/pdf/refresh", UriKind.Relative), null, ct);
        await ApiException.EnsureSuccessAsync(response, ct);
    }

    public static string ImageUrl(Guid documentId, Guid attachmentId) => $"api/documents/{documentId}/attachments/{attachmentId}";

    public Task<TextDocumentDto> TextAsync(Guid id, CancellationToken ct = default) => http.GetAsync<TextDocumentDto>($"api/documents/{id}/text", ct);

    public Task<TextDocumentDto> SaveTextAsync(Guid id, string text, int baseVersion, int? baseRevision = null, CancellationToken ct = default) =>
        http.SendAsync<TextSaveRequest, TextDocumentDto>(HttpMethod.Put, $"api/documents/{id}/text", new TextSaveRequest(text, baseVersion) { BaseRevision = baseRevision }, ct);

    /// <summary>Ungespeicherten Text im Hintergrund sichern bzw. die Sicherung verwerfen (312).</summary>
    public Task BackupTextAsync(Guid id, string text, CancellationToken ct = default) =>
        http.SendAsync(HttpMethod.Put, $"api/documents/{id}/text/backup", new TextBackupRequest(text), ct);

    public Task DiscardTextBackupAsync(Guid id, CancellationToken ct = default) => http.SendAsync(HttpMethod.Delete, $"api/documents/{id}/text/backup", ct);
}
