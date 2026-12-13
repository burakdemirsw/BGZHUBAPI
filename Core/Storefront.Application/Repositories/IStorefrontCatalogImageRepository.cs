using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;
using Storefront.Domain.Entities;

namespace Storefront.Application.Repositories;

/// <summary>
/// Taranan ürün görsellerinin (dbo.StorefrontCatalogImages) toplu işlemleri. Binlerce satır yazıldığı için izlenen kayıtlar
/// her yazımdan sonra bırakılır.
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

    /// <summary>Eklentinin taranmış görsellerini yeniden sıraya alır (vektörleri kaybolduysa); görsel sayısını döner.</summary>
    Task<int> ResetIndexedAsync(Guid companyExtensionId, CancellationToken cancellationToken = default);

    /// <summary>Sıradaki görseller: yalnız satıştaki ürünler; stoktaki ürün ve ana görsel önce.</summary>
    Task<List<StorefrontCatalogImage>> GetPendingAsync(Guid companyExtensionId, string modelVersion, int limit, CancellationToken cancellationToken = default);

    /// <summary>Vektörü silinecek görseller: üründen kaldırılanlar ve satıştan kalkan ürünlerin taranmış görselleri.</summary>
    Task<List<StorefrontCatalogImage>> GetObsoleteAsync(Guid companyExtensionId, int limit, CancellationToken cancellationToken = default);

    /// <summary>Okunan satırlardaki değişiklikleri yazar; remove verilenler silinir.</summary>
    Task SaveAsync(IReadOnlyCollection<StorefrontCatalogImage>? remove = null, CancellationToken cancellationToken = default);

    /// <summary>Ürünün taranmış ana görselinin kimliği; yoksa null.</summary>
    Task<Guid?> FindIndexedImageAsync(Guid companyExtensionId, string externalProductId, string modelVersion, CancellationToken cancellationToken = default);

    /// <summary>Satıştaki ürünlerin görsel sayıları (IsEnabled çağıranca doldurulur).</summary>
    Task<StorefrontImageIndexStatusResponse> GetStatusAsync(Guid companyExtensionId, string modelVersion, bool isEnabled, CancellationToken cancellationToken = default);
}
