using MyCommon.Catalog;

namespace MyDocs.Shared.Objects;

/// <summary>Ein Preis aus der Preisliste eines Vertrags (262).</summary>
public sealed record PriceEntry(DateOnly From, decimal Amount);

/// <summary>Eine bisherige Abbuchung; geschätzt, wenn sie vor dem ältesten bekannten Preis liegt.</summary>
public sealed record PastDebit(DateOnly Date, decimal Amount, bool Estimated);

/// <summary>
/// Preisverlauf eines Vertrags (262). Das Katalogfeld „Kosten“ ist immer der heute gültige Preis; ohne Preisliste ist er der
/// einzige bekannte.
/// </summary>
public static class ContractPrices
{
    public const string CostField = "cost";

    /// <summary>Höchstens so viele Preise je Vertrag.</summary>
    public const int MaxEntries = 200;

    /// <summary>Preis an einem Tag; der älteste gilt rückwirkend.</summary>
    public static decimal? At(ObjectData data, DateOnly date)
    {
        ArgumentNullException.ThrowIfNull(data);
        var entry = data.Prices.Where(p => p.From <= date).MaxBy(p => p.From) ?? data.Prices.MinBy(p => p.From);
        return entry?.Amount ?? (FieldValues.TryNumber(data.Get(CostField), out var cost) ? cost : null);
    }

    /// <summary>Trägt einen Preis ab einem Tag ein. Der bisherige bleibt als eigener Eintrag stehen, bekannt seit <paramref name="knownSince"/>.</summary>
    public static void Add(ObjectData data, DateOnly from, decimal amount, DateOnly knownSince)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.Prices.Count == 0 && from != knownSince && FieldValues.TryNumber(data.Get(CostField), out var price))
        {
            // Ein neuer Preis löst den bisherigen ab, ein nachgetragener früherer steht davor.
            data.Prices.Add(new PriceEntry(knownSince, price));
        }

        data.Prices = [.. data.Prices.Where(p => p.From != from).Append(new PriceEntry(from, amount)).OrderBy(p => p.From)];
    }

    /// <summary>Neuer Preis ab einem Tag statt des bisherigen. Was seitdem bis heute in der Liste stand, ist damit überholt; angekündigte Preise bleiben.</summary>
    public static void Change(ObjectData data, DateOnly from, decimal amount, decimal old, DateOnly createdOn, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(data);
        var before = data.Prices.Where(p => p.From > from && p.From <= today).ToList();
        data.Prices = [.. data.Prices.Except(before)];
        if (!data.Prices.Any(p => p.From < from))
        {
            data.Prices.Insert(0, new PriceEntry(createdOn < from ? createdOn : from.AddDays(-1), old));
        }

        Add(data, from, amount, createdOn);
    }

    /// <summary>
    /// Gleicht „Kosten“ und Preisliste beim Speichern ab: Wurde nur der Betrag geändert, ist das eine Korrektur des
    /// heutigen Preises; sonst gilt die Liste.
    /// </summary>
    public static void Align(ObjectData data, string? previousCost, IReadOnlyList<PriceEntry> previous, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(data);
        data.Prices = [.. data.Prices.OrderBy(p => p.From)];
        if (data.Prices.Count == 0)
        {
            return;
        }

        if (data.Get(CostField) != (previousCost ?? string.Empty) && data.Prices.SequenceEqual(previous))
        {
            if (!FieldValues.TryNumber(data.Get(CostField), out var corrected))
            {
                data.Prices = [];
                return;
            }

            var current = data.Prices.FindLastIndex(p => p.From <= today);
            current = Math.Max(current, 0);
            data.Prices[current] = data.Prices[current] with { Amount = corrected };
        }

        data.Set(CostField, FieldValues.FromNumber(At(data, today)));
    }

    /// <summary>Alle Abbuchungen seit Beginn bis heute oder zum Ende des Vertrags.</summary>
    public static IReadOnlyList<PastDebit> Past(ObjectData data, DateOnly createdOn, DateOnly? end, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(data);
        var known = data.Prices.Count > 0 ? data.Prices.Min(p => p.From) : createdOn;
        return [.. ContractTerms.Debits(data, DateOnly.MinValue, end < today ? end.Value : today)
            .Select(date => (date, price: At(data, date)))
            .Where(d => d.price is not null)
            .Select(d => new PastDebit(d.date, d.price!.Value, d.date < known))];
    }
}
