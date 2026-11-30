namespace MyDocs.Server.Data;

/// <summary>
/// Letzte Anmeldung mit einem Passkey (246), wie „Zuletzt verwendet“ in myLife. Identity selbst merkt sich das nicht;
/// der Eintrag entsteht bei der ersten Anmeldung mit dem Passkey und verschwindet mit ihm.
/// </summary>
public sealed class PasskeyUse
{
    public Guid UserId { get; set; }

    public byte[] CredentialId { get; set; } = [];

    public DateTimeOffset LastUsedAt { get; set; }
}
