using MyCommon.Catalog;

namespace MyDocs.Shared.Objects;

/// <summary>
/// Termine eines Vertrags oder Abos (261), berechnet aus Beginn, Rhythmus, Mindestlaufzeit, „Danach“ und Kündigungsfrist.
/// <paramref name="CancelBy"/> ist der letzte Tag zum Kündigen, <paramref name="EndsOn"/> das Ende, das sich damit ergibt
/// (bei gekündigten und von selbst endenden Verträgen das feste Ende).
/// </summary>
/// <param name="Assumed">„Danach“ oder Kündigungsfrist fehlen und sind vorsichtig angenommen.</param>
public sealed record ContractTerms(DateOnly? NextDebit, DateOnly? CancelBy, DateOnly? EndsOn, bool Anytime = false, bool Assumed = false)
{
    public const string TypeKey = "contract";
    public const string EndsByItself = "ends";
    public const string Unlimited = "unlimited";

    /// <summary>Auswahl „An Kündigung erinnern“ in Wochen vorher; null heißt nicht erinnern.</summary>
    public static IReadOnlyList<int> ReminderWeeks { get; } = [1, 2, 4, 8];

    private static readonly ContractTerms None = new(null, null, null);
    private static readonly Period OneMonth = new(1, 0);

    public static ContractTerms Of(ObjectSummaryDto item, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(item);
        return Of(new ObjectData { Fields = item.Fields, ExpiresOn = item.ExpiresOn }, item.LifecycleState, item.LifecycleDate, today);
    }

    public static ContractTerms Of(ObjectData data, string? state, DateOnly? stateDate, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (state == LifecycleStates.Draft || (state is not null && LifecycleStates.Inactive.Contains(state)))
        {
            return None;
        }

        var end = FixedEnd(data, state, stateDate);
        // Ein ruhender Vertrag bucht nicht ab, lässt sich aber weiter kündigen (309).
        var next = state == LifecycleStates.Paused ? null : Debits(data, today, end ?? DateOnly.MaxValue).Select(d => (DateOnly?)d).FirstOrDefault();
        return end is not null || state == LifecycleStates.Cancelled || data.Get("renewal") == EndsByItself
            ? new ContractTerms(next, null, end)
            : Cancellation(data, today) with { NextDebit = next };
    }

    /// <summary>Das Ende, das schon feststeht: gekündigt zum … oder Mindestlaufzeit eines von selbst endenden Vertrags.</summary>
    public static DateOnly? FixedEnd(ObjectData data, string? state, DateOnly? stateDate)
    {
        ArgumentNullException.ThrowIfNull(data);
        return state is LifecycleStates.Cancelled or LifecycleStates.Ended ? stateDate : data.Get("renewal") == EndsByItself ? data.ExpiresOn : null;
    }

    /// <summary>Letzter Tag, an dem abgebucht wurde oder wird: das feste Ende oder der Tag, seit dem der Vertrag ruht.</summary>
    public static DateOnly? LastDebit(ObjectData data, string? state, DateOnly? stateDate)
    {
        var end = FixedEnd(data, state, stateDate);
        return state == LifecycleStates.Paused && stateDate is { } since && !(end < since) ? since : end;
    }

    /// <summary>Abbuchungen von <paramref name="from"/> bis <paramref name="to"/>, gezählt ab „Abbuchung ab“ oder dem Beginn; leer ohne beides.</summary>
    public static IEnumerable<DateOnly> Debits(ObjectData data, DateOnly from, DateOnly to)
    {
        ArgumentNullException.ThrowIfNull(data);
        return (Date(data, "debitFrom") ?? Date(data, "startDate")) is { } first ? Dates(first, data.Get("frequency"), from, to) : [];
    }

    /// <summary>Termine eines Rhythmus; immer vom ersten Termin aus gezählt, damit der 31. nicht zum 28. wird.</summary>
    public static IEnumerable<DateOnly> Dates(DateOnly first, string frequency, DateOnly from, DateOnly to)
    {
        var step = Periods.OfFrequency(frequency);
        if (step is null && frequency != "once")
        {
            yield break;
        }

        for (var i = 0; ; i++)
        {
            var date = i == 0 ? first : step!.Value.AddTo(first, i);
            if (date > to)
            {
                yield break;
            }

            if (date >= from)
            {
                yield return date;
            }

            if (step is null || date > DateOnly.MaxValue.AddYears(-3))
            {
                yield break;
            }
        }
    }

    private static ContractTerms Cancellation(ObjectData data, DateOnly today)
    {
        var renewal = data.Get("renewal");
        var notice = Periods.Of(data.Get(Periods.NoticeField));
        if (renewal == Unlimited)
        {
            var period = notice ?? OneMonth;
            return data.ExpiresOn is { } minimum && period.SubtractFrom(minimum) is var last && last >= today
                ? new ContractTerms(null, last, minimum, Assumed: notice is null)
                : new ContractTerms(null, null, period.AddTo(today), Anytime: true, Assumed: notice is null);
        }

        var step = Periods.Of(renewal) ?? Periods.OfFrequency(data.Get("frequency"));
        // Erster Tag nach dem laufenden Zeitraum: nach der Mindestlaufzeit, sonst eine Verlängerung nach dem Beginn.
        var boundary = data.ExpiresOn?.AddDays(1) ?? (step is { } s && Date(data, "startDate") is { } start ? s.AddTo(start) : null);
        if (boundary is not { } firstBoundary)
        {
            return None;
        }

        for (var i = 0; i == 0 || step is not null; i++)
        {
            var lastDay = (i == 0 ? firstBoundary : step!.Value.AddTo(firstBoundary, i)).AddDays(-1);
            var bound = (i == 0 && data.ExpiresOn is not null) || step is { Months: >= 3 };
            var deadline = (notice ?? (bound ? OneMonth : Period.None)).SubtractFrom(lastDay);
            if (deadline >= today)
            {
                return new ContractTerms(null, deadline, lastDay, Assumed: notice is null || (renewal.Length == 0 && step is not null));
            }
        }

        return None;
    }

    private static DateOnly? Date(ObjectData data, string field) => FieldValues.TryDate(data.Get(field), out var date) ? date : null;
}
