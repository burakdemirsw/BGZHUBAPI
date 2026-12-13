using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>Fotoğrafla ve ürünün görseline benzerlikle ürün arama (yalnız satıştaki ürünler).</summary>
public interface IStorefrontImageSearchService
{
    /// <summary>Sunucuda model dosyası ve Qdrant bağlantısı var mı; yoksa aramalar boş döner.</summary>
    bool IsEnabled { get; }

    /// <summary>Fotoğraftaki ürüne benzeyen ürünler, en benzeri önce.</summary>
    Task<IReadOnlyList<StorefrontImageSearchHit>> SearchByPhotoAsync(StorefrontWidget widget, byte[] photo, int limit, CancellationToken cancellationToken = default);

    /// <summary>
    /// Verilen ürüne görünüşü benzeyen, stoktaki diğer ürünler, en benzeri önce. Görsel arama kapalıysa ya da ürün henüz
    /// taranmadıysa boş döner; müşteriye önerilecek ürünleri <see cref="IStorefrontSimilarProductService"/> seçer.
    /// </summary>
    Task<IReadOnlyList<StorefrontImageSearchHit>> FindSimilarAsync(StorefrontWidget widget, string externalProductId, int limit, CancellationToken cancellationToken = default);
}
