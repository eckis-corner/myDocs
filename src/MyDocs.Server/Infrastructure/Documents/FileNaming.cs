using System.Globalization;
using System.Resources;
using Microsoft.EntityFrameworkCore;
using MyCommon.Catalog;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Server.Infrastructure.Settings;
using MyDocs.Server.Infrastructure.Templates;
using MyDocs.Shared.Admin;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Objects;

namespace MyDocs.Server.Infrastructure.Documents;

/// <summary>
/// Dateinamen nach dem Format des Administrators (299). Der interne Name steht an jeder Version und folgt Titel, Datum
/// und Dokumentart; der Name beim Herunterladen entsteht jedes Mal neu und nennt dazu den Eintrag. Der Name vom
/// Hochladen bleibt daneben erhalten (<see cref="DocumentVersion.OriginalName"/>).
/// </summary>
internal sealed class FileNaming
{
    private const string AppliedKey = "documents:file-names";
    private const int BatchSize = 200;
    private static readonly ResourceManager Texts = new(typeof(MyDocs.UI.Resources.SharedResource));
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de");

    private readonly FileNameFormat _stored;
    private readonly FileNameFormat _download;
    private readonly DocumentKindCatalog _kinds;

    private FileNaming(FileNameSettingsDto settings, DocumentKindCatalog kinds)
    {
        _stored = FileNameFormat.ParseOr(settings.Stored, FileNameSettingsDto.DefaultStored);
        _download = FileNameFormat.ParseOr(settings.Download, FileNameSettingsDto.DefaultDownload);
        _kinds = kinds;
    }

    /// <summary>Der Eintrag, der im Namen steht.</summary>
    internal sealed record Entry(Guid Id, string Title, string TypeKey);

    public static async Task<FileNaming> LoadAsync(MyDocsDbContext db, CancellationToken ct, DocumentKindCatalog? kinds = null) =>
        new(await SettingsAsync(db, ct), kinds ?? await DocumentSettingsStore.KindsAsync(db, ct));

    /// <summary>Interner Name aller Versionen; gespeichert wird mit dem nächsten <c>SaveChanges</c> des Aufrufers.</summary>
    public async Task ApplyAsync(MyDocsDbContext db, Document document, IEnumerable<DocumentVersion> versions, CancellationToken ct)
    {
        // Ein neues Dokument bekommt seine Nummer sonst erst beim Einfügen.
        if (_stored.UsesNumber && document.Number == 0)
        {
            document.Number = await DocumentNumberSequence.NextAsync(db, ct);
        }

        Apply(document, versions);
    }

    private void Apply(Document document, IEnumerable<DocumentVersion> versions)
    {
        foreach (var version in versions)
        {
            version.FileName = _stored.Build(Values(document, version.OriginalName, null), Path.GetExtension(version.FileName));
        }
    }

    /// <summary>
    /// Name beim Herunterladen. Ältere Versionen tragen ihre Nummer, damit sie sich nicht mit der aktuellen verwechseln
    /// lassen; <paramref name="extension"/> ersetzt die Endung, etwa beim PDF einer Word-Datei.
    /// </summary>
    public string Download(Document document, DocumentVersion version, int latest, Entry? entry, string? extension = null) =>
        _download.Build(Values(document, version.OriginalName, entry), extension ?? Path.GetExtension(version.FileName),
            version.Number < latest ? $" (Version {version.Number.ToString(CultureInfo.InvariantCulture)})" : string.Empty);

    /// <summary>Name einer Ausgabe des Arbeitsstands: „… (Entwurf).pdf“.</summary>
    public string Draft(Document document, string title, Entry? entry) =>
        _download.Build(Values(document, null, entry) with { Title = title }, "pdf", " (Entwurf)");

