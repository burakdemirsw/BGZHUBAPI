using Storefront.Application.DTOs.Catalog;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>Ürün dizini satırının arama sonucuna dönüşümü (yazıyla, fotoğrafla ve benzerlikle aramada aynı).</summary>
internal static class StorefrontCatalogMapper
{
    public static StorefrontCatalogSearchHit ToHit(StorefrontCatalogProduct p)
        => new(p.ExternalProductId, p.Name, p.Brand, p.Category, p.MinPrice, p.CurrencyCode, p.TotalStock > 0);
}
