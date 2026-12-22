using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Ürün görsellerinin resimle arama için taranması: görsel indirilir, vektöre çevrilir ve Qdrant'a yazılır. Fiyat ve stok burada
/// tutulmaz; arama yalnız ürünü bulur. Yalnız satışta ve stokta olan ürünlerin görselleri taranır (Qdrant'ta yer tutmasın
/// diye); stoğu biten ürünün vektörleri silinir, stoğa girince yeniden taranır. Firma asistan ayarında stoksuzları da açtıysa
/// (StorefrontWidget.IsOutOfStockImageSearchEnabled) satıştaki bütün ürünler taranır; aşağıda "stokta" bunu da kapsar.
/// </summary>
public interface IStorefrontImageIndexService
{
    /// <summary>Ürün senkronunun okuduğu ürünlerin görsellerini sıraya alır.</summary>
    Task QueueAsync(StorefrontCatalogTarget target, IReadOnlyList<StorefrontCatalogProductModel> products, CancellationToken cancellationToken = default);

    /// <summary>Arka plan görevi: sıradaki görselleri tarar, kalkan görsellerin vektörlerini siler; taranan görsel sayısını döner.</summary>
    Task<int> IndexPendingAsync(CancellationToken cancellationToken = default);

    /// <summary>Panel: eklentinin görsel tarama durumu.</summary>
    Task<StorefrontImageIndexStatusResponse> GetStatusAsync(Guid companyExtensionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Panel → Ürünler: satışta ve stokta olan ürünleri resimle aramadaki durumuna göre süzer (StorefrontProductImageStates);
    /// bilinmeyen durum süzmez.
    /// </summary>
    IQueryable<StorefrontCatalogProduct> WhereImageState(IQueryable<StorefrontCatalogProduct> products, string state);

    /// <summary>Panel → Ürünler: satışta ve stokta olan ürünlerin resimle aramadaki durumlarına göre sayısı.</summary>
    Task<StorefrontProductImageCountsResponse> CountByImageStateAsync(IQueryable<StorefrontCatalogProduct> products, CancellationToken cancellationToken = default);

    /// <summary>
    /// Panel → Ürünler: ürünlerin görsel taraması, ürün kimliğine göre; görseli olmayan ürün "none" döner, stokta olmayan ürün
    /// sözlükte yer almaz (görselleri taranmaz).
    /// </summary>
    Task<IReadOnlyDictionary<string, StorefrontProductImageScanResponse>> GetProductScansAsync(
        Guid companyExtensionId, IReadOnlyCollection<string> externalProductIds, CancellationToken cancellationToken = default);
}
