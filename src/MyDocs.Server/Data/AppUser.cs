using Microsoft.AspNetCore.Identity;
using MyDocs.Shared.Auth;

namespace MyDocs.Server.Data;

/// <summary>Benutzer mit Login (4). Nur der Administrator legt Benutzer an; der erste entsteht im Einrichtungsassistenten.</summary>
public sealed class AppUser : IdentityUser<Guid>
{
    /// <summary>„Vorname Name“, abgeleitet aus <see cref="FirstName"/> und <see cref="LastName"/> (245); gesetzt über <see cref="SetName"/>.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Name (Nachname), Pflicht (245).</summary>
    public string LastName { get; set; } = string.Empty;

    public string? FirstName { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Letzter angenommener TOTP-Zeitschritt; jeder Code gilt nur einmal.</summary>
    public long LastTotpStep { get; set; }

    /// <summary>Sprache der Mails (de, en).</summary>
    public string Language { get; set; } = "de";

    /// <summary>Stunde der täglichen Zusammenfassung in Ortszeit; null = keine (47).</summary>
    public int? DigestHour { get; set; } = 7;

    /// <summary>Eigenes Thema bei ntfy; null = keine Push-Nachrichten.</summary>
    public string? NtfyTopic { get; set; }

    /// <summary>Tag der letzten Zusammenfassung (Ortszeit), damit sie einmal am Tag kommt.</summary>
    public DateOnly? LastDigestOn { get; set; }

    /// <summary>Weitere Absenderadressen für den Mail-Eingang (49), neben der Anmeldeadresse.</summary>
    public List<string> MailSenders { get; set; } = [];

    /// <summary>Mailtext immer als Dokument, auch wenn die Mail Anhänge hat.</summary>
    public bool MailBodyAlways { get; set; }

    /// <summary>Startseite zeigt die Veränderung der Vertragskosten zum Vorjahr (262).</summary>
    public bool ShowPriceTrend { get; set; }

    /// <summary>Vorgabe für Zeilen je Seite in Listen (296); 0 = alle.</summary>
    public int RowsPerPage { get; set; } = MyDocs.Shared.Auth.ListRows.Default;

    /// <summary>Zuletzt gewählte Zeilen je Liste als JSON, etwa <c>{"area-4":50}</c> (296); null = überall die Vorgabe.</summary>
    public string? ListRows { get; set; }

    /// <summary>Profilbild (232): verschlüsselt im BlobStore wie Dokumente; null = keins.</summary>
    public string? PictureHash { get; set; }

    /// <summary>Art des Profilbilds (image/png oder image/jpeg), am Inhalt erkannt.</summary>
    public string? PictureType { get; set; }

    /// <summary>Setzt Name und Vorname und leitet daraus den Anzeigenamen ab.</summary>
    public void SetName(string lastName, string? firstName)
    {
        LastName = lastName.Trim();
        FirstName = string.IsNullOrWhiteSpace(firstName) ? null : firstName.Trim();
        DisplayName = PersonNames.Compose(FirstName, LastName);
    }
}

public static class Roles
{
    public const string Admin = "admin";
}
