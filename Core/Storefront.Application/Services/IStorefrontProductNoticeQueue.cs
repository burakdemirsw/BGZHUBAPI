using Storefront.Application.DTOs.Catalog;

namespace Storefront.Application.Services;

/// <summary>
/// Sitenin ürün bildirimlerinin bellekteki sırası. Bildirimi alan istek beklemez; ürünler kısa bir gecikmeyle yenilenir.
/// Sıra kalıcı değildir: API kapanınca kaybolan bildirimi gece yapılan tam tarama tamamlar.
/// </summary>
public interface IStorefrontProductNoticeQueue
{
    void Enqueue(StorefrontProductNotice notice);
}
