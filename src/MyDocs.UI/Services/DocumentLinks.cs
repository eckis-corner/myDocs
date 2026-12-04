using Microsoft.Extensions.DependencyInjection;
using MyDocs.ApiClient;

namespace MyDocs.UI.Services;

/// <summary>
/// Adressen von Inhalten: im Browser die API mit dem Sitzungs-Cookie, im Desktop-Client das Schema des Hosts mit dem
/// Gerätetoken. Downloads sind im Browser Links, im Desktop ein Öffnen mit der Standard-App.
/// </summary>
public sealed class DocumentLinks(IServiceProvider services)
{
    private IDesktopPlatform? Desktop => services.GetService<IDesktopPlatform>();

    public bool IsDesktop => Desktop is not null;

    public string Preview(Guid id, int? version = null) => Wrap(DocumentClient.PreviewUrl(id, version));

    public string Thumbnail(Guid id, int? version = null) => Wrap(DocumentClient.ThumbnailUrl(id, version));

    /// <summary>Bild aus dem Kapitel-Editor (194).</summary>
    public string Image(Guid documentId, Guid attachmentId) => Wrap(MyDocs.ApiClient.ChapterClient.ImageUrl(documentId, attachmentId));

    /// <summary>Link zum Herunterladen; null im Desktop, dort <see cref="OpenAsync"/>.</summary>
    public string? Download(Guid id, int? version = null) => Desktop is null ? DocumentClient.ContentUrl(id, version, download: true) : null;

    /// <summary>PDF und Word eines Kapiteldokuments zum Herunterladen (nur im Browser).</summary>
    public string? Pdf(Guid id) => Desktop is null ? MyDocs.ApiClient.ChapterClient.PdfUrl(id) : null;

    public string? Docx(Guid id) => Desktop is null ? MyDocs.ApiClient.ChapterClient.DocxUrl(id) : null;

    /// <summary>Vorschau des Arbeitsstands, im Rahmen anzeigbar.</summary>
    public string DraftPreview(Guid id, Guid token) => Wrap(MyDocs.ApiClient.ChapterClient.DraftPreviewUrl(id, token));

    /// <summary>Link zum Herunterladen des Entwurfs-PDF; null im Desktop, dort <see cref="OpenDraftPreviewAsync"/>.</summary>
    public string? DraftDownload(Guid id, Guid token) => Desktop is null ? MyDocs.ApiClient.ChapterClient.DraftPreviewUrl(id, token, download: true) : null;

    /// <summary>Eigenes Profilbild (232) zur Kennung aus <c>MeDto.Picture</c>.</summary>
    public string ProfilePicture(string picture) => Wrap(AuthClient.PictureUrl(picture));

    public string Probe(Guid templateId) => Wrap(MyDocs.ApiClient.TemplateClient.ProbeUrl(templateId));

    /// <summary>Download einer Vorlage im Browser; im Desktop-Client gibt es ihn nicht (null).</summary>
    public string? Template(Guid id, int? version = null) => Desktop is null ? MyDocs.ApiClient.TemplateClient.ContentUrl(id, version) : null;

    public Task OpenAsync(Guid id, int? version, string fileName) => Desktop?.OpenAsync(id, version, fileName) ?? Task.CompletedTask;

    /// <summary>Entwurfs-PDF eines Kapiteldokuments im Desktop mit der Standard-App öffnen.</summary>
    public Task OpenDraftPreviewAsync(Guid id, Guid token, string fileName) =>
        Desktop?.OpenResourceAsync(MyDocs.ApiClient.ChapterClient.DraftPreviewUrl(id, token, download: true), fileName) ?? Task.CompletedTask;

    private string Wrap(string path) => Desktop?.ResourceUrl(path) ?? path;
}
