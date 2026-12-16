using System;
using System.Collections.Generic;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Website;

/// <summary>
/// AI Sohbet'in İkas'tan okuduğu sipariş aralığı. Aralığın uzunluğuna sınır yoktur (kullanıcı kararı 2026-12-16): uzun dönemin
/// istekleri mağazanın istek sınırında (<see cref="RateLimit.IkasStoreTraffic"/>) sırasını bekler, kullanıcı bekletilir.
/// </summary>
internal static class IkasOrderRange
{
    /// <summary>Tarih verilmeyen listenin dönemi (son N gün).</summary>
    public const int DefaultDays = 7;

    private static readonly TimeSpan DefaultLength = TimeSpan.FromDays(DefaultDays);

    /// <summary>Dönemin bütün siparişlerini okuyan işin parça uzunluğu; uzun aralığın derin sayfaları büyük mağazada zaman aşımına düşer.</summary>
    private static readonly TimeSpan PartLength = TimeSpan.FromDays(31);

    /// <summary>
    /// Tarihsiz listeye son <see cref="DefaultDays"/> günü yazar. Belirli sipariş ya da müşteri aranıyorsa aralık gerekmez.
    /// </summary>
    public static IkasOrderQuery Apply(IkasOrderQuery query, DateTime now)
    {
        if (!string.IsNullOrWhiteSpace(query.OrderNumber) || !string.IsNullOrWhiteSpace(query.OrderId) || !string.IsNullOrWhiteSpace(query.CustomerEmail))
            return query;
        if (query.StartDate is not null)
            return query;

        var end = query.EndDate ?? now;
        return query with { StartDate = end - DefaultLength, EndDate = end };
    }

    /// <summary>Dönemi sırayla okunacak, kesişmeyen parçalara böler; İkas'ın tarih süzgeci iki ucu da kapsar.</summary>
    public static IEnumerable<(DateTime Start, DateTime End)> Split(DateTime start, DateTime end)
    {
        for (var partStart = start; partStart <= end; partStart += PartLength)
        {
            var partEnd = partStart + PartLength - TimeSpan.FromMilliseconds(1);
            yield return (partStart, partEnd < end ? partEnd : end);
        }
    }
}
