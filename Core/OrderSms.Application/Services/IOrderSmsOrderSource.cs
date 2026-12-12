using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OrderSms.Application.DTOs;

namespace OrderSms.Application.Services;

/// <summary>
/// E-ticaret sitesi katmanı: siparişleri siteden okur ve sağlayıcıdan bağımsız <see cref="OrderSmsSourceOrder"/>'a
/// çevirir. Yeni site eklemek: bu arayüzü uygulayan sınıf + DI kaydı + dbo.OrderSmsProviderStatuses'a durum satırları;
/// gönderim akışı değişmez.
/// </summary>
public interface IOrderSmsOrderSource
{
    /// <summary>dbo.ExtensionDefinitions.Code (küçük harf), ör. ticimax.</summary>
    string ProviderCode { get; }

    /// <summary>
    /// Durumu verilen aralıkta (UTC) değişen siparişler; en fazla <paramref name="maxOrders"/> sipariş. Site hatası
    /// fırlatılır (boş liste "sipariş yok" demektir, tarama penceresi ilerler).
    /// </summary>
    Task<IReadOnlyList<OrderSmsSourceOrder>> GetChangedOrdersAsync(
        Guid companyId,
        DateTime startUtc,
        DateTime endUtc,
        int maxOrders,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Siparişi okur; sitede yoksa null. Site hatası fırlatılır. Sitedeki sipariş kimliği
    /// (<paramref name="externalOrderId"/>) biliniyorsa önce onunla, bulunamazsa numarasıyla aranır.
    /// </summary>
    Task<OrderSmsSourceOrder?> GetOrderAsync(
        Guid companyId,
        string orderNumber,
        string? externalOrderId = null,
        CancellationToken cancellationToken = default);
}
