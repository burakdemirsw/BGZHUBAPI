using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Attribution;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Sohbetten gelen satış: sohbet eden ziyaretçinin 30 gün içinde sitede verdiği sipariş (dbo.StorefrontAttributedOrders).
/// Widget'ın bildirdiği sipariş kesindir. Sitenin bildirdiği yeni sipariş sıraya yazılır; sohbete <see cref="IStorefrontOrderMatchService"/> bağlar.
/// </summary>
public interface IStorefrontAttributionService
{
    /// <summary>Widget'ın bildirdiği siparişi sohbete bağlar; sohbet 30 günden eskiyse ya da sipariş sohbette verildiyse atlar.</summary>
    Task RecordSiteOrderAsync(StorefrontWidget widget, StorefrontSiteOrderRequest request, CancellationToken cancellationToken = default);

    /// <summary>Sitenin sipariş bildirimi: bağlı siparişin tutarını / durumunu günceller, yeni siparişi karşılaştırılmak üzere sıraya yazar.</summary>
    Task<StorefrontOrderNoticeResult> ApplyOrderNoticeAsync(StorefrontOrderNotice notice, CancellationToken cancellationToken = default);
}
