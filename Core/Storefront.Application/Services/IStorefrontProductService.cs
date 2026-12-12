using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;

namespace Storefront.Application.Services;

/// <summary>Sohbetin ürün okuması: yerel dizinde arama ve dış sistemden canlı ürün bilgisi.</summary>
public interface IStorefrontProductService
{
    /// <summary>
    /// Ürün dizininde arar: önce bütün kelimeleri taşıyan ürünler, yoksa kelimelerden biriyle eşleşenler
    /// (Türkçe karakter ve büyük/küçük harf farkı gözetilmez).
    /// </summary>
    Task<IReadOnlyList<StorefrontCatalogSearchHit>> SearchAsync(Guid companyExtensionId, string query, int limit, CancellationToken cancellationToken = default);

    /// <summary>Ürünün dizindeki adı, linki ve görseli (dış sisteme gidilmez); dizinde yoksa null.</summary>
    Task<StorefrontCatalogProductSummary?> FindSummaryAsync(Guid companyExtensionId, string? externalProductId, CancellationToken cancellationToken = default);

    /// <summary>Ürünü dış sistemden canlı fiyat ve stokla okur; bulunamazsa null.</summary>
    Task<StorefrontCatalogProductModel?> GetProductAsync(Guid companyId, Guid companyExtensionId, string externalProductId, CancellationToken cancellationToken = default);
}
