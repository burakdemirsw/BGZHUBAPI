using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>Bir ürünün yerine önerilebilecek, stoktaki benzer ürünler.</summary>
public interface IStorefrontSimilarProductService
{
    /// <summary>
    /// En uygunu önce: görünüşü benzeyenler, sonra aynı kategoriden adı benzeyenler; aranan renkteki ürün öne geçer, eşitlikte
    /// fiyatı yakın olan önce gelir. Stok siteden canlı okunur; istenen bedeni olmayan ürün dönmez.
    /// </summary>
    Task<IReadOnlyList<StorefrontSimilarProduct>> FindAsync(StorefrontWidget widget, StorefrontSimilarProductQuery query, CancellationToken cancellationToken = default);
}
