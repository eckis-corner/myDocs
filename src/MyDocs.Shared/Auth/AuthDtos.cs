namespace MyDocs.Shared.Auth;

/// <summary>Regeln für Passwörter, gleich im Browser und auf dem Server.</summary>
public static class PasswordRules
{
    public const int MinLength = 12;
}

/// <summary>Fehlercodes der Anmeldung und Einrichtung; Texte unter <c>AuthError_{Code}</c>.</summary>
public static class AuthErrors
{
    public const string Invalid = "auth-invalid";
    public const string Locked = "auth-locked";
    public const string Disabled = "auth-disabled";
    public const string CodeInvalid = "auth-code-invalid";
    public const string TwoFactorMissing = "auth-2fa-missing";
    public const string SetupDone = "setup-done";
    public const string SetupCodeInvalid = "setup-code-invalid";
    public const string PasswordWeak = "password-weak";
    public const string EmailInvalid = "email-invalid";
    public const string ActivationInvalid = "activation-invalid";
    public const string PasskeyInvalid = "passkey-invalid";
    public const string PictureInvalid = "picture-invalid";

    /// <summary>Beim Ändern des Passworts stimmt das aktuelle nicht (246).</summary>
    public const string PasswordWrong = "password-wrong";
}

/// <summary>Profilbild (232): PNG oder JPEG, höchstens 5 MB.</summary>
public static class ProfilePictureRules
{
    public const int MaxBytes = 5 * 1024 * 1024;
}

/// <summary>Antwort nach dem Hochladen: neue Kennung des Profilbilds.</summary>
public sealed record ProfilePictureDto(string? Picture);

public sealed record SetupStatusDto(bool Required);

/// <summary>Schritt 1 der Einrichtung: Einrichtungscode aus dem Protokoll, erstes Konto (wird Administrator).</summary>
public sealed record SetupStartRequest(string SetupCode, string Email, string LastName, string Password, string? FirstName = null);

/// <summary>Schlüssel für die Authenticator-App (Base32) und die otpauth-Adresse für den QR-Code.</summary>
public sealed record TotpSetupDto(string Secret, string OtpAuthUri);

/// <summary>Schritt 2: erster Code aus der Authenticator-App. Danach ist das Konto aktiv und angemeldet.</summary>
public sealed record SetupFinishRequest(string SetupCode, string Email, string Code);

/// <summary>Einmal-Codes für den Fall, dass das Gerät mit der Authenticator-App verloren geht.</summary>
public sealed record RecoveryCodesDto(IReadOnlyList<string> Codes);

public sealed record LoginRequest(string Email, string Password);

/// <param name="PasskeyAvailable">Das Konto hat einen Passkey; er ersetzt den Code der Authenticator-App.</param>
public sealed record LoginResultDto(bool TwoFactorRequired, bool PasskeyAvailable = false);

/// <summary>Antwort des Authenticators (navigator.credentials) als JSON.</summary>
public sealed record PasskeyCredentialRequest(string CredentialJson, string? Name = null);

/// <summary>Optionen für navigator.credentials.create bzw. get als JSON.</summary>
public sealed record PasskeyOptionsDto(string OptionsJson);

public sealed record PasskeyDto(string Id, string Name, DateTimeOffset CreatedAt)
{
    /// <summary>Letzte Anmeldung mit diesem Passkey (246); null = noch nie.</summary>
    public DateTimeOffset? LastUsedAt { get; init; }
}

/// <summary>Eigenes Passwort ändern (246): das aktuelle bestätigt, dass wirklich der Kontoinhaber vor dem Gerät sitzt.</summary>
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

/// <summary>Zweiter Faktor: Code der Authenticator-App oder ein Wiederherstellungscode.</summary>
public sealed record LoginTwoFactorRequest(string Code, bool IsRecoveryCode);

/// <summary>Das angemeldete Konto. <paramref name="Picture"/>: Kennung des Profilbilds (wechselt mit dem Bild), null = keins.</summary>
public sealed record MeDto(Guid Id, string Email, string DisplayName, bool IsAdmin, string Role, Guid? PersonId, int RecoveryCodesLeft, string? Picture = null)
{
    /// <summary>Name (Nachname) wie unter „Details“ (245).</summary>
    public string LastName { get; init; } = string.Empty;

    public string? FirstName { get; init; }

    /// <summary>Vorgabe für Zeilen je Seite (296); <see cref="Auth.ListRows.All"/> = alle.</summary>
    public int RowsPerPage { get; init; } = Auth.ListRows.Default;

    /// <summary>Zuletzt gewählte Zeilen je Liste (296).</summary>
    public IReadOnlyDictionary<string, int> ListRows { get; init; } = new Dictionary<string, int>();
}

/// <summary>Eigene Details ändern (245): Name ist Pflicht, Vorname nicht. Die E-Mail-Adresse ändert nur der Administrator.</summary>
public sealed record UpdateProfileRequest(string LastName, string? FirstName);

/// <summary>Name und Vorname eines Kontos (245); der Anzeigename ist „Vorname Name“.</summary>
public static class PersonNames
{
    public const int MaxLength = 100;

    public static string Compose(string? firstName, string? lastName) =>
        string.Join(' ', new[] { firstName, lastName }.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!.Trim()));

    /// <summary>Für Namen aus der Zeit vor Vorname und Name: alles vor dem letzten Wort ist der Vorname.</summary>
    public static (string? FirstName, string LastName) Split(string? displayName)
    {
        var parts = (displayName ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch
        {
            0 => (null, string.Empty),
            1 => (null, parts[0]),
            _ => (string.Join(' ', parts[..^1]), parts[^1]),
        };
    }

    /// <summary>Name fehlt oder einer der beiden ist zu lang.</summary>
    public static bool IsInvalid(string? lastName, string? firstName) =>
        string.IsNullOrWhiteSpace(lastName) || lastName.Trim().Length > MaxLength || (firstName?.Trim().Length ?? 0) > MaxLength;
}

/// <summary>Aktivierung eines neuen oder zurückgesetzten Kontos über den Link des Administrators.</summary>
public sealed record ActivationTokenRequest(string Token);

public sealed record ActivationInfoDto(string Email, string DisplayName);

public sealed record ActivationStartRequest(string Token, string Password);

public sealed record ActivationFinishRequest(string Token, string Code);
