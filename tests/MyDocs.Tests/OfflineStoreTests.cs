using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.Desktop.Core;
using MyDocs.Desktop.Core.Offline;
using MyDocs.Server.Data;
using MyDocs.Shared;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;

namespace MyDocs.Tests;

/// <summary>Offline lesen im Desktop-Client (38, 251): verschlüsselte Kopien markierter Einträge.</summary>
public sealed class OfflineStoreTests(ServerFixture server) : IClassFixture<ServerFixture>, IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static int _counter;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mydocs-offline-tests", Guid.NewGuid().ToString("N"));
    private readonly MemorySecretStore _secrets = new();
    private HttpClient _admin = null!;
    private HttpClient _bea = null!;
    private Guid _person;
    private string _beaToken = null!;
    private bool _offline;

    public async ValueTask InitializeAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        _admin = await TestAccounts.AdminAsync(server);
        _bea = await TestAccounts.CreateAsync(server, _admin, $"off-bea{n}@example.test", $"Bea {n}", HouseholdRoles.Member);
        _person = (await TestAccounts.MeAsync(_bea)).PersonId!.Value;
        _beaToken = (await DeviceTests.ConnectAsync(server, _bea)).AccessToken;
    }

    public ValueTask DisposeAsync()
    {
        _admin.Dispose();
        _bea.Dispose();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }

        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task LargeFilesSurviveTheRoundTripAndTamperingIsNoticed()
    {
        var key = OfflineCrypto.NewKey();
        foreach (var size in new[] { 0, 10, 1024 * 1024, 2_500_000 })
        {
            var plain = RandomNumberGenerator.GetBytes(size);
            var sealedData = await OfflineCrypto.EncryptAsync(key, plain, Ct);
            Assert.Equal(plain, await OfflineCrypto.DecryptAsync(key, sealedData, Ct));
        }

        var data = await OfflineCrypto.EncryptAsync(key, RandomNumberGenerator.GetBytes(2_500_000), Ct);
        var changed = (byte[])data.Clone();
        changed[2_000_000] ^= 1;
        await Assert.ThrowsAnyAsync<CryptographicException>(() => OfflineCrypto.DecryptAsync(key, changed, Ct));
        // Nur die ersten beiden Blöcke: Der letzte fehlt, das fällt auf.
        await Assert.ThrowsAnyAsync<CryptographicException>(() => OfflineCrypto.DecryptAsync(key, data[..(12 + 2 * (5 + 1024 * 1024 + 16))], Ct));
        await Assert.ThrowsAnyAsync<CryptographicException>(() => OfflineCrypto.DecryptAsync(OfflineCrypto.NewKey(), data, Ct));
    }

    [Fact]
    public async Task MarkedEntriesAreKeptEncryptedAndFollowTheServer()
    {
        var item = await ObjectAsync("Hausrat");
        var police = await UploadAsync($"/api/objects/{item}/documents", "Police Fassung 1", "Police.pdf");
        await UploadAsync($"/api/objects/{item}/documents", "Rechnung Sofa", "Sofa.pdf");
        var other = await ObjectAsync("Nicht markiert");
        await UploadAsync($"/api/objects/{other}/documents", "Fremd", "Fremd.pdf");

        var store = Store();
        await store.SetMarkedAsync(item, true, Ct);
        var entry = Assert.Single(store.Entries);
        Assert.Equal(("Hausrat", 2), (entry.Title, entry.Documents.Count));
        Assert.True(store.IsMarked(item));
        Assert.Contains(entry.Persons, p => p.Key == _person);

        // Auf dem Datenträger steht nichts im Klartext, auch kein Titel.
        foreach (var file in Directory.EnumerateFiles(store.Root, "*", SearchOption.AllDirectories))
        {
            var text = Encoding.UTF8.GetString(await File.ReadAllBytesAsync(file, Ct));
            Assert.DoesNotContain("Police", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Hausrat", text, StringComparison.Ordinal);
        }

        var folder = Directory.CreateDirectory(Path.Combine(_root, "open")).FullName;
        var path = await store.ExtractAsync(entry.Documents.Single(d => d.Id == police), folder, Ct);
        Assert.Equal("Police Fassung 1", await File.ReadAllTextAsync(path, Ct));

        // Im Protokoll als Offline-Kopie erkennbar.
        using (var scope = server.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MyDocsDbContext>();
            Assert.True(await db.AuditLog.AnyAsync(a => a.Action == AuditActions.DocumentDownloaded && a.DocumentId == police && a.Details!.EndsWith("(offline)"), Ct));
        }

        // Neuer Stand desselben Entwurfs (310): Der Abgleich holt ihn und entfernt die alte Kopie.
        await UploadAsync($"/api/documents/{police}/versions", "Police Fassung 2", "Police.pdf");
        var before = Directory.GetFiles(Path.Combine(store.Root, "files")).Length;
        Assert.True(await store.SyncAsync(Ct));
        var copy = store.Entries.Single().Documents.Single(d => d.Id == police);
        Assert.Equal(1, copy.Version);
        Assert.Equal("Police Fassung 2", await File.ReadAllTextAsync(await store.ExtractAsync(copy, Directory.CreateDirectory(Path.Combine(_root, "open2")).FullName, Ct), Ct));
        Assert.Equal(before, Directory.GetFiles(Path.Combine(store.Root, "files")).Length);

        // Ohne Netz bleibt der Stand, und ein neuer Start liest ihn vom Datenträger.
        _offline = true;
        Assert.False(await store.SyncAsync(Ct));
        Assert.NotNull(store.LastError);
        var restarted = Store();
        await restarted.LoadAsync(Ct);
        Assert.Equal(2, restarted.Entries.Single().Documents.Count);

        // Im Papierkorb gelandet: Beim nächsten Abgleich verschwindet der Eintrag mit seinen Kopien und seiner Markierung.
        _offline = false;
        Assert.Equal(System.Net.HttpStatusCode.NoContent, (await _bea.DeleteAsync(new Uri($"/api/objects/{item}", UriKind.Relative), Ct)).StatusCode);
        Assert.True(await restarted.SyncAsync(Ct));
        Assert.Empty(restarted.Entries);
        Assert.False(restarted.IsMarked(item));
        Assert.Empty(Directory.GetFiles(Path.Combine(store.Root, "files")));
    }

    [Fact]
    public async Task UnmarkingAndDisconnectingRemoveTheCopies()
    {
        var item = await ObjectAsync("Girokonto");
        await UploadAsync($"/api/objects/{item}/documents", "Kontoauszug", "Auszug.pdf");
        var store = Store();
        await store.SetMarkedAsync(item, true, Ct);
        Assert.Single(Directory.GetFiles(Path.Combine(store.Root, "files")));

        await store.SetMarkedAsync(item, false, Ct);
        Assert.Empty(store.Entries);
        Assert.Empty(Directory.GetFiles(Path.Combine(store.Root, "files")));

        await store.SetMarkedAsync(item, true, Ct);
        await store.ClearAsync(Ct);
        Assert.False(Directory.Exists(store.Root));
        Assert.Empty(_secrets.Secrets);
        Assert.Empty(store.Entries);
    }

    private OfflineStore Store() => new(new DesktopPaths(_root), _secrets, DeviceClient, server.Clock);

    private sealed class OfflineHandler(Func<bool> offline) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            offline() ? throw new HttpRequestException("Kein Netz") : base.SendAsync(request, cancellationToken);
    }

    private HttpClient DeviceClient()
    {
        var client = new HttpClient(new OfflineHandler(() => _offline) { InnerHandler = server.Server.CreateHandler() }) { BaseAddress = new Uri("https://localhost/") };
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _beaToken);
        client.DefaultRequestHeaders.Add(ApiHeaders.Csrf, ApiHeaders.CsrfValue);
        return client;
    }

    private async Task<Guid> ObjectAsync(string title)
    {
        var data = new ObjectData { Title = title, Fields = new() { ["insuranceKind"] = "liability", ["insurer"] = "HUK" } };
        var created = await _bea.PostAsJsonAsync("/api/objects", new ObjectSaveRequest("insurance", data, null, _person), Ct);
        created.EnsureSuccessStatusCode();
        return (await created.Content.ReadFromJsonAsync<ObjectDto>(Ct))!.Id;
    }

    private async Task<Guid> UploadAsync(string path, string content, string fileName)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(content));
        file.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        form.Add(file, "file", fileName.Replace(".pdf", ".txt", StringComparison.Ordinal));
        var response = await _bea.PostAsync(new Uri(path, UriKind.Relative), form, Ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<DocumentDto>(Ct))!.Id;
    }
}
