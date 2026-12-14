using System;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Website;

/// <summary>
/// AI Sohbet'in İkas'tan tek sorguda okuyabileceği sipariş aralığı. Uzun aralık büyük mağazada zaman aşımına düşer, sayfaları da
/// mağazanın istek sınırını (<see cref="RateLimit.IkasStoreTraffic"/>) diğer işlerin elinden alır.
/// </summary>
internal static class IkasOrderRange
{
    public const int MaxDays = 31;

    public static readonly TimeSpan MaxLength = TimeSpan.FromDays(MaxDays);

    /// <summary>
    /// Tarihsiz listeye son <see cref="MaxDays"/> günü yazar, uzun aralığı reddeder. Belirli sipariş ya da müşteri aranıyorsa
    /// aralık gerekmez.
    /// </summary>
    public static IkasOrderQuery Apply(IkasOrderQuery query, DateTime now)
    {
        if (!string.IsNullOrWhiteSpace(query.OrderNumber) || !string.IsNullOrWhiteSpace(query.OrderId) || !string.IsNullOrWhiteSpace(query.CustomerEmail))
            return query;

        var end = query.EndDate ?? now;
        if (query.StartDate is not { } start)
            return query with { StartDate = end - MaxLength, EndDate = end };

        return new DateTimeOffset(end) - new DateTimeOffset(start) > MaxLength
            ? throw AppErrors.IkasOrderRangeTooLong(MaxDays)
            : query;
    }
}
