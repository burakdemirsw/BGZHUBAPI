using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.ProductPair;

/// <inheritdoc />
public class TicimaxStorefrontOrderHistoryReader(ITicimaxService ticimaxService) : IStorefrontOrderHistoryReader
{
    /// <summary>Ürün satırlarıyla okuma yavaştır; büyük sayfa zaman aşımına düşebilir.</summary>
    private const int PageSize = 50;

    /// <summary>WebSiparis.Durum: İptal, Silinmiş, Teslim Öncesi İptal.</summary>
    private static readonly int[] CancelledStatuses = [8, 10, 14];

    /// <inheritdoc />
    public string ProviderCode => StorefrontCodes.SourceProviders.Ticimax;

    /// <inheritdoc />
    public async Task<IReadOnlyList<IReadOnlyList<string>>> GetOrderedProductsAsync(
        Guid companyId, DateTime since, int maxOrders, CancellationToken cancellationToken = default)
    {
        // Ticimax tarihleri Türkiye saatidir.
        var startDate = StorefrontWorkingHours.ToTurkeyTime(since);
        var orders = new Dictionary<int, IReadOnlyList<string>>();
        for (var page = 1; orders.Count < maxOrders; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var batch = await ticimaxService.SearchOrdersAsync(
                companyId, new TicimaxOrderSearchQuery(StartDate: startDate, IncludeItems: true, Page: page, PageSize: PageSize), cancellationToken);

            // Okurken gelen yeni sipariş sayfaları kaydırır; aynı sipariş iki kez sayılmaz.
            var added = 0;
            foreach (var order in batch)
            {
                if (orders.ContainsKey(order.ID))
                    continue;

                added++;
                orders[order.ID] = CancelledStatuses.Contains(order.Durum)
                    ? []
                    : (order.Urunler ?? [])
                        .Where(line => line.UrunKartiID > 0)
                        .Select(line => line.UrunKartiID.ToString(CultureInfo.InvariantCulture))
                        .Distinct(StringComparer.Ordinal)
                        .ToList();
            }

            if (batch.Count < PageSize || added == 0)
                break;
        }

        return orders.Values.Where(products => products.Count > 0).Take(maxOrders).ToList();
    }
}
