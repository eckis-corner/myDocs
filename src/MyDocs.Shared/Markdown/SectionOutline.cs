namespace MyDocs.Shared.Markdown;

/// <summary>
/// Gliederung der Kapitel (191, übernommen aus cleverDocs): Nummern werden berechnet, nicht gespeichert, und
/// Verschieben oder Einrücken bewegt ein Kapitel immer samt seinen Unterkapiteln. Die Ebenen gehen bis 4.
/// </summary>
public static class SectionOutline
{
    public const int MaxLevel = 4;

    /// <summary>Nummern zu den Ebenen in Reihenfolge: 1, 1.1, 1.2, 2 …</summary>
    public static List<string> Numbers(IReadOnlyList<int> levels)
    {
        ArgumentNullException.ThrowIfNull(levels);
        var counter = new int[MaxLevel];
        var result = new List<string>(levels.Count);
        foreach (var raw in levels)
        {
            var level = Math.Clamp(raw, 1, MaxLevel);
            counter[level - 1]++;
            Array.Clear(counter, level, MaxLevel - level);
            result.Add(string.Join('.', counter.Take(level)));
        }

        return result;
    }

    /// <summary>Ende (exklusiv) des Blocks aus dem Kapitel und seinen Unterkapiteln.</summary>
    public static int BlockEnd(IReadOnlyList<int> levels, int index)
    {
        ArgumentNullException.ThrowIfNull(levels);
        var end = index + 1;
        while (end < levels.Count && levels[end] > levels[index])
        {
            end++;
        }

        return end;
    }

    /// <summary>Wohin der Block mit <paramref name="offset"/> −1/+1 wandert (Startindex danach), oder null.</summary>
    public static int? MoveTarget(IReadOnlyList<int> levels, int index, int offset)
    {
        ArgumentNullException.ThrowIfNull(levels);
        var level = levels[index];
        var end = BlockEnd(levels, index);
        var length = end - index;
        if (offset < 0)
        {
            var before = PreviousAtOrAbove(levels, index, level);
            if (before < 0)
            {
                return null;
            }

            if (levels[before] < level)
            {
                var previous = PreviousAtOrAbove(levels, before, levels[before]);
                if (previous < 0 || levels[previous] != levels[before])
                {
                    return null;
                }
            }

            return before;
        }

        if (end >= levels.Count)
        {
            return null;
        }

        if (levels[end] == level)
        {
            return BlockEnd(levels, end) - length;
        }

        return levels[end] == level - 1 ? end + 1 - length : null;
    }

    /// <summary>Lässt sich das Kapitel einrücken? Davor muss eines derselben Ebene stehen, und nichts darf tiefer als 4 rutschen.</summary>
    public static bool CanIndent(IReadOnlyList<int> levels, int index)
    {
        ArgumentNullException.ThrowIfNull(levels);
        var level = levels[index];
        var before = PreviousAtOrAbove(levels, index, level);
        return before >= 0 && levels[before] == level && levels.Skip(index).Take(BlockEnd(levels, index) - index).Max() < MaxLevel;
    }

    public static int PreviousAtOrAbove(IReadOnlyList<int> levels, int index, int level)
    {
        ArgumentNullException.ThrowIfNull(levels);
        for (var i = index - 1; i >= 0; i--)
        {
            if (levels[i] <= level)
            {
                return i;
            }
        }

        return -1;
    }
}
