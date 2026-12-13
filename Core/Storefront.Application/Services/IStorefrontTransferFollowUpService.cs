using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Order;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>Sohbetten havale / EFT ile verilen siparişin ödeme takibi.</summary>
public interface IStorefrontTransferFollowUpService
{
    /// <summary>
    /// Siteye iletilen havaleli siparişi takibe alır (widget ayarı açıksa). Hata fırlatmaz: takip açılamasa da sipariş geçerlidir.
    /// </summary>
    Task StartAsync(StorefrontWidget widget, StorefrontOrder order);

    /// <summary>
    /// Sitenin bildirimi geldi: ilgili takipler hemen kontrol edilmek üzere öne alınır. Bildirimdeki ödeme bilgisine güvenilmez,
    /// sipariş siteden okunur. Öne alınan takip sayısını döner.
    /// </summary>
    Task<int> RequestCheckAsync(StorefrontTransferNotice notice, CancellationToken cancellationToken = default);

    /// <summary>Süresi dolan takipleri kapatır ve kontrol zamanı gelenleri döner.</summary>
    Task<IReadOnlyList<Guid>> GetDueAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Siparişi siteden okur: ödeme onaylandıysa "ödemeniz alındı" yazar, geciktiyse (<paramref name="canRemind"/>: hatırlatma
    /// saatleri içinde) bir kez hatırlatır, sipariş iptal edildiyse takibi kapatır. Ziyaretçiye mesaj yazıldıysa true.
    /// </summary>
    Task<bool> CheckAsync(Guid followUpId, bool canRemind, CancellationToken cancellationToken = default);
}
