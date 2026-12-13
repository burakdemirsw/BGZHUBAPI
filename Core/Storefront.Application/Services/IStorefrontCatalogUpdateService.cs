using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;

namespace Storefront.Application.Services;

/// <summary>Ürün dizininin sitenin ürün bildirimiyle (webhook) güncellenmesi; tam tarama <see cref="IStorefrontCatalogService"/>'tedir.</summary>
public interface IStorefrontCatalogUpdateService
{
    /// <summary>
    /// Ürünü siteden okuyup dizine yazar, yeni görsellerini resimle arama sırasına alır. Sitede bulunmayan ürün pasife alınır.
    /// Site okunamazsa istisna fırlatır.
    /// </summary>
    /// <returns>
    /// Ürün ne sitede ne dizinde (aktif) bulunduysa <c>IsDone</c> false: yeni eklenen ürünün bildirimi, ürün siteden okunabilir
    /// olmadan gelmiş olabilir; çağıran biraz sonra yeniden dener.
    /// </returns>
    Task<StorefrontProductRefreshResult> RefreshProductAsync(StorefrontProductNotice notice, CancellationToken cancellationToken = default);

    /// <summary>Çok sayıda ürün aynı anda değişince: tek tek okumak yerine eklentiyi tam tarama sırasına alır.</summary>
    Task RequestFullScanAsync(StorefrontCatalogTarget target, CancellationToken cancellationToken = default);
}
