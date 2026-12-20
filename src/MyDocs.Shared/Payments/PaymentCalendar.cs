using MyCommon.Catalog;
using MyDocs.Shared.Objects;

namespace MyDocs.Shared.Payments;

/// <summary>Regelmäßige Zahlung eines Eintrags nach dem Katalog (<see cref="ObjectTypeDefinition.Payment"/>), wie in myLife (142).</summary>
public sealed record Payment(decimal Amount, string? Frequency, Guid? AccountId)
{
    /// <summary>
    /// Die Zahlung oder null: ohne Zahlung im Typ, ohne Betrag, wenn die Bedingung nicht passt (Kredit, der mir geschuldet
    /// wird), im Entwurf, wenn er ruht und wenn der Eintrag nicht mehr läuft (beendet, abgelaufen, ersetzt, abgegeben, archiviert).
    /// </summary>
    public static Payment? Of(string typeKey, IReadOnlyDictionary<string, string> fields, string? state)
    {
        ArgumentNullException.ThrowIfNull(fields);
        if (MyDocsCatalog.Lookup(typeKey)?.Payment is not { } definition
            || state is LifecycleStates.Draft or LifecycleStates.Expired or LifecycleStates.Paused || (state is not null && LifecycleStates.Inactive.Contains(state)))
        {
            return null;
        }

        string Get(string key) => fields.GetValueOrDefault(key, string.Empty);
        if ((definition.When is { } condition && !condition.Values.Contains(Get(condition.FieldKey)))
            || !FieldValues.TryNumber(Get(definition.AmountField), out var amount) || amount <= 0)
        {
            return null;
        }

        var frequency = definition.FixedFrequency ?? (definition.FrequencyField is { } field ? Get(field) : null);
        var account = definition.AccountField is { } accountField && Guid.TryParse(Get(accountField), out var id) ? id : (Guid?)null;
        return new Payment(amount, string.IsNullOrEmpty(frequency) ? null : frequency, account);
    }
}

/// <summary>Was in der Monatsübersicht (261) und im Kalender (263) steht.</summary>
public enum PaymentEventKind
{
    Debit,
    CancelBy,
    End,
}

/// <param name="Date">Tag, oder der Monatserste, wenn nur der Monat bekannt ist; null ohne Termin.</param>
public sealed record PaymentEvent(PaymentEventKind Kind, ObjectSummaryDto Item, DateOnly? Date, bool ExactDay = false, decimal Amount = 0);

/// <summary>Termine der laufenden Einträge: Abbuchungen, letzte Kündigungstage und feststehende Enden.</summary>
public static class PaymentCalendar
{
    public const int Months = 12;

    /// <summary>Alles vom Ersten des laufenden Monats an für <see cref="Months"/> Monate; Zahlungen ohne Termin stehen ohne Datum dabei.</summary>
    public static IReadOnlyList<PaymentEvent> Events(IEnumerable<ObjectSummaryDto> items, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(items);
        var from = new DateOnly(today.Year, today.Month, 1);
        var to = from.AddMonths(Months).AddDays(-1);
        return [.. items.SelectMany(item => Events(item, from, to, today))];
    }

    /// <summary>Summe der Abbuchungen in den nächsten 30 Tagen; ist nur der Monat bekannt, zählt der nächste Monat.</summary>
    public static decimal Next30Days(IEnumerable<PaymentEvent> events, DateOnly today) => events
        .Where(e => e.Kind == PaymentEventKind.Debit && (e.ExactDay
            ? e.Date >= today && e.Date < today.AddDays(30)
            : e.Date == new DateOnly(today.Year, today.Month, 1).AddMonths(1)))
        .Sum(e => e.Amount);

    private static IEnumerable<PaymentEvent> Events(ObjectSummaryDto item, DateOnly from, DateOnly to, DateOnly today)
    {
        if (item.LifecycleState is { } state && (state == LifecycleStates.Draft || LifecycleStates.Inactive.Contains(state)))
        {
            yield break;
        }

        var contract = item.TypeKey == ContractTerms.TypeKey;
        var data = new ObjectData { Fields = item.Fields, ExpiresOn = item.ExpiresOn, Prices = item.Prices };
        var end = contract ? ContractTerms.FixedEnd(data, item.LifecycleState, item.LifecycleDate)
            : item.LifecycleState == LifecycleStates.Cancelled ? item.LifecycleDate : null;
        if (end >= today && end <= to)
        {
            yield return new PaymentEvent(PaymentEventKind.End, item, end, true);
        }

        if (contract && ContractTerms.Of(item, today).CancelBy is { } cancelBy && cancelBy <= to)
        {
            yield return new PaymentEvent(PaymentEventKind.CancelBy, item, cancelBy, true);
        }

        if (Payment.Of(item.TypeKey, item.Fields, item.LifecycleState) is not { } payment)
        {
            yield break;
        }

        var last = end < to ? end.Value : to;
        var first = contract ? Date(data, "debitFrom") ?? Date(data, "startDate")
            : item.TypeKey == "insurance" ? ReviewRules.NextDueDate(data.Get("mainDueDate"), today)?.AddYears(-2) ?? Date(data, "startDate")
            : null;
        if (first is { } anchor && payment.Frequency is { } frequency)
        {
            foreach (var date in ContractTerms.Dates(anchor, frequency, from, last))
            {
                // Beiträge zur Hauptfälligkeit gehen nicht zwingend an diesem Tag ab: Dort zählt nur der Monat.
                yield return contract
                    ? new PaymentEvent(PaymentEventKind.Debit, item, date, true, ContractPrices.At(data, date) ?? payment.Amount)
                    : new PaymentEvent(PaymentEventKind.Debit, item, new DateOnly(date.Year, date.Month, 1), false, payment.Amount);
            }
        }
        else if (Periods.TimesPerYear(payment.Frequency) is >= 12 and { } times)
        {
            for (var month = from; month <= last; month = month.AddMonths(1))
            {
                yield return new PaymentEvent(PaymentEventKind.Debit, item, month, false, Math.Round(payment.Amount * times / 12, 2));
            }
        }
        else if (payment.Frequency != "once")
        {
            yield return new PaymentEvent(PaymentEventKind.Debit, item, null, false, payment.Amount);
        }
    }

    private static DateOnly? Date(ObjectData data, string field) => FieldValues.TryDate(data.Get(field), out var date) ? date : null;
}
