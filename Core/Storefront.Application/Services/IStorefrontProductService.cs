using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>Sohbetin ürün okuması: yerel dizinde arama ve dış sistemden canlı ürün bilgisi.</summary>
public interface IStorefrontProductService
{
    /// <summary>
    /// Ürün dizininde arar: önce bütün kelimeleri taşıyan ürünler, yoksa kelimelerden biriyle eşleşenler
    /// (Türkçe karakter ve büyük/küçük harf farkı gözetilmez). Stokta olma bilgisi widget'ın kritik stoğuna göredir.
    /// </summary>
    Task<IReadOnlyList<StorefrontCatalogSearchHit>> SearchAsync(StorefrontWidget widget, string query, int limit, CancellationToken cancellationToken = default);

    /// <summary>Ürünün dizindeki adı, linki ve görseli (dış sisteme gidilmez); dizinde yoksa null.</summary>
    Task<StorefrontCatalogProductSummary?> FindSummaryAsync(Guid companyExtensionId, string? externalProductId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sitedeki sayfanın yolundan ("/saten-elbise-17719") o sayfanın ürününü dizinde bulur; sayfa ürün sayfası değilse null.
    /// Yalnız adres karşılaştırılır: kategori sayfası numarası ya da adı benzeyen bir ürüne eşlenmez.
    /// </summary>
    Task<StorefrontCatalogProductSummary?> FindByPagePathAsync(Guid companyExtensionId, string? pagePath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürünü dış sistemden canlı fiyat ve stokla okur; bulunamazsa null. Stoklar widget'ın kritik stoğu düşülmüş, yani
    /// satılabilir adettir.
    /// </summary>
    Task<StorefrontCatalogProductModel?> GetProductAsync(StorefrontWidget widget, string externalProductId, CancellationToken cancellationToken = default);

    /// <summary>Ürünü <see cref="GetProductAsync"/> gibi canlı okur ama kritik stoğu düşmez: sitede satılan adet.</summary>
    Task<StorefrontCatalogProductModel?> GetSiteProductAsync(StorefrontWidget widget, string externalProductId, CancellationToken cancellationToken = default);
}
