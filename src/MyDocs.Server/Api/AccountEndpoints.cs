using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Files;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Auth;
using MyDocs.Shared.Household;
using Microsoft.EntityFrameworkCore;

namespace MyDocs.Server.Api;

/// <summary>
/// Eigenes Konto: Passkeys verwalten (40, M1.2b), ein Passkey ersetzt bei der Anmeldung den Code der Authenticator-App;
/// Profilbild (232) wie in myLife, verschlüsselt im BlobStore; Name und Vorname (245) wie unter „Details“ in myLife.
/// </summary>
internal static partial class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/account/passkeys").RequireAuthorization();
        group.MapGet("/", ListAsync);
        group.MapPost("/options", OptionsAsync);
        group.MapPost("/", AddAsync);
        group.MapDelete("/{id}", RemoveAsync);

        var picture = app.MapGroup("/api/account/picture").RequireAuthorization();
        picture.MapGet("/", PictureAsync);
        picture.MapPut("/", SetPictureAsync).DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(ProfilePictureRules.MaxBytes + (1024 * 1024)));
        picture.MapDelete("/", RemovePictureAsync);

        app.MapPut("/api/account/profile", UpdateProfileAsync).RequireAuthorization();
        return app;
    }

    /// <summary>Eigene Details (245): Name und Vorname; die Person des Kontos im Haushalt heißt danach genauso.</summary>
    private static async Task<IResult> UpdateProfileAsync(UpdateProfileRequest request, ClaimsPrincipal principal, UserManager<AppUser> users,
        MyDocsDbContext db, AuditLog audit, CancellationToken ct)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        if (PersonNames.IsInvalid(request.LastName, request.FirstName))
        {
            return ApiProblems.Of(HouseholdErrors.NameRequired);
        }

        var before = user.DisplayName;
        user.SetName(request.LastName, request.FirstName);
        await users.UpdateAsync(user);
        await db.Persons.Where(p => p.UserId == user.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.DisplayName, user.DisplayName), ct);
        await audit.WriteAsync(AuditActions.ProfileChanged, user.Id, title: user.DisplayName,
            details: before == user.DisplayName ? null : before, ct: ct);
        return TypedResults.NoContent();
    }

    /// <summary>Kennung des Profilbilds für die Oberfläche: wechselt mit dem Bild, damit der Browser kein altes zeigt.</summary>
    internal static string? PictureVersion(AppUser user) => user.PictureHash is { Length: >= 16 } hash ? hash[..16] : null;

    private static async Task<IResult> PictureAsync(ClaimsPrincipal principal, UserManager<AppUser> users, BlobStore blobs, HttpResponse response)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        if (user.PictureHash is not { } hash)
        {
            return TypedResults.NotFound();
        }

        // Die Adresse enthält die Kennung des Bilds; ein neues Bild hat eine neue Adresse.
        response.Headers.CacheControl = "private, max-age=86400";
        return TypedResults.Stream(output => blobs.CopyToAsync(hash, output, response.HttpContext.RequestAborted), user.PictureType ?? "image/jpeg");
    }

    private static async Task<IResult> SetPictureAsync(HttpRequest request, ClaimsPrincipal principal, UserManager<AppUser> users, MyDocsDbContext db,
        BlobStore blobs, AuditLog audit, IOptions<MyDocsOptions> options, CancellationToken ct)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var upload = await DocumentEndpoints.ReadFileAsync(request, blobs, options.Value, ct);
        if (upload.Problem is { } problem)
        {
            return problem;
        }

        // Art am Inhalt erkennen, nicht an der Angabe des Browsers: nur PNG und JPEG mit lesbarer Größe.
        string? type = null;
        if (upload.Size <= ProfilePictureRules.MaxBytes)
        {
            var bytes = await blobs.ReadPrefixAsync(upload.Hash, ProfilePictureRules.MaxBytes, ct);
            type = ImageInfo.Size(bytes) is not null ? ImageInfo.ContentType(bytes) : null;
        }

        if (type is null)
        {
            await ReleaseAsync(upload.Hash, db, blobs, ct);
            return ApiProblems.Of(AuthErrors.PictureInvalid);
        }

        var previous = user.PictureHash;
        user.PictureHash = upload.Hash;
        user.PictureType = type;
        await users.UpdateAsync(user);
        if (previous is not null)
        {
            await ReleaseAsync(previous, db, blobs, ct);
        }

        await audit.WriteAsync(AuditActions.ProfilePictureChanged, user.Id, ct: ct);
        return TypedResults.Ok(new ProfilePictureDto(PictureVersion(user)));
    }

    private static async Task<IResult> RemovePictureAsync(ClaimsPrincipal principal, UserManager<AppUser> users, MyDocsDbContext db, BlobStore blobs,
        AuditLog audit, CancellationToken ct)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        if (user.PictureHash is not { } hash)
        {
            return TypedResults.NoContent();
        }

        user.PictureHash = null;
        user.PictureType = null;
        await users.UpdateAsync(user);
        await ReleaseAsync(hash, db, blobs, ct);
        await audit.WriteAsync(AuditActions.ProfilePictureRemoved, user.Id, ct: ct);
        return TypedResults.NoContent();
    }

    /// <summary>Gibt einen Verweis auf das Bild zurück; ohne weitere Verweise verschwindet die Datei.</summary>
    private static async Task ReleaseAsync(string hash, MyDocsDbContext db, BlobStore blobs, CancellationToken ct)
    {
        var unused = await blobs.ReleaseAsync(new Dictionary<string, int> { [hash] = 1 }, ct);
        await db.SaveChangesAsync(ct);
        foreach (var file in unused)
        {
            blobs.Delete(file);
        }
    }

    private static async Task<IResult> ListAsync(ClaimsPrincipal principal, UserManager<AppUser> users)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var passkeys = await users.GetPasskeysAsync(user);
        return TypedResults.Ok(passkeys.OrderBy(p => p.CreatedAt).Select(p => new PasskeyDto(Base64Url(p.CredentialId), p.Name ?? "Passkey", p.CreatedAt)).ToList());
    }

    private static async Task<IResult> OptionsAsync(ClaimsPrincipal principal, UserManager<AppUser> users, SignInManager<AppUser> signIn)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var json = await signIn.MakePasskeyCreationOptionsAsync(new PasskeyUserEntity
        {
            Id = user.Id.ToString(),
            Name = user.Email ?? user.UserName ?? user.Id.ToString(),
            DisplayName = user.DisplayName,
        });
        return TypedResults.Ok(new PasskeyOptionsDto(json));
    }

    private static async Task<IResult> AddAsync(PasskeyCredentialRequest request, ClaimsPrincipal principal, UserManager<AppUser> users,
        SignInManager<AppUser> signIn, AuditLog audit, ILoggerFactory loggers)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await signIn.PerformPasskeyAttestationAsync(request.CredentialJson ?? string.Empty);
        if (!result.Succeeded || result.UserEntity.Id != user.Id.ToString())
        {
            LogRejected(loggers.CreateLogger(typeof(AccountEndpoints)), result.Failure?.Message ?? "anderes Konto");
            return ApiProblems.Of(AuthErrors.PasskeyInvalid);
        }

        result.Passkey.Name = string.IsNullOrWhiteSpace(request.Name) ? "Passkey" : request.Name.Trim()[..Math.Min(request.Name.Trim().Length, 100)];
        var added = await users.AddOrUpdatePasskeyAsync(user, result.Passkey);
        if (!added.Succeeded)
        {
            return ApiProblems.Of(AuthErrors.PasskeyInvalid);
        }

        await audit.WriteAsync(AuditActions.PasskeyAdded, user.Id, details: result.Passkey.Name);
        return TypedResults.Ok(new PasskeyDto(Base64Url(result.Passkey.CredentialId), result.Passkey.Name, result.Passkey.CreatedAt));
    }

    private static async Task<IResult> RemoveAsync(string id, ClaimsPrincipal principal, UserManager<AppUser> users, AuditLog audit)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        byte[] credentialId;
        try
        {
            credentialId = FromBase64Url(id);
        }
        catch (FormatException)
        {
            return ApiProblems.Of(AuthErrors.PasskeyInvalid, StatusCodes.Status404NotFound);
        }

        if (await users.GetPasskeyAsync(user, credentialId) is not { } passkey)
        {
            return ApiProblems.Of(AuthErrors.PasskeyInvalid, StatusCodes.Status404NotFound);
        }

        await users.RemovePasskeyAsync(user, credentialId);
        await audit.WriteAsync(AuditActions.PasskeyRemoved, user.Id, details: passkey.Name);
        return TypedResults.NoContent();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Passkey abgelehnt: {Reason}")]
    private static partial void LogRejected(ILogger logger, string reason);

    internal static string Base64Url(byte[] value) => Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] FromBase64Url(string value)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(base64.PadRight(base64.Length + ((4 - (base64.Length % 4)) % 4), '='));
    }
}
