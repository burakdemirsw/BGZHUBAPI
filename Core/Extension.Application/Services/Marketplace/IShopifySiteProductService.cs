using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Shopify ürünlerinin sitedeki hâli: yayın durumu, sayfa adresi, görsel, varyantların fiyatı ve stoğu. İzin: <c>read_products</c>
/// (stok adedi için <c>read_inventory</c>). Siteye ulaşılamazsa istisna fırlatılır; okunamayan cevap boş liste sayılmaz.
/// </summary>
public interface IShopifySiteProductService
{
    /// <summary>Kimlikleri (gid) verilen ürünler; mağazada bulunamayan atlanır.</summary>
    Task<ShopifySiteProducts> GetByIdsAsync(Guid companyId, IReadOnlyCollection<string> productIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Durumu ACTIVE olan ürünler, en son eklenen önce (en çok 50). <paramref name="productType"/> verilirse yalnız o türden ürünler.
    /// </summary>
    Task<ShopifySiteProducts> GetNewestAsync(Guid companyId, string? productType, int limit, CancellationToken cancellationToken = default);
}
