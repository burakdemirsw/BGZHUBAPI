using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using OrderSms.Application.DTOs;
using OrderSms.Application.Services;
using OrderSms.Domain.Constants;

namespace OrderSms.Persistance.Concretes.Sources;

/// <summary>
/// Shopify siparişini (<see cref="ShopifySiteOrder"/>, <see cref="IShopifyOrderService"/>) SMS modeline çevirir. Durum
/// <see cref="ShopifyOrderSmsStatus"/>'tadır. Sipariş numarası müşterinin gördüğü numaradır ("#" işaretsiz: 1001); bildirim de aynı
/// numarayla gelir. Shopify durumun değiştiği anı yazmaz (<see cref="OrderSmsSourceOrder.StatusChangedDate"/> boş); elle tarama son
/// değişme tarihi aralıkta olan siparişleri okur.
/// <para>
/// Sipariş kaynağı Shopify'ın <c>sourceName</c>'idir. Mağazanın kendi kaynakları sabit adla yazılır (<see cref="OwnSourceNames"/>):
/// SMS'leri dbo.OrderSmsProviderChannels'taki varsayılanla açık / kapalı başlasın. Başka kaynaklar (pazaryeri ve satış kanalı
/// uygulamaları) Shopify'ın yazdığı adla gelir, ilk görüldüklerinde SMS'leri kapalıdır.
/// </para>
/// </summary>
public sealed class ShopifyOrderSmsSource(IShopifyOrderService orderService) : IOrderSmsOrderSource
{
    /// <summary>
    /// Mağazanın kendi kaynakları (Shopify sourceName → SMS'teki kaynak adı); anahtarları dbo.OrderSmsProviderChannels'ta
    /// (Migrations/OrderSms/2026-12-21/AddShopifyOrderSmsSource.sql).
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> OwnSourceNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["web"] = "Web Sitesi",
        ["shopify_draft_order"] = "Shopify Paneli (elle sipariş)",
        ["iphone"] = "Shopify Mobil (elle sipariş)",
        ["android"] = "Shopify Mobil (elle sipariş)",
        ["pos"] = "Mağaza Satışı (POS)",
    };

    /// <summary>Shopify sipariş sayfası (satırsız okunur, sayfa başına maliyet düşük).</summary>
    private const int PageSize = 25;

    /// <inheritdoc />
    public string ProviderCode => OrderSmsCodes.SourceProviders.Shopify;

    /// <inheritdoc />
    public async Task<IReadOnlyList<OrderSmsSourceOrder>> GetChangedOrdersAsync(
        Guid companyId,
        DateTime startUtc,
        DateTime endUtc,
        int maxOrders,
        CancellationToken cancellationToken = default)
    {
        var result = new List<OrderSmsSourceOrder>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string? after = null;
        while (result.Count < maxOrders)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var page = await orderService.ListUpdatedOrdersAsync(companyId, startUtc, endUtc, after, PageSize, cancellationToken);
            foreach (var order in page.Orders)
            {
                var mapped = Map(order);
                if (mapped is null || !seen.Add(mapped.OrderNumber))
                    continue;

                result.Add(mapped);
                if (result.Count >= maxOrders)
                    break;
            }

            if (!page.HasNextPage || string.IsNullOrEmpty(page.EndCursor))
                break;
            after = page.EndCursor;
        }

        return result;
    }

    /// <inheritdoc />
    /// <remarks>Shopify'da sipariş numarasıyla aranır; <paramref name="externalOrderId"/> kullanılmaz (numara mağazada tektir).</remarks>
    public async Task<OrderSmsSourceOrder?> GetOrderAsync(
        Guid companyId,
        string orderNumber,
        string? externalOrderId = null,
        CancellationToken cancellationToken = default)
    {
        var order = await orderService.FindOrderAsync(companyId, orderNumber, cancellationToken);
        return order is null ? null : Map(order);
    }

    private static OrderSmsSourceOrder? Map(ShopifySiteOrder order)
    {
        var orderNumber = Trim(order.Number);
        if (orderNumber is null)
            return null;

        // Durumu SMS'i ilgilendirmeyen sipariş (stoğa geri alındı) kodu tabloda olmayan durumla döner: SMS gitmez.
        var statusCode = ShopifyOrderSmsStatus.Resolve(order) ?? ShopifyOrderStatusKeys.Resolve(order);

        // Birden çok gönderi varsa en son takip numarası alan gönderi (kısmi gönderimde son giden kargo).
        var package = order.Packages.LastOrDefault(p => Trim(p.TrackingNumber) is not null) ?? order.Packages.LastOrDefault();
        var cargoName = Trim(package?.TrackingCompany);

        return new OrderSmsSourceOrder(
            orderNumber,
            Trim(order.Id),
            order.Date?.UtcDateTime,
            statusCode,
            null,
            null,
            ChannelName(order.Source),
            // SMS teslimat alıcısının telefonuna gider (yoksa siparişin telefonu); selamlama da alıcının adıyla yapılır.
            Trim(order.Address?.Name),
            Trim(order.Phone),
            order.Total > 0 ? Math.Round(order.Total, 2, MidpointRounding.AwayFromZero) : null,
            Trim(order.CurrencyCode),
            // Shopify'da kargo firmasının kimliği yoktur: kargo eşlemesi firmanın adıyla yapılır.
            cargoName,
            cargoName,
            Trim(package?.TrackingNumber),
            Trim(package?.TrackingUrl));
    }

    private static string? ChannelName(string? source)
    {
        var trimmed = Trim(source);
        return trimmed is not null && OwnSourceNames.TryGetValue(trimmed, out var name) ? name : trimmed;
    }

    private static string? Trim(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