    /// <summary>
    /// Der Eintrag für den Namen: der geöffnete, wenn das Dokument daran hängt und die Person ihn sieht, sonst der
    /// alphabetisch erste sichtbare; null im Posteingang.
    /// </summary>
    public static async Task<Entry?> EntryAsync(MyDocsDbContext db, ObjectAccess access, Caller caller, Guid documentId, Guid? preferred, CancellationToken ct)
    {
        var linked = db.DocumentObjects.Where(l => l.DocumentId == documentId).Select(l => l.ObjectId);
        var visible = await access.Visible(caller).Concat(access.Visible(caller, deleted: true)).Where(o => linked.Contains(o.Id))
            .Select(o => new { o.Id, o.Title, o.TypeKey }).ToListAsync(ct);
        return Choose(visible.Select(o => new Entry(o.Id, o.Title, o.TypeKey)), preferred);
    }

    public static Entry? Choose(IEnumerable<Entry> entries, Guid? preferred) =>
        entries.OrderByDescending(o => o.Id == preferred).ThenBy(o => o.Title, StringComparer.CurrentCultureIgnoreCase).FirstOrDefault();

    /// <summary>
    /// Benennt den Bestand um, wenn das interne Format nicht das zuletzt angewendete ist: beim ersten Start nach dem
    /// Update und nach jeder Änderung des Formats. Bricht es ab, holt der nächste Start den Rest nach.
    /// </summary>
    public static async Task<int> RenameAllAsync(MyDocsDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var format = (await SettingsAsync(db, ct)).Stored;
        if (await DocumentSettingsStore.ReadAsync<string>(db, AppliedKey, ct) == format)
        {
            return 0;
        }

        var naming = await LoadAsync(db, ct);
        var renamed = 0;
        var ids = await db.Documents.OrderBy(d => d.Id).Select(d => d.Id).ToListAsync(ct);
        foreach (var batch in ids.Chunk(BatchSize))
        {
            // Nur was im Namen stehen kann; der erkannte Text kann je Dokument sehr lang sein.
            var documents = await db.Documents.AsNoTracking().Where(d => batch.Contains(d.Id))
                .Select(d => new Document { Id = d.Id, Number = d.Number, Title = d.Title, DocumentDate = d.DocumentDate, CreatedAt = d.CreatedAt, Kind = d.Kind }).ToListAsync(ct);
            var versions = (await db.DocumentVersions.Where(v => batch.Contains(v.DocumentId)).ToListAsync(ct)).ToLookup(v => v.DocumentId);
            foreach (var document in documents)
            {
                naming.Apply(document, versions[document.Id]);
            }

            renamed += await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
        }

        await DocumentSettingsStore.WriteAsync(db, AppliedKey, format, now, ct);
        return renamed;
    }

    public static async Task RenameAllAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        await RenameAllAsync(scope.ServiceProvider.GetRequiredService<MyDocsDbContext>(), scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow(), ct);
    }

    private static async Task<FileNameSettingsDto> SettingsAsync(MyDocsDbContext db, CancellationToken ct) =>
        (await DocumentSettingsStore.ReadAsync<AdminSettingsDto>(db, SettingsStore.SettingKey, ct))?.FileNames ?? new FileNameSettingsDto();

    private FileNameValues Values(Document document, string? originalName, Entry? entry)
    {
        var type = MyDocsCatalog.Lookup(entry?.TypeKey);
        return new FileNameValues
        {
            Entry = entry?.Title,
            EntryType = type is null ? null : CatalogTexts.Find($"Type_{type.Key}", German),
            Area = type is null ? null : CatalogTexts.Find($"Area_{type.Area}", German),
            Title = document.Title,
            DocumentDate = document.DocumentDate,
            UploadedAt = TimeZoneInfo.ConvertTime(document.CreatedAt, TimeZoneInfo.Local).DateTime,
            Kind = document.Kind is { } kind ? _kinds.CustomName(kind) ?? Texts.GetString($"DocumentKind_{kind}", German) : null,
            Number = document.Number == 0 ? null : DocumentNumbers.Format(document.Number),
            OriginalName = Path.GetFileNameWithoutExtension(originalName),
        };
    }
}
