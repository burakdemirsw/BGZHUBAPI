using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;
using Storefront.Domain.Entities;

namespace Storefront.Application.Repositories;

/// <summary>
/// Taranan ürün görsellerinin (dbo.StorefrontCatalogImages) toplu işlemleri. Binlerce satır yazıldığı için izlenen kayıtlar
/// her yazımdan sonra bırakılır. Görsel listesi satıştaki bütün ürünler için tutulur; yalnız stoktaki ürünlerin görselleri
/// taranır ve sayılır (stokta olmayanın vektörü Qdrant'ta yer tutmasın diye). Firma asistan ayarında stoksuzları da açtıysa
/// (StorefrontWidget.IsOutOfStockImageSearchEnabled) satıştaki bütün ürünler taranır; aşağıda "stokta" bunu da kapsar.
/// </summary>
public interface IStorefrontCatalogImageRepository
{
    /// <summary>
    /// Ürünlerin görsel listesini kaydeder: yeni görsel sıraya girer, artık üründe olmayan görsel silinmek üzere işaretlenir,
    /// duran görsele dokunulmaz.
    /// </summary>
    Task SyncAsync(Guid companyId, Guid companyExtensionId, IReadOnlyList<StorefrontProductImages> products, CancellationToken cancellationToken = default);

    /// <summary>Sırada ya da taranmış görseli olan eklentiler.</summary>
    Task<List<Guid>> GetExtensionsAsync(IReadOnlySet<Guid> excludedCompanyIds, CancellationToken cancellationToken = default);

    /// <summary>Eklentinin görsel taramasını etkileyen değişikliklerin izi (ucuz okuma; bkz. <see cref="StorefrontImageChangeMarker"/>).</summary>
    Task<StorefrontImageChangeMarker> GetChangeMarkerAsync(Guid companyExtensionId, CancellationToken cancellationToken = default);

    /// <summary>Eklentinin taranmış görsellerini yeniden sıraya alır (vektörleri kaybolduysa); görsel sayısını döner.</summary>
    Task<int> ResetIndexedAsync(Guid companyExtensionId, CancellationToken cancellationToken = default);

    /// <summary>Sıradaki görseller: yalnız satışta ve stokta olan ürünler; ana görsel önce.</summary>
    Task<List<StorefrontCatalogImage>> GetPendingAsync(Guid companyExtensionId, string modelVersion, int limit, CancellationToken cancellationToken = default);

    /// <summary>Vektörü silinecek görseller: üründen kaldırılanlar ve satıştan kalkan ya da stoğu biten ürünlerin taranmış görselleri.</summary>
    Task<List<StorefrontCatalogImage>> GetObsoleteAsync(Guid companyExtensionId, int limit, CancellationToken cancellationToken = default);

    /// <summary>Okunan satırlardaki değişiklikleri yazar; remove verilenler silinir.</summary>
    Task SaveAsync(IReadOnlyCollection<StorefrontCatalogImage>? remove = null, CancellationToken cancellationToken = default);

    /// <summary>Ürünün taranmış ana görselinin kimliği; yoksa null.</summary>
    Task<Guid?> FindIndexedImageAsync(Guid companyExtensionId, string externalProductId, string modelVersion, CancellationToken cancellationToken = default);

    /// <summary>Ürünün ana görseli (kaldırılmamış, ilk sıradaki; taranmış olması gerekmez); yoksa null. İzlenmez.</summary>
    Task<StorefrontCatalogImage?> FindMainImageAsync(Guid companyExtensionId, string externalProductId, CancellationToken cancellationToken = default);

    /// <summary>Satışta ve stokta olan ürünlerin görsel sayıları (IsEnabled çağıranca doldurulur).</summary>
    Task<StorefrontImageIndexStatusResponse> GetStatusAsync(Guid companyExtensionId, string modelVersion, bool isEnabled, CancellationToken cancellationToken = default);

    /// <summary>
    /// Satıştaki ürünleri resimle aramadaki durumuna göre süzer (StorefrontProductImageStates); satıştan kalkan ya da stokta
    /// olmayan ürün hiçbir duruma girmez. Sorgu çalıştırılmaz, ürün sorgusuna eklenir.
    /// </summary>
    IQueryable<StorefrontCatalogProduct> WhereImageState(IQueryable<StorefrontCatalogProduct> products, string state, string modelVersion);

    /// <summary>
    /// Ürünlerin görsel taraması, ürün kimliğine göre; görseli olmayan ürün "none" döner, satışta ya da stokta olmayan ürün
    /// sözlükte yer almaz.
    /// </summary>
    Task<Dictionary<string, StorefrontProductImageScanResponse>> GetProductScansAsync(
        Guid companyExtensionId, IReadOnlyCollection<string> externalProductIds, string modelVersion, CancellationToken cancellationToken = default);
}
