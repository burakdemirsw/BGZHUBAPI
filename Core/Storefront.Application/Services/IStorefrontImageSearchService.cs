using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Fotoğrafla ve ürünün görseline benzerlikle ürün arama. Yalnız görselleri taranan (satışta ve stokta olan) ürünler bulunur.
/// </summary>
public interface IStorefrontImageSearchService
{
    /// <summary>Sunucuda model dosyası ve Qdrant bağlantısı var mı; yoksa aramalar boş döner.</summary>
    bool IsEnabled { get; }

    /// <summary>Fotoğraftaki ürüne benzeyen ürünler, en benzeri önce.</summary>
    Task<IReadOnlyList<StorefrontImageSearchHit>> SearchByPhotoAsync(StorefrontWidget widget, byte[] photo, int limit, CancellationToken cancellationToken = default);

    /// <summary>
    /// Verilen ürüne görünüşü benzeyen, stoktaki diğer ürünler, en benzeri önce. Ürün taranmadıysa (örn. stokta değil) ana
    /// görseli o an okunur; görsel arama kapalıysa ya da ürünün görseli yoksa boş döner. Müşteriye önerilecek ürünleri
    /// <see cref="IStorefrontSimilarProductService"/> seçer.
    /// </summary>
    Task<IReadOnlyList<StorefrontImageSearchHit>> FindSimilarAsync(StorefrontWidget widget, string externalProductId, int limit, CancellationToken cancellationToken = default);
}
