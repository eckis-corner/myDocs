namespace MyDocs.Shared.Search;

public static class SearchKinds
{
    public const string Entry = "object";
    public const string Document = "document";
}

/// <summary>Treffer der Suche: ein Objekt oder ein Dokument; bei Dokumenten das Objekt, über das man es öffnet.</summary>
public sealed record SearchHitDto(string Kind, Guid Id, string Title, string? TypeKey, Guid? ObjectId, string? ObjectTitle, string? Snippet)
{
    /// <summary>Bei Dokumenten die Dokumentnummer (234) wie <c>D-000123</c>.</summary>
    public string? Number { get; init; }
}

/// <summary>Suchbegriff und Filter (180): Dokumentart, Bereich, Steuerjahr, Steuerkategorie. Mit Filter darf der Begriff fehlen.</summary>
public sealed record SearchFilter(string? Query, string? Kind = null, int? Area = null, int? TaxYear = null, string? TaxCategory = null)
{
    public bool HasFilter => Kind is not null || Area is not null || TaxYear is not null || TaxCategory is not null;
}
