using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;

namespace Storefront.Application.Services;

/// <summary>
/// Ürün görsellerinin resimle arama için taranması: görsel indirilir, vektöre çevrilir ve Qdrant'a yazılır. Fiyat ve stok burada
/// tutulmaz; arama yalnız ürünü bulur.
/// </summary>
public interface IStorefrontImageIndexService
{
    /// <summary>Ürün senkronunun okuduğu ürünlerin görsellerini sıraya alır.</summary>
    Task QueueAsync(StorefrontCatalogTarget target, IReadOnlyList<StorefrontCatalogProductModel> products, CancellationToken cancellationToken = default);

    /// <summary>Arka plan görevi: sıradaki görselleri tarar, kalkan görsellerin vektörlerini siler; taranan görsel sayısını döner.</summary>
    Task<int> IndexPendingAsync(CancellationToken cancellationToken = default);

    /// <summary>Panel: eklentinin görsel tarama durumu.</summary>
    Task<StorefrontImageIndexStatusResponse> GetStatusAsync(Guid companyExtensionId, CancellationToken cancellationToken = default);
}
