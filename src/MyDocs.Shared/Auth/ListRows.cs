namespace MyDocs.Shared.Auth;

/// <summary>Zeilen je Seite in Listen (296): Vorgabe am Konto und je Liste der zuletzt gewählte Wert.</summary>
public static class ListRows
{
    /// <summary>„Alle“: keine Seiten.</summary>
    public const int All = 0;

    /// <summary>Vorgabe für neue Konten.</summary>
    public const int Default = 25;

    public const int MaxKeyLength = 40;

    /// <summary>So viele Listen merkt sich ein Konto höchstens; myDocs hat weit weniger.</summary>
    public const int MaxLists = 100;

    /// <summary>Was zur Wahl steht, „Alle“ zuletzt.</summary>
    public static IReadOnlyList<int> Choices { get; } = [10, 25, 50, 100, All];

    /// <summary>Kurzname einer Liste wie <c>area-4</c>: Kleinbuchstaben, Ziffern und Bindestriche.</summary>
    public static bool IsKey(string? key) =>
        key is { Length: > 0 and <= MaxKeyLength } && key.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');
}

/// <summary>Neuer Wert, einer aus <see cref="ListRows.Choices"/>.</summary>
public sealed record ListRowsRequest(int Rows);
