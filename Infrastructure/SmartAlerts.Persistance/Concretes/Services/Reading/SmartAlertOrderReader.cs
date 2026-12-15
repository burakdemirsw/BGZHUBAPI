using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Services;
using Microsoft.EntityFrameworkCore;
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
/// Bir kanalın siparişlerini kaldığı yerden okuyup özetini yazar. Müşteri bilgileri alınmaz; yalnız müşteri şirketin kara
/// listesindeyse o kaydın kimliği yazılır. Hata fırlatır; okuma durumunu çağıran yazar. Uzun okuma (ilk okuma, uzun kesintiden
/// sonrası) gün gün ilerler: yarıda kalırsa baştan başlamaz, çok sürerse kalanı sonraki tura bırakır.
/// </summary>
public sealed class SmartAlertOrderReader(
    IEnumerable<IWmsOrderSourceAdapter> adapters,
    ISmartAlertOrderRepository orderRepository,
    ISmartAlertRepository<SmartAlertBlacklistCustomer> blacklistRepository)
{
    /// <summary>Uzun okumada ilerlemenin kaydedildiği parça.</summary>
    private static readonly TimeSpan CatchUpStep = TimeSpan.FromDays(1);

    /// <summary>
    /// Uzun okumanın bir turdaki süresi. Dolunca kalan günler sonraki tura kalır: ürünler ve diğer şirketler büyük mağazanın
    /// ilk okumasını beklemez.
    /// </summary>
    private static readonly TimeSpan CatchUpBudget = TimeSpan.FromMinutes(10);

    private readonly Dictionary<string, IWmsOrderSourceAdapter> _adapters = adapters.ToDictionary(a => ExtensionCodeNormalizer.Normalize(a.ProviderCode));

    /// <param name="window">Okunacak aralık (UTC).</param>
    /// <param name="marketplaceCodes">
    /// Ayrıca izlenen diğer kanallar: sitenin sipariş listesine düşen pazaryeri siparişi, pazaryerinin kendisinden de
    /// okunduğu için atlanır (iki kez satış sayılmaz).
    /// </param>
    /// <param name="saveProgress">Uzun okumada siparişleri buraya kadar (UTC) eksiksiz yazılan anı kaydeder.</param>
    internal async Task<SmartAlertOrderReadResult> ReadAsync(
        SmartAlertChannel channel,
        SmartAlertReadWindow window,
        IReadOnlyCollection<string> marketplaceCodes,
        Func<DateTime, Task> saveProgress,
        CancellationToken cancellationToken)
    {
        var traits = SmartAlertChannels.Get(channel.ProviderCode);
        var adapter = _adapters[channel.ProviderCode];
        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var isCatchUp = window.IsCatchUp(traits);
        var step = isCatchUp && CatchUpStep < adapter.MaxWindow ? CatchUpStep : adapter.MaxWindow;
        var blacklist = new SmartAlertBlacklist(
            await blacklistRepository.GetWhere(c => c.CompanyId == channel.CompanyId, tracking: false).ToListAsync(cancellationToken));
        var elapsed = Stopwatch.StartNew();

        for (var chunkStart = window.Start; chunkStart < window.End; chunkStart = chunkStart.Add(step))
        {
            var chunkEnd = chunkStart.Add(step);
            if (chunkEnd > window.End)
                chunkEnd = window.End;

            var start = traits.QueryClock.FromUtc(chunkStart);
            var end = traits.QueryClock.FromUtc(chunkEnd);
            var cursor = WmsOrderSourceCursor.Start;
            WmsOrderSourcePage page;
            do
            {
                var current = cursor;
                page = await SmartAlertReadRetry.RunAsync(
                    () => adapter.FetchAsync(channel.CompanyId, start, end, current, cancellationToken), cancellationToken);

                var orders = page.Orders
                    .Where(o => !IsReadFromMarketplace(o, marketplaceCodes))
                    .Select(o => Map(channel, traits, blacklist, o))
                    .ToList();
                await orderRepository.SavePageAsync(channel.CompanyExtensionId, orders, cancellationToken);
                seenKeys.UnionWith(orders.Select(o => o.SourceOrderKey));
                cursor = page.Next;
            }
            while (page.HasMore);

            // Örtüşme payındaki günler ilerleme değildir.
            if (!isCatchUp || chunkEnd >= window.End || chunkEnd <= window.ReadUntil)
                continue;

            await saveProgress(chunkEnd);
            if (elapsed.Elapsed >= CatchUpBudget)
                return new SmartAlertOrderReadResult(seenKeys.Count, IsCompleted: false);
        }

        if (traits.ListsOnlyWaitingOrders)
            await orderRepository.MarkMissingAsShippedAsync(channel.CompanyExtensionId, seenKeys, cancellationToken);

        return new SmartAlertOrderReadResult(seenKeys.Count, IsCompleted: true);
    }

    private static bool IsReadFromMarketplace(WmsOrderImportRequest order, IReadOnlyCollection<string> marketplaceCodes)
    {
        var salesChannel = ExtensionCodeNormalizer.Normalize(order.SalesChannel);
        return salesChannel.Length > 0 && marketplaceCodes.Any(salesChannel.Contains);
    }

    private static SmartAlertOrder Map(SmartAlertChannel channel, SmartAlertChannelTraits traits, SmartAlertBlacklist blacklist, WmsOrderImportRequest order)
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
            // Müşterinin, teslimat ve fatura alıcısının telefonu; telefonu gizleyen pazaryerinde çoğu zaman eşleşmez.
            BlacklistCustomerId = blacklist.Match(
                [order.Customer?.Phone, order.ShippingAddress?.Phone, order.BillingAddress?.Phone],
                [order.Customer?.Email]),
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

/// <summary>Sipariş okumasının sonucu.</summary>
/// <param name="Count">Okunan sipariş.</param>
/// <param name="IsCompleted">Aralığın sonuna varıldı; değilse kalan günler sonraki turda okunur.</param>
internal sealed record SmartAlertOrderReadResult(int Count, bool IsCompleted);

/// <summary>Sipariş okumasının aralığı (UTC) ve bu okuma başarılı olursa siparişlerin eksiksiz bilindiği başlangıç.</summary>
/// <param name="ReadUntil">Önceki okumanın vardığı an; kanal baştan okunuyorsa null.</param>
internal sealed record SmartAlertReadWindow(DateTime Start, DateTime End, DateTime CoveredFrom, DateTime? ReadUntil)
{
    /// <summary>Siparişleri bu kadar geriden gelen kanal bugüne yetişmemiştir; okuması gün gün yapılır.</summary>
    private static readonly TimeSpan CatchUpLag = TimeSpan.FromDays(1);

    /// <summary>
    /// Kanalın geçmiş siparişleri hâlâ okunuyor mu (ilk okuma ya da uzun kesinti sonrası). Okunamayan ya da bağlantısı hazır olmayan
    /// kanal yetişiyor sayılmaz; yoksa onu bekleyen uyarılar hiç gelmezdi.
    /// </summary>
    internal static bool IsCatchingUp(SmartAlertChannel channel, SmartAlertSource source, DateTime now)
        => channel.IsReady && source is { LastOrderSuccessDate: { } readUntil, LastOrderError: null } && readUntil < now - CatchUpLag;

    /// <summary>
    /// Olağan turdan (örtüşme payı) uzun okuma. Yalnız kargolanmamış siparişi listeleyen kanal bölünmez: listeden düşen sipariş
    /// ancak bütün liste görülünce anlaşılır.
    /// </summary>
    internal bool IsCatchUp(SmartAlertChannelTraits traits)
        => !traits.ListsOnlyWaitingOrders && End - Start > traits.Overlap + CatchUpLag;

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
            return new SmartAlertReadWindow(earliest, now, earliest, ReadUntil: null);

        return new SmartAlertReadWindow(lastSuccess - traits.Overlap, now, coveredFrom, lastSuccess);
    }
}
