using MyCommon.Catalog;
using MyDocs.Server.Data;
using MyDocs.Shared.Payments;

namespace MyDocs.Server.Infrastructure.Objects;

/// <summary>Regelmäßige Zahlung eines Eintrags, siehe <see cref="Payment"/>.</summary>
internal static class Payments
{
    public static Payment? Of(DocObject item) => item.IsDeleted ? null : Payment.Of(item.TypeKey, item.Fields, item.LifecycleState);

    /// <summary>Monatlicher Betrag; null bei „einmalig“ und ohne Rhythmus.</summary>
    public static decimal? Monthly(DocObject item) =>
        Of(item) is { } payment && Periods.TimesPerYear(payment.Frequency) is { } times ? payment.Amount * times / 12 : null;
}
