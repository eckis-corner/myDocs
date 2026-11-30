using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.Server.Data;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Auth;
using MyDocs.Shared.Household;

namespace MyDocs.Tests;

/// <summary>Profilbild im eigenen Konto (232): verschlüsselt im BlobStore, nur für das eigene Konto, alte Bilder verschwinden.</summary>
public sealed class ProfilePictureTests(ServerFixture server) : IClassFixture<ServerFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpClient> MemberAsync()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        return await TestAccounts.CreateAsync(server, admin, $"bild-{Guid.NewGuid():N}@example.test", "Bea Bild", HouseholdRoles.Member);
    }

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, byte[] content, string fileName)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", fileName);
        return await client.PutAsync(new Uri("/api/account/picture", UriKind.Relative), form, Ct);
    }

    /// <summary>Gleicher Inhalt liegt nur einmal da (22); angehängte Bytes nach dem Bild machen jede Datei eindeutig.</summary>
    private static byte[] Unique(byte[] jpeg) => [.. jpeg, .. Guid.NewGuid().ToByteArray()];

    private async Task<bool> BlobExistsAsync(string hash)
    {
        using var scope = server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MyDocsDbContext>();
        return await db.Blobs.AnyAsync(b => b.Hash == hash, Ct) && File.Exists(Path.Combine(server.DataDirectory, "files", hash[..2], hash));
    }

    private async Task<string?> HashOfAsync(Guid userId)
    {
        using var scope = server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MyDocsDbContext>();
        return await db.Users.Where(u => u.Id == userId).Select(u => u.PictureHash).SingleAsync(Ct);
    }

    [Fact]
    public async Task APictureIsStoredShownAndReplaced()
    {
        using var member = await MemberAsync();
        Assert.Null((await TestAccounts.MeAsync(member)).Picture);
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync(new Uri("/api/account/picture", UriKind.Relative), Ct)).StatusCode);

        var image = Unique(TestImages.RgbJpeg);
        var uploaded = await UploadAsync(member, image, "ich.jpg");
        Assert.Equal(HttpStatusCode.OK, uploaded.StatusCode);
        var first = (await uploaded.Content.ReadFromJsonAsync<ProfilePictureDto>(Ct))!.Picture;
        var me = await TestAccounts.MeAsync(member);
        Assert.NotNull(first);
        Assert.Equal(first, me.Picture);

        using (var picture = await member.GetAsync(new Uri($"/api/account/picture?v={first}", UriKind.Relative), Ct))
        {
            Assert.Equal(HttpStatusCode.OK, picture.StatusCode);
            Assert.Equal("image/jpeg", picture.Content.Headers.ContentType?.MediaType);
            Assert.Equal(image, await picture.Content.ReadAsByteArrayAsync(Ct));
        }

        var oldHash = (await HashOfAsync(me.Id))!;
        Assert.True(await BlobExistsAsync(oldHash));

        // Ein neues Bild ersetzt das alte; das alte verschwindet samt Datei.
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(member, Unique(TestImages.GrayJpeg), "neu.jpg")).StatusCode);
        var second = (await TestAccounts.MeAsync(member)).Picture;
        Assert.NotEqual(first, second);
        Assert.False(await BlobExistsAsync(oldHash));

        var audit = (await member.GetFromJsonAsync<List<AuditEntryDto>>("/api/audit", Ct))!;
        Assert.Equal(2, audit.Count(e => e.Action == AuditActions.ProfilePictureChanged));
    }

    [Fact]
    public async Task OnlyImagesAreAccepted()
    {
        using var member = await MemberAsync();

        var svg = await UploadAsync(member, "<svg xmlns=\"http://www.w3.org/2000/svg\"/>"u8.ToArray(), "bild.svg");
        Assert.Equal(HttpStatusCode.BadRequest, svg.StatusCode);
        Assert.Contains(AuthErrors.PictureInvalid, await svg.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);

        // Nur der Kopf eines JPEG ohne Bildgröße reicht nicht.
        var broken = await UploadAsync(member, [0xFF, 0xD8, 0xFF, 0xE0, 0, 0], "kaputt.jpg");
        Assert.Equal(HttpStatusCode.BadRequest, broken.StatusCode);
        Assert.Null((await TestAccounts.MeAsync(member)).Picture);
    }

    [Fact]
    public async Task RemovingThePictureDeletesIt()
    {
        using var member = await MemberAsync();
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(member, Unique(TestImages.RgbJpeg), "ich.jpg")).StatusCode);
        var me = await TestAccounts.MeAsync(member);
        var hash = (await HashOfAsync(me.Id))!;

        var removed = await member.DeleteAsync(new Uri("/api/account/picture", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Null((await TestAccounts.MeAsync(member)).Picture);
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync(new Uri("/api/account/picture", UriKind.Relative), Ct)).StatusCode);
        Assert.Contains((await member.GetFromJsonAsync<List<AuditEntryDto>>("/api/audit", Ct))!, e => e.Action == AuditActions.ProfilePictureRemoved);
        Assert.False(await BlobExistsAsync(hash));
    }

    [Fact]
    public async Task EachAccountSeesOnlyItsOwnPicture()
    {
        using var first = await MemberAsync();
        using var second = await MemberAsync();
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(first, Unique(TestImages.RgbJpeg), "ich.jpg")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await second.GetAsync(new Uri("/api/account/picture", UriKind.Relative), Ct)).StatusCode);
    }
}
