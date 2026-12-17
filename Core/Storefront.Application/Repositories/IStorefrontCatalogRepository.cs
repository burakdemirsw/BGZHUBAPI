using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Domain.Entities;

namespace Storefront.Application.Repositories;

/// <summary>
/// Ürün dizininin toplu yazımı. Senkron binlerce satır yazdığı için generic repository yerine sayfa sayfa yazar
/// ve izlenen kayıtları her sayfadan sonra bırakır.
/// </summary>
public interface IStorefrontCatalogRepository
{
    /// <summary>
    /// Satırları (CompanyExtensionId, ExternalProductId) ile ekler ya da günceller ve kaydeder. Verilen satırlar
    /// yalnız değer taşır; varsa var olan kayıt güncellenir.
    /// </summary>
    Task UpsertAsync(Guid companyExtensionId, IReadOnlyList<StorefrontCatalogProduct> rows, CancellationToken cancellationToken = default);

    /// <summary>Verilen tarihten beri senkronda görülmeyen aktif ürünleri pasife alır; etkilenen satır sayısını döner.</summary>
    Task<int> DeactivateNotSyncedSinceAsync(Guid companyExtensionId, DateTime since, CancellationToken cancellationToken = default);

    /// <summary>Sitede artık bulunmayan ürünü pasife alır; etkilenen satır sayısını döner (dizinde yoksa ya da zaten pasifse 0).</summary>
    Task<int> DeactivateAsync(Guid companyExtensionId, string externalProductId, CancellationToken cancellationToken = default);

    /// <summary>Eklentinin aktif ürün sayısı.</summary>
    Task<int> CountActiveAsync(Guid companyExtensionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sohbetin açılışında gösterilebilecek ürünler: aktif, stokta (son senkrona göre), görseli olan; dizine en son
    /// eklenenler önce. Yalnız ad ve görsel döner.
    /// </summary>
    Task<IReadOnlyList<StorefrontCatalogShowcaseRow>> GetShowcaseAsync(Guid companyExtensionId, int take, CancellationToken cancellationToken = default);
}

/// <summary>Açılışta gösterilecek ürünün adı ve görseli.</summary>
public record StorefrontCatalogShowcaseRow(string Name, string ImageUrl);
