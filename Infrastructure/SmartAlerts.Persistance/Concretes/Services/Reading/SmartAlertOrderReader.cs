using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Services;
using Extension.Application.Services.Marketplace;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Domain.Constants;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Persistance.Concretes.Services.Common;
using SmartAlerts.Persistance.Context.Configurations;
using Wms.Application.DTOs.OrderImport;
using Wms.Application.Services;

namespace SmartAlerts.Persistance.Concretes.Services.Reading;

/// <summary>
/// Bir kanalın siparişlerini kaldığı yerden okuyup özetini yazar. Müşteri bilgileri alınmaz. Hata fırlatır; okuma durumunu
/// çağıran yazar.
/// </summary>
public sealed class SmartAlertOrderReader(
    IEnumerable<IWmsOrderSourceAdapter> adapters,
    ISmartAlertOrderRepository orderRepository,
    ITicimaxService ticimaxService)
{
    /// <summary>Boş sonuç doğrulanırken sayılan en fazla sipariş; amaç saymak değil, servisin cevap verdiğini görmektir.</summary>
    private const int ProbeOrderLimit = 100;

    private readonly Dictionary<string, IWmsOrderSourceAdapter> _adapters = adapters.ToDictionary(a => ExtensionCodeNormalizer.Normalize(a.ProviderCode));

    /// <param name="window">Okunacak aralık (UTC).</param>
    /// <param name="marketplaceCodes">
    /// Ayrıca izlenen diğer kanallar: sitenin sipariş listesine düşen pazaryeri siparişi, pazaryerinin kendisinden de
    /// okunduğu için atlanır (iki kez satış sayılmaz).
    /// </param>
    internal async Task<int> ReadAsync(
        SmartAlertChannel channel, SmartAlertReadWindow window, IReadOnlyCollection<string> marketplaceCodes, CancellationToken cancellationToken)
    {
        var traits = SmartAlertChannels.Get(channel.ProviderCode);
        var adapter = _adapters[channel.ProviderCode];
        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var chunkStart = window.Start; chunkStart < window.End; chunkStart = chunkStart.Add(adapter.MaxWindow))
        {
            var chunkEnd = chunkStart.Add(adapter.MaxWindow);
            if (chunkEnd > window.End)
                chunkEnd = window.End;

            var start = traits.QueryClock.FromUtc(chunkStart);
            var end = traits.QueryClock.FromUtc(chunkEnd);
            var cursor = WmsOrderSourceCursor.Start;
            WmsOrderSourcePage page;
            do
            {
                cancellationToken.ThrowIfCancellationRequested();
                page = await adapter.FetchAsync(channel.CompanyId, start, end, cursor, cancellationToken);
                if (page.Orders.Count == 0 && traits.HidesReadErrors)
                    await ticimaxService.CountOrdersAsync(channel.CompanyId, start, end, ProbeOrderLimit, cancellationToken);

                var orders = page.Orders
                    .Where(o => !IsReadFromMarketplace(o, marketplaceCodes))
                    .Select(o => Map(channel, traits, o))
                    .ToList();
                await orderRepository.SavePageAsync(channel.CompanyExtensionId, orders, cancellationToken);
                seenKeys.UnionWith(orders.Select(o => o.SourceOrderKey));
                cursor = page.Next;
            }
            while (page.HasMore);
        }

        if (traits.ListsOnlyWaitingOrders)
            await orderRepository.MarkMissingAsShippedAsync(channel.CompanyExtensionId, seenKeys, cancellationToken);

        return seenKeys.Count;
    }

    private static bool IsReadFromMarketplace(WmsOrderImportRequest order, IReadOnlyCollection<string> marketplaceCodes)
    {
        var salesChannel = ExtensionCodeNormalizer.Normalize(order.SalesChannel);
        return salesChannel.Length > 0 && marketplaceCodes.Any(salesChannel.Contains);
    }

    private static SmartAlertOrder Map(SmartAlertChannel channel, SmartAlertChannelTraits traits, WmsOrderImportRequest order)
    {
        var now = DateTime.UtcNow;
        var orderDate = traits.OrderClock.ToUtc(order.OrderDate);
        return new SmartAlertOrder
        {
            Id = Guid.NewGuid(),
            CompanyId = channel.CompanyId,
            CompanyExtensionId = channel.CompanyExtensionId,
            SourceOrderKey = SmartAlertText.Clean(order.SourceOrderKey, SmartAlertColumnLengths.OrderKey) ?? string.Empty,
            OrderNumber = SmartAlertText.Clean(order.DocumentNumber, SmartAlertColumnLengths.OrderKey) ?? string.Empty,
            // Kanalın saati ileriyse sipariş gelecekte görünmesin.
            OrderDate = orderDate > now ? now : orderDate,
            StatusCode = SmartAlertOrderStatusMap.Map(traits, order.SourceStatus),
            ShipByDate = traits.ShipByClock is { } clock && order.AgreedDeliveryDate is { } shipBy ? clock.ToUtc(shipBy) : null,
            CreatedDate = now,
            UpdatedDate = now,
            Lines = order.Lines.Where(l => !l.IsServiceLine).Select(l => MapLine(channel.CompanyId, l, now)).ToList()
        };
    }

    private static SmartAlertOrderLine MapLine(Guid companyId, WmsImportLine line, DateTime now) => new()
    {
        Id = Guid.NewGuid(),
        CompanyId = companyId,
        ExternalProductId = SmartAlertText.Clean(line.ExternalProductId, SmartAlertColumnLengths.ExternalId),
        Barcode = SmartAlertText.Clean(line.Barcode, SmartAlertColumnLengths.ProductCode),
        StockCode = SmartAlertText.Clean(line.StockCode, SmartAlertColumnLengths.ProductCode),
        ProductName = SmartAlertText.Clean(line.ProductName, SmartAlertColumnLengths.ProductName),
        Quantity = line.Quantity,
        CancelledQuantity = Math.Clamp(line.CancelledQuantity, 0, line.Quantity),
        CreatedDate = now,
        UpdatedDate = now
    };
}

/// <summary>Sipariş okumasının aralığı (UTC) ve bu okuma başarılı olursa siparişlerin eksiksiz bilindiği başlangıç.</summary>
internal sealed record SmartAlertReadWindow(DateTime Start, DateTime End, DateTime CoveredFrom)
{
    /// <summary>
    /// Kaldığı yerden, örtüşme payıyla geriden başlar. Hiç okunmamış ya da arası çok açılmış kanal baştan okunur; eski
    /// siparişlerin arasında boşluk kalacağından eksiksiz bilinen başlangıç da yenilenir.
    /// </summary>
    internal static SmartAlertReadWindow For(SmartAlertSource source, SmartAlertChannelTraits traits, int lookbackDays, DateTime now)
    {
        var history = TimeSpan.FromDays(lookbackDays);
        if (traits.MaxHistory is { } max && max < history)
            history = max;

        var earliest = now - history;
        if (source is not { LastOrderSuccessDate: { } lastSuccess, OrdersCoveredFrom: { } coveredFrom } || lastSuccess < earliest)
            return new SmartAlertReadWindow(earliest, now, earliest);

        return new SmartAlertReadWindow(lastSuccess - traits.Overlap, now, coveredFrom);
    }
}
