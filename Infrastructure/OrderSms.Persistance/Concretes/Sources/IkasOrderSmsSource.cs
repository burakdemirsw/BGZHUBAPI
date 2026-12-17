using System;
using System.Collections.Concurrent;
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
/// ikas siparişini (<see cref="IkasOrder"/>, Admin API <c>listOrder</c>) SMS modeline çevirir. Durum <see cref="IkasOrderSmsStatus"/>'tadır.
/// ikas siparişleri yalnız sipariş tarihine göre süzer: elle tarama aralıkta verilen siparişleri okur, eski siparişin yeni durumu
/// sitenin bildirimiyle (webhook) gelir. ikas durumun değiştiği anı yazmaz (<see cref="OrderSmsSourceOrder.StatusChangedDate"/> boş).
/// <para>
/// Sipariş kaynağı ikas'ın satış kanalıdır. Kanal adını mağaza kendisi verdiği için mağazanın kendi kanalları türüne göre sabit adla
/// yazılır (<see cref="OwnChannelNames"/>: web sitesi, ikas paneli …): SMS'leri dbo.OrderSmsProviderChannels'taki varsayılanla açık
/// / kapalı başlasın. Pazaryeri kanalları adıyla gelir (Trendyol …), SMS'leri kapalıdır.
/// </para>
/// </summary>
public sealed class IkasOrderSmsSource(IIkasService ikasService) : IOrderSmsOrderSource
{
    /// <summary>
    /// Mağazanın kendi satış kanallarının (ikas kanal türü → SMS'teki kaynak adı) sabit adları; anahtarları dbo.OrderSmsProviderChannels'ta
    /// (Migrations/OrderSms/2026-12-16/AddIkasOrderSmsSource.sql).
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> OwnChannelNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [IkasSalesChannel.StorefrontType] = "Web Sitesi",
        ["B2B_STOREFRONT"] = "B2B Sitesi",
        ["ADMIN"] = "ikas Paneli (elle sipariş)",
        ["POS"] = "Mağaza Satışı (POS)",
    };

    /// <summary>ikas sipariş sayfası.</summary>
    private const int PageSize = 50;

    /// <summary>Satış kanalları sık değişmez; her sipariş okumasında ikas'a sorulmaz (istek sınırı mağaza başınadır).</summary>
    private static readonly TimeSpan ChannelCacheDuration = TimeSpan.FromMinutes(30);

    private static readonly ConcurrentDictionary<Guid, OwnChannels> OwnChannelCache = new();

    /// <inheritdoc />
    public string ProviderCode => OrderSmsCodes.SourceProviders.Ikas;

    /// <inheritdoc />
    public async Task<IReadOnlyList<OrderSmsSourceOrder>> GetChangedOrdersAsync(
        Guid companyId,
        DateTime startUtc,
        DateTime endUtc,
        int maxOrders,
        CancellationToken cancellationToken = default)
    {
        var ownChannels = await GetOwnChannelNamesAsync(companyId, cancellationToken);
        var start = DateTime.SpecifyKind(startUtc, DateTimeKind.Utc);
        var end = DateTime.SpecifyKind(endUtc, DateTimeKind.Utc);

        var result = new List<OrderSmsSourceOrder>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var page = 1; result.Count < maxOrders; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var orders = await ikasService.GetOrdersAsync(
                companyId, new IkasOrderQuery(StartDate: start, EndDate: end, Page: page, Limit: PageSize), cancellationToken);
            foreach (var order in orders.Orders)
            {
                var mapped = Map(order, ownChannels);
                if (mapped is null || !seen.Add(mapped.OrderNumber))
                    continue;

                result.Add(mapped);
                if (result.Count >= maxOrders)
                    break;
            }

            if (!orders.HasNext || orders.Orders.Count == 0)
                break;
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<OrderSmsSourceOrder?> GetOrderAsync(
        Guid companyId,
        string orderNumber,
        string? externalOrderId = null,
        CancellationToken cancellationToken = default)
    {
        IkasOrder? order = null;
        if (Guid.TryParse(externalOrderId, out _))
        {
            var byId = (await ikasService.GetOrdersAsync(companyId, new IkasOrderQuery(OrderId: externalOrderId!.Trim(), Limit: 1), cancellationToken))
                .Orders.FirstOrDefault();

            // Kimlik başka bir siparişinse (bildirimdeki id sipariş kimliği değilse) numarayla aranır.
            if (byId is not null && string.Equals(Trim(byId.OrderNumber), orderNumber.Trim(), StringComparison.OrdinalIgnoreCase))
                order = byId;
        }

        order ??= (await ikasService.GetOrderByOrderNumberAsync(companyId, orderNumber, cancellationToken)).FirstOrDefault();
        return order is null ? null : Map(order, await GetOwnChannelNamesAsync(companyId, cancellationToken));
    }

    private static OrderSmsSourceOrder? Map(IkasOrder order, IReadOnlyDictionary<string, string> ownChannels)
    {
        var orderNumber = Trim(order.OrderNumber);
        if (orderNumber is null)
            return null;

        // Henüz verilmemiş (taslak) siparişin SMS durumu yoktur; kodu tabloda olmadığı için SMS gitmez.
        var statusCode = IkasOrderSmsStatus.Resolve(order.Status.ToString(), order.OrderPackageStatus, order.OrderPaymentStatus?.ToString())
                         ?? order.Status.ToString();

        // SMS teslimat alıcısının telefonuna gider; selamlama da alıcının adıyla yapılır.
        var delivery = order.ShippingAddress;
        var phone = Trim(delivery?.Phone) ?? Trim(order.BillingAddress?.Phone) ?? Trim(order.Customer?.Phone);
        var customerName = FullName(delivery?.FirstName, delivery?.LastName)
                           ?? Trim(order.Customer?.FullName)
                           ?? FullName(order.Customer?.FirstName, order.Customer?.LastName)
                           ?? FullName(order.BillingAddress?.FirstName, order.BillingAddress?.LastName);

        // Birden çok paket varsa en son takip numarası alan paket (kısmi gönderimde son giden kargo).
        var tracking = order.OrderPackages.LastOrDefault(p => Trim(p.TrackingInfo?.TrackingNumber) is not null)?.TrackingInfo
                       ?? order.OrderPackages.LastOrDefault(p => p.TrackingInfo is not null)?.TrackingInfo;

        var channel = order.SalesChannel;
        var channelName = channel is not null && ownChannels.TryGetValue(channel.Id, out var ownName) ? ownName : Trim(channel?.Name);

        return new OrderSmsSourceOrder(
            orderNumber,
            Trim(order.Id),
            FromUnixMilliseconds(order.OrderedAt > 0 ? order.OrderedAt : order.CreatedAt),
            statusCode,
            null,
            null,
            channelName,
            customerName,
            phone,
            order.TotalFinalPrice is { } total && total > 0 ? Math.Round(total, 2, MidpointRounding.AwayFromZero) : null,
            Trim(order.CurrencyCode),
            Trim(tracking?.CargoCompanyId),
            Trim(tracking?.CargoCompany),
            Trim(tracking?.TrackingNumber),
            Trim(tracking?.TrackingLink));
    }

    /// <summary>
    /// Mağazanın kendi satış kanalları (kanal kimliği → SMS'teki sabit ad); ikas okunamazsa hata fırlatılır (bildirim yeniden denenir).
    /// </summary>
    private async Task<IReadOnlyDictionary<string, string>> GetOwnChannelNamesAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        if (OwnChannelCache.TryGetValue(companyId, out var cached) && cached.ExpiresAt > now)
            return cached.NamesById;

        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var channel in await ikasService.GetSalesChannelsAsync(companyId, cancellationToken))
        {
            if (channel.Type is not null && OwnChannelNames.TryGetValue(channel.Type, out var name))
                names[channel.Id] = name;
        }

        OwnChannelCache[companyId] = new OwnChannels(now + ChannelCacheDuration, names);
        return names;
    }

    private static DateTime? FromUnixMilliseconds(long value)
        => value > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(value).UtcDateTime : null;

    private static string? FullName(string? firstName, string? lastName)
        => Trim($"{firstName} {lastName}");

    private static string? Trim(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed record OwnChannels(DateTime ExpiresAt, IReadOnlyDictionary<string, string> NamesById);
}
