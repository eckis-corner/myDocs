using System.Net;
using System.Text.Json;
using MyDocs.ApiClient;
using MyDocs.Desktop.Core.Secrets;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Objects;

namespace MyDocs.Desktop.Core.Offline;

/// <summary>Verweis auf einen anderen Eintrag, nur mit Titel und Typ.</summary>
public sealed record OfflineLink(Guid Id, string Title, string TypeKey);

/// <summary>Aktuelle Version eines Dokuments; <see cref="File"/> ist die verschlüsselte Kopie im Offline-Ordner.</summary>
public sealed record OfflineDocument(Guid Id, string? Number, string Title, DateOnly? Date, string? Kind, int Version, string FileName, string ContentType, long Size,
    string File);

/// <summary>Ein markierter Eintrag mit allem, was das Datenblatt offline braucht.</summary>
public sealed record OfflineEntry(ObjectDto Item, List<OfflineDocument> Documents, List<OfflineLink> References, List<OfflineLink> Incoming,
    Dictionary<Guid, string> Persons, DateTimeOffset SyncedAt)
{
    public Guid Id => Item.Id;

    public string Title => Item.Data.Title;
}

/// <summary>
/// Offline lesen im Desktop-Client (38, 251): markierte Einträge mit Datenblatt und der aktuellen Version jedes
/// Dokuments, verschlüsselt mit einem Schlüssel aus dem Schlüsselspeicher des Systems. Der Abgleich holt neue Versionen,
/// entfernt, was nicht mehr da ist, und vergisst Einträge, die die Person nicht mehr sehen darf. Trennen löscht alles.
/// </summary>
public sealed class OfflineStore(DesktopPaths paths, ISecretStore secrets, Func<HttpClient> api, TimeProvider time) : IDisposable
{
    internal const string KeyName = "offline-key";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private OfflineIndex _index = new([], []);
    private bool _loaded;

    private sealed record OfflineIndex(List<Guid> Marked, List<OfflineEntry> Entries);

    public string Root => Path.Combine(paths.Root, "offline");

    private string Files => Path.Combine(Root, "files");

    private string IndexPath => Path.Combine(Root, "index.bin");

    public IReadOnlyList<OfflineEntry> Entries => _index.Entries;

    public bool IsMarked(Guid objectId) => _index.Marked.Contains(objectId);

    public DateTimeOffset? LastSync { get; private set; }

    /// <summary>Letzter Fehler beim Abgleich (etwa kein Netz); null nach einem erfolgreichen Abgleich.</summary>
    public string? LastError { get; private set; }

    public event Action? Changed;

