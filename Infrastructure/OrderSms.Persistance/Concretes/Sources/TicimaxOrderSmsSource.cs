using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using OrderSms.Application.DTOs;
using OrderSms.Application.Services;
using OrderSms.Domain.Constants;
using OrderSms.Persistance.Concretes.Services.Common;
using TicimaxOrderService;

namespace OrderSms.Persistance.Concretes.Sources;

/// <summary>
/// Ticimax siparişini (<see cref="WebSiparis"/>) SMS modeline çevirir. Durumu değişen siparişler Ticimax'in durum tarihi
/// filtresiyle (DurumTarihiBas / DurumTarihiSon) okunur; Ticimax saatleri Türkiye saatidir.
/// </summary>
public sealed class TicimaxOrderSmsSource(ITicimaxService ticimaxService) : IOrderSmsOrderSource
{
    /// <summary>Ticimax sipariş sayfasının üst sınırı.</summary>
    private const int PageSize = 100;

    /// <summary>
    /// Filtre Ticimax tarafında uygulanmazsa (eski site sürümü) eski siparişlere SMS gitmesin diye durum tarihi ayrıca
    /// kontrol edilir; saat farkları için pencereye bu kadar dakika pay bırakılır.
    /// </summary>
    private const int WindowToleranceMinutes = 5;

    /// <inheritdoc />
    public string ProviderCode => OrderSmsCodes.SourceProviders.Ticimax;

    /// <inheritdoc />
    public async Task<IReadOnlyList<OrderSmsSourceOrder>> GetChangedOrdersAsync(
        Guid companyId,
        DateTime startUtc,
        DateTime endUtc,
        int maxOrders,
        CancellationToken cancellationToken = default)
    {
        var start = OrderSmsTime.UtcToTurkey(startUtc);
        var end = OrderSmsTime.UtcToTurkey(endUtc);
        var lowerBound = start.AddMinutes(-WindowToleranceMinutes);
        var upperBound = end.AddMinutes(WindowToleranceMinutes);

        var result = new List<OrderSmsSourceOrder>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var page = 1; result.Count < maxOrders; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var orders = await ticimaxService.GetOrdersByStatusDateAsync(
                companyId, new TicimaxOrderStatusDateQuery(start, end, page, PageSize), cancellationToken);

            foreach (var order in orders)
            {
                var changed = GetStatusChangedDate(order);
                if (changed < lowerBound || changed > upperBound)
                    continue;

                var mapped = Map(order);
                if (mapped is null || !seen.Add(mapped.OrderNumber))
                    continue;

                result.Add(mapped);
                if (result.Count >= maxOrders)
                    break;
            }

            if (orders.Count < PageSize)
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
        if (int.TryParse(externalOrderId, NumberStyles.None, CultureInfo.InvariantCulture, out var orderId) && orderId > 0)
        {
            var byId = await ticimaxService.FindOrderAsync(companyId, new TicimaxOrderQuery(OrderId: orderId), cancellationToken);

            // Kimlik başka bir siparişinse (bildirimdeki ID alanı sipariş kimliği değilse) numarayla aranır.
            if (byId is not null && string.Equals(Trim(byId.SiparisNo), orderNumber.Trim(), StringComparison.OrdinalIgnoreCase))
                return Map(byId);
        }

        var order = await ticimaxService.FindOrderAsync(companyId, new TicimaxOrderQuery(OrderNumber: orderNumber), cancellationToken);
        return order is null ? null : Map(order);
    }

    private static OrderSmsSourceOrder? Map(WebSiparis order)
    {
        var orderNumber = Trim(order.SiparisNo);
        if (orderNumber is null)
            return null;

        var delivery = order.TeslimatAdresi;

        // SMS teslimat alıcısının telefonuna gider; selamlama da alıcının adıyla yapılır.
        var phone = Trim(delivery?.AliciTelefon) ?? Trim(order.FaturaAdresi?.AliciTelefon);
        var customerName = Trim(delivery?.AliciAdi)
                           ?? Trim(order.AdiSoyadi)
                           ?? Trim($"{order.UyeAdi} {order.UyeSoyadi}");

        return new OrderSmsSourceOrder(
            orderNumber,
            order.ID > 0 ? order.ID.ToString(CultureInfo.InvariantCulture) : null,
            ToUtc(order.SiparisTarihi),
            order.Durum.ToString(CultureInfo.InvariantCulture),
            Trim(order.SiparisDurumu),
            ToUtc(GetStatusChangedDate(order)),
            Trim(order.SiparisKaynagi),
            customerName,
            phone,
            GetGrandTotal(order),
            Trim(order.ParaBirimi),
            order.KargoFirmaID > 0 ? order.KargoFirmaID.ToString(CultureInfo.InvariantCulture) : null,
            Trim(order.KargoFirmaTanim),
            Trim(order.KargoTakipNo),
            Trim(order.KargoTakipLink));
    }

    /// <summary>Durum değişim anı (Türkiye saati); Ticimax yazmadıysa siparişin son düzenlenme anı.</summary>
    private static DateTime GetStatusChangedDate(WebSiparis order)
        => order.DurumGuncellemeTarihi ?? order.DuzenlemeTarihi;

    /// <summary>
    /// Ödenecek genel toplam: Ticimax'in genel toplamı (KDV, kargo, kapıda ödeme bedeli dahil); yazılmamışsa ürün + KDV +
    /// kargo (sipariş takip uyarlayıcısıyla aynı kural).
    /// </summary>
    private static decimal? GetGrandTotal(WebSiparis order)
    {
        var total = order.SiparisToplamTutari > 0
            ? order.SiparisToplamTutari
            : order.ToplamTutar + order.ToplamKdv + order.KargoTutari;
        return total > 0 ? Math.Round((decimal)total, 2, MidpointRounding.AwayFromZero) : null;
    }

    private static DateTime? ToUtc(DateTime turkeyLocal)
        => turkeyLocal == default ? null : OrderSmsTime.TurkeyToUtc(turkeyLocal);

    private static string? Trim(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
