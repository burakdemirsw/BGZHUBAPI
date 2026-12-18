using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Persistance.Concretes.Services.Website.GraphQl;
using Microsoft.Extensions.Caching.Memory;

namespace Extension.Persistance.Concretes.Services.Website;

/// <summary>
/// Sipariş listesinin fatura süzgeci (<see cref="IkasOrderQuery.InvoiceStatus"/>). ikas faturalı / faturasız siparişi süzemez:
/// dönem yalnız kimlik, durum ve fatura bilgisiyle taranır, süzgece uyan kimlikler kısa süre saklanır (Excel sayfa sayfa
/// okurken dönem yeniden taranmaz), istenen sayfanın siparişleri kimlikleriyle okunur.
/// </summary>
public partial class IkasService
{
    private const int InvoiceScanPageSize = 200;
    private static readonly TimeSpan InvoiceScanCacheDuration = TimeSpan.FromMinutes(5);

    private async Task<IkasOrderPage> GetOrdersByInvoiceStatusAsync(Guid companyId, IkasOrderQuery query, CancellationToken cancellationToken)
    {
        var orderIds = await GetInvoiceFilteredOrderIdsAsync(companyId, query, cancellationToken);
        var start = (query.Page - 1) * query.Limit;
        var slice = orderIds.Skip(start).Take(query.Limit).ToList();
        if (slice.Count == 0)
            return new IkasOrderPage([], false, query.Page, query.Limit, orderIds.Count);

        var response = await RunGraphQlQueryAsync<IkasOrderResponse>(
            companyId,
            IkasGraphQlQueries.BuildListOrderQuery(new IkasOrderQuery(OrderIds: slice, Page: 1, Limit: slice.Count)),
            cancellationToken: cancellationToken);

        // Kimlikle okunan sayfa ikas'ın sırasıyla gelir; taramadaki sıra (yeniden eskiye) korunur.
        var position = slice.Select((id, index) => (id, index)).ToDictionary(x => x.id, x => x.index, StringComparer.Ordinal);
        var orders = (response?.Data?.ListOrder?.Data ?? [])
            .Where(order => position.ContainsKey(order.Id))
            .OrderBy(order => position[order.Id])
            .ToList();

        return new IkasOrderPage(orders, start + slice.Count < orderIds.Count, query.Page, query.Limit, orderIds.Count);
    }

    private async Task<List<string>> GetInvoiceFilteredOrderIdsAsync(Guid companyId, IkasOrderQuery query, CancellationToken cancellationToken)
    {
        var cacheKey = InvoiceScanCacheKey(companyId, query);
        if (memoryCache.TryGetValue(cacheKey, out List<string>? cached) && cached is not null)
            return cached;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var orderIds = new List<string>();
        var scanQuery = query with { OrderIds = null, Limit = InvoiceScanPageSize };

        foreach (var part in ScanParts(scanQuery))
        {
            for (var page = 1; ; page++)
            {
                var response = await RunGraphQlQueryAsync<IkasOrderResponse>(
                    companyId,
                    IkasGraphQlQueries.BuildListOrderInvoiceScanQuery(part with { Page = page }),
                    cancellationToken: cancellationToken);
                var batch = response?.Data?.ListOrder;
                if (batch is null)
                    break;

                // Okuma sürerken gelen yeni sipariş sayfaları kaydırabilir; iki sayfada görünen sipariş bir kez alınır.
                foreach (var order in batch.Data)
                {
                    if (!string.IsNullOrEmpty(order.Id) && IkasOrderStates.Matches(order, query.InvoiceStatus) && seen.Add(order.Id))
                        orderIds.Add(order.Id);
                }

                if (!batch.HasNext || batch.Data.Count == 0)
                    break;
            }
        }

        memoryCache.Set(cacheKey, orderIds, InvoiceScanCacheDuration);
        return orderIds;
    }

    /// <summary>
    /// Tarihli dönem satış özeti gibi parça parça okunur (uzun aralığın derin sayfaları büyük mağazada zaman aşımına düşer);
    /// liste yeniden eskiye sıralı olduğundan parçalar da sondan başa okunur.
    /// </summary>
    private static IEnumerable<IkasOrderQuery> ScanParts(IkasOrderQuery query)
    {
        if (query.StartDate is not { } start || query.EndDate is not { } end)
            return [query];

        return IkasOrderRange.Split(start, end).Reverse()
            .Select(part => query with { StartDate = part.Start, EndDate = part.End });
    }

    /// <summary>
    /// Sayfa ve kimlik dışındaki bütün süzgeçler anahtardadır. Tarihsiz listede aralığın sonu "şimdi"dir ve her istekte değişir:
    /// Excel'in art arda okuduğu sayfalar aynı taramayı kullansın diye tarihler dakikaya yuvarlanır.
    /// </summary>
    private static string InvoiceScanCacheKey(Guid companyId, IkasOrderQuery query)
    {
        var keyQuery = query with
        {
            Page = 1,
            Limit = 0,
            OrderIds = null,
            StartDate = TruncateToMinute(query.StartDate),
            EndDate = TruncateToMinute(query.EndDate)
        };
        return $"ikas-invoice-scan:{companyId:N}:{JsonSerializer.Serialize(keyQuery)}";
    }

    private static DateTime? TruncateToMinute(DateTime? value)
        => value is { } date ? new DateTime(date.Ticks - date.Ticks % TimeSpan.TicksPerMinute, date.Kind) : null;
}
