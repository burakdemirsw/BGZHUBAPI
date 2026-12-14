using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Order;

namespace Storefront.Application.Services;

/// <summary>
/// E-Ticaret AI Asistanı'nın telefon bildirimleri. Hata dışarı taşınmaz (yalnız loglanır); sohbet, sipariş ve senkron
/// akışını kesmez.
/// </summary>
public interface IStorefrontPushNotifier
{
    /// <summary>Asistan üzerinden verilen sipariş sitede oluştu.</summary>
    Task NotifyOrderSentAsync(StorefrontOrderPush order, CancellationToken cancellationToken = default);

    /// <summary>Sipariş siteye gönderildi ama sonucu alınamadı; müşteriye mağazanın döneceği söylendi.</summary>
    Task NotifyOrderUncertainAsync(StorefrontOrderPush order, CancellationToken cancellationToken = default);

    /// <summary>Sipariş oluşturulamadı (site kabul etmedi ya da üye / adres yazılamadı).</summary>
    Task NotifyOrderFailedAsync(StorefrontOrderPush order, CancellationToken cancellationToken = default);

    /// <summary>Kartla ödeme alındı ama sipariş sitede oluşturulamadı ya da aynı sipariş ikinci kez ödendi; mağaza ilgilenmeli.</summary>
    Task NotifyPaidOrderProblemAsync(StorefrontOrderPush order, CancellationToken cancellationToken = default);

    /// <summary>Müşteri siparişini sohbetten iptal etti ya da iptal talebi gönderdi.</summary>
    Task NotifyOrderCancelledAsync(StorefrontOrderCancelPush cancel, CancellationToken cancellationToken = default);

    /// <summary>Asistanın çözemediği konuyu müşteri yetkiliye bildirmek istedi (ya da beklerken yeniden istedi).</summary>
    Task NotifyOperatorRequestedAsync(StorefrontOperatorRequestPush request, CancellationToken cancellationToken = default);

    /// <summary>Ürün listesi siteden okunamadı. Çağıran yalnız durum ilk kez başarısıza döndüğünde çağırır.</summary>
    Task NotifyCatalogSyncFailedAsync(Guid companyId, Guid companyExtensionId, string? errorMessage, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ziyaretçi sitedeki sohbete mesaj yazdı. Şirket "Yalnız cevabımı bekleyen sohbetlerde gönder"i seçtiyse yalnız
    /// temsilcinin devraldığı sohbette gider.
    /// </summary>
    Task NotifyMessageReceivedAsync(StorefrontMessagePush message, CancellationToken cancellationToken = default);
}
