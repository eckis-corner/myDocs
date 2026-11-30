namespace MyDocs.Shared.Household;

/// <summary>Rolle im Haushalt (32): Mitglieder lesen und schreiben, Gäste lesen nur. Admin ist ein Zusatzrecht und immer Mitglied.</summary>
public static class HouseholdRoles
{
    public const string Member = "member";
    public const string Guest = "guest";
    public const string Admin = "admin";

    public static IReadOnlyList<string> All { get; } = [Member, Guest];
}

/// <summary>Person des Haushalts (77), mit oder ohne Login.</summary>
public sealed record PersonDto(Guid Id, string DisplayName, DateOnly? BirthDate, Guid? UserId, string? Note)
{
    /// <summary>Anschrift, mehrzeilig (202): Absender in Briefen.</summary>
    public string? Address { get; init; }

    /// <summary>Name (Nachname) des Kontos, nur bei Personen mit Konto (245).</summary>
    public string? LastName { get; init; }

    /// <summary>Vorname des Kontos, nur bei Personen mit Konto.</summary>
    public string? FirstName { get; init; }
}

/// <summary>
/// Person anlegen oder ändern. Ohne Konto zählt <paramref name="DisplayName"/>; mit Konto zählen <see cref="LastName"/> und
/// <see cref="FirstName"/>, und das Konto wird mit umbenannt.
/// </summary>
public sealed record PersonRequest(string DisplayName, DateOnly? BirthDate, string? Note)
{
    public string? Address { get; init; }

    public string? LastName { get; init; }

    public string? FirstName { get; init; }
}

/// <summary>Fehlercodes rund um Personen und Benutzer; Texte unter <c>HouseholdError_{Code}</c>.</summary>
public static class HouseholdErrors
{
    public const string NameRequired = "name-required";
    public const string PersonHasUser = "person-has-user";
    public const string NotFound = "not-found";
    public const string EmailTaken = "email-taken";
    public const string EmailInvalid = "email-invalid";
    public const string RoleInvalid = "role-invalid";
    public const string LastAdmin = "last-admin";
    public const string NotSelf = "not-self";
}
