using Microsoft.Extensions.DependencyInjection;
using MyDocs.ApiClient;

namespace MyDocs.UI.Services;

/// <summary>
/// Adressen von Inhalten: im Browser die API mit dem Sitzungs-Cookie, im Desktop-Client das Schema des Hosts mit dem
/// Gerätetoken. Herunterladen läuft über <see cref="Downloader"/>; hier steht nur das Öffnen.
/// </summary>
public sealed class DocumentLinks(IServiceProvider services)
{
    private IDesktopPlatform? Desktop => services.GetService<IDesktopPlatform>();

    public bool IsDesktop => Desktop is not null;

    public string Preview(Guid id, int? version = null) => Wrap(DocumentClient.PreviewUrl(id, version));

    public string Thumbnail(Guid id, int? version = null) => Wrap(DocumentClient.ThumbnailUrl(id, version));

    /// <summary>Bild aus dem Kapitel-Editor (194).</summary>
    public string Image(Guid documentId, Guid attachmentId) => Wrap(MyDocs.ApiClient.ChapterClient.ImageUrl(documentId, attachmentId));

    /// <summary>Ziel für den Titel eines Dokuments ohne Vorschau; null im Desktop, dort öffnet <c>OpenAsync</c> die Datei.</summary>
    public string? Download(Guid id, int? version = null, Guid? entry = null) => Desktop is null ? DocumentClient.ContentUrl(id, version, download: true, entry) : null;

    /// <summary>Vorschau des Arbeitsstands, im Rahmen anzeigbar.</summary>
    public string DraftPreview(Guid id, Guid token) => Wrap(MyDocs.ApiClient.ChapterClient.DraftPreviewUrl(id, token));

    /// <summary>Eigenes Profilbild (232) zur Kennung aus <c>MeDto.Picture</c>.</summary>
    public string ProfilePicture(string picture) => Wrap(AuthClient.PictureUrl(picture));

    public string Probe(Guid templateId) => Wrap(MyDocs.ApiClient.TemplateClient.ProbeUrl(templateId));

    public Task OpenAsync(Guid id, int? version, string fileName) => Desktop?.OpenAsync(id, version, fileName) ?? Task.CompletedTask;

    /// <summary>Datei zu einem API-Pfad (etwa das Entwurfs-PDF) im Desktop mit der Standard-App öffnen.</summary>
    public Task OpenAsync(string apiPath, string fileName) => Desktop?.OpenResourceAsync(apiPath, fileName) ?? Task.CompletedTask;

    private string Wrap(string path) => Desktop?.ResourceUrl(path) ?? path;
}
