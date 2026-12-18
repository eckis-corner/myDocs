namespace MyDocs.Shared.Tutorial;

/// <summary>
/// Was im Tutorial (275) von Hand gesetzt wurde: ein Schritt <c>kapitel:schritt</c> oder ein ganzes Kapitel <c>kapitel</c>.
/// <see cref="Open"/> nimmt einen Haken heraus; die Automatik zählt danach nur, was später geschieht.
/// </summary>
public static class TutorialMarks
{
    public const string Done = "done";
    public const string Skipped = "skipped";
    public const string Open = "open";

    /// <summary>Schlüssel für „Von vorn beginnen“: Vor diesem Zeitpunkt zählt nichts aus dem Protokoll.</summary>
    public const string ResetKey = "reset";

    public const int MaxKeyLength = 100;

    public static bool IsState(string? state) => state is Done or Skipped or Open;

    /// <summary>Kleinbuchstaben, Ziffern und Bindestriche, höchstens ein Doppelpunkt zwischen Kapitel und Schritt.</summary>
    public static bool IsKey(string? key) =>
        key is { Length: > 0 and <= MaxKeyLength } && key != ResetKey && key.Count(c => c == ':') <= 1 && !key.StartsWith(':') && !key.EndsWith(':')
        && key.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or ':');
}

/// <summary>Eine Marke im Tutorial.</summary>
public sealed record TutorialMarkDto(string Key, string State, DateTimeOffset At);

/// <summary>Neuer Zustand eines Schritts oder Kapitels: <see cref="TutorialMarks.Done"/>, <see cref="TutorialMarks.Skipped"/> oder <see cref="TutorialMarks.Open"/>.</summary>
public sealed record TutorialMarkRequest(string State);

/// <summary>
/// Fortschritt im Tutorial: die Marken und, woran die Automatik Handlungen erkennt, je Aktion des Protokolls der letzte
/// Zeitpunkt, an dem die Person sie ausgeführt hat. Neu angelegte Einträge zählen zusätzlich je Art als
/// <c>object-created:art</c>.
/// </summary>
public sealed record TutorialProgressDto(IReadOnlyList<TutorialMarkDto> Marks, IReadOnlyDictionary<string, DateTimeOffset> Facts);