    /// <summary>Liest den Stand vom Datenträger; ohne Schlüssel oder mit beschädigter Datei beginnt er leer.</summary>
    public async Task LoadAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            await EnsureLoadedAsync(ct);
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke();
    }

    /// <summary>Markiert einen Eintrag für dieses Gerät oder hebt die Markierung auf; danach gleicht der Store sofort ab.</summary>
    public async Task SetMarkedAsync(Guid objectId, bool marked, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            await EnsureLoadedAsync(ct);
            var list = _index.Marked.Where(id => id != objectId).ToList();
            if (marked)
            {
                list.Add(objectId);
            }

            _index = new OfflineIndex(list, marked ? _index.Entries : [.. _index.Entries.Where(e => e.Id != objectId)]);
            await SaveAsync(ct);
            RemoveOrphans();
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke();
        if (marked)
        {
            await SyncAsync(ct);
        }
    }

    /// <summary>Gleicht alle markierten Einträge ab; false, wenn der Server nicht erreichbar war (der alte Stand bleibt).</summary>
    public async Task<bool> SyncAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            await EnsureLoadedAsync(ct);
            if (_index.Marked.Count == 0)
            {
                RemoveOrphans();
                return true;
            }

            using var http = api();
            var objects = new ObjectClient(http);
            var documents = new DocumentClient(http);
            var summaries = (await objects.ListAsync(ct: ct)).ToDictionary(o => o.Id);
            var persons = (await new PersonClient(http).GetAllAsync(ct)).ToDictionary(p => p.Id, p => p.DisplayName);
            var marked = new List<Guid>();
            var entries = new List<OfflineEntry>();
            foreach (var id in _index.Marked)
            {
                ObjectDto item;
                try
                {
                    item = await objects.GetAsync(id, ct);
                }
                catch (ApiException exception) when (exception.Status is HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
                {
                    // Gelöscht oder nicht mehr sichtbar: auch offline weg.
                    continue;
                }

                if (item.DeletedAt is not null)
                {
                    continue;
                }

                marked.Add(id);
                var copies = new List<OfflineDocument>();
                foreach (var document in await documents.ListAsync(id, ct))
                {
                    var current = document.Current;
                    // Ein Entwurf behält beim Speichern seine Nummer (310); der Stand gehört deshalb mit in den Namen.
                    var file = current.Revision == 0 ? $"{document.Id:N}-{current.Number}.bin" : $"{document.Id:N}-{current.Number}-{current.Revision}.bin";
                    if (!File.Exists(Path.Combine(Files, file)))
                    {
                        await DownloadAsync(http, document.Id, current.Number, file, ct);
                    }

                    copies.Add(new OfflineDocument(document.Id, document.Number, document.Title, document.DocumentDate, document.Kind, current.Number,
                        current.DownloadName ?? current.FileName, current.ContentType, current.Size, file));
                }

                var text = id.ToString();
                var references = item.Data.Fields.Values.Concat(item.Data.Locations.Values.Select(v => v.ToString()))
                    .Select(v => Guid.TryParse(v, out var target) ? target : Guid.Empty)
                    .Where(target => target != id && summaries.ContainsKey(target)).Distinct()
                    .Select(target => new OfflineLink(target, summaries[target].ReferenceName, summaries[target].TypeKey)).ToList();
                var incoming = summaries.Values.Where(o => o.Id != id && (o.Fields.ContainsValue(text) || o.Locations.ContainsValue(id)))
                    .Select(o => new OfflineLink(o.Id, o.ReferenceName, o.TypeKey)).ToList();
                entries.Add(new OfflineEntry(item, copies, references, incoming, persons, time.GetUtcNow()));
            }

            _index = new OfflineIndex(marked, entries);
            await SaveAsync(ct);
            RemoveOrphans();
            LastSync = time.GetUtcNow();
            LastError = null;
            return true;
        }
        catch (HttpRequestException exception)
        {
            LastError = exception.Message;
            return false;
        }
        catch (ApiException exception)
        {
            LastError = exception.Code;
            return false;
        }
        finally
        {
            _gate.Release();
            Changed?.Invoke();
        }
    }

    /// <summary>Entschlüsselt die Kopie eines Dokuments in <paramref name="folder"/> und liefert den Pfad.</summary>
    public async Task<string> ExtractAsync(OfflineDocument document, string folder, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(document);
        var path = Path.Combine(folder, Path.GetFileName(document.FileName));
        await using var output = File.Create(path);
        await ExtractAsync(document, output, ct);
        return path;
    }

    public async Task ExtractAsync(OfflineDocument document, Stream output, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(document);
        var key = await KeyAsync(create: false, ct) ?? throw new InvalidOperationException("Kein Offline-Schlüssel.");
        await using var input = File.OpenRead(Path.Combine(Files, document.File));
        await OfflineCrypto.DecryptAsync(key, input, output, ct);
    }

    /// <summary>Beim Trennen oder Widerruf: Kopien, Stand und Schlüssel löschen.</summary>
    public async Task ClearAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            _index = new OfflineIndex([], []);
            _loaded = true;
            LastSync = null;
            LastError = null;
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }

            await secrets.DeleteAsync(KeyName, ct);
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke();
    }

    public void Dispose() => _gate.Dispose();

    private async Task EnsureLoadedAsync(CancellationToken ct)
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;
        if (!File.Exists(IndexPath) || await KeyAsync(create: false, ct) is not { } key)
        {
            return;
        }

        try
        {
            var plain = await OfflineCrypto.DecryptAsync(key, await File.ReadAllBytesAsync(IndexPath, ct), ct);
            _index = JsonSerializer.Deserialize<OfflineIndex>(plain, Json) ?? _index;
            LastSync = _index.Entries.Count > 0 ? _index.Entries.Max(e => e.SyncedAt) : null;
        }
        catch (Exception exception) when (exception is System.Security.Cryptography.CryptographicException or JsonException)
        {
            // Unlesbar (anderer Schlüssel, beschädigt): neu beginnen.
            _index = new OfflineIndex([], []);
        }
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        DesktopPaths.EnsurePrivateDirectory(Root);
        var key = await KeyAsync(create: true, ct);
        var data = await OfflineCrypto.EncryptAsync(key!, JsonSerializer.SerializeToUtf8Bytes(_index, Json), ct);
        var temp = IndexPath + ".tmp";
        await File.WriteAllBytesAsync(temp, data, ct);
        File.Move(temp, IndexPath, overwrite: true);
    }

    private async Task DownloadAsync(HttpClient http, Guid documentId, int version, string file, CancellationToken ct)
    {
        DesktopPaths.EnsurePrivateDirectory(Files);
        var key = await KeyAsync(create: true, ct);
        using var response = await http.GetAsync(new Uri($"api/documents/{documentId}/content?version={version}&download=true&offline=true", UriKind.Relative),
            HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new ApiException(response.StatusCode, "download-failed");
        }

        var target = Path.Combine(Files, file);
        var temp = target + ".tmp";
        await using (var input = await response.Content.ReadAsStreamAsync(ct))
        await using (var output = File.Create(temp))
        {
            await OfflineCrypto.EncryptAsync(key!, input, output, ct);
        }

        File.Move(temp, target, overwrite: true);
    }

    /// <summary>Kopien, auf die kein Eintrag mehr verweist (neue Version, Markierung aufgehoben, Dokument entfernt).</summary>
    private void RemoveOrphans()
    {
        if (!Directory.Exists(Files))
        {
            return;
        }

        var used = _index.Entries.SelectMany(e => e.Documents).Select(d => d.File).ToHashSet(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(Files))
        {
            if (!used.Contains(Path.GetFileName(path)))
            {
                File.Delete(path);
            }
        }
    }

    private async Task<byte[]?> KeyAsync(bool create, CancellationToken ct)
    {
        if (await secrets.GetAsync(KeyName, ct) is { } stored)
        {
            return Convert.FromBase64String(stored);
        }

        if (!create)
        {
            return null;
        }

        var key = OfflineCrypto.NewKey();
        await secrets.SetAsync(KeyName, Convert.ToBase64String(key), ct);
        return key;
    }
}
