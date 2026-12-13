using System;
using System.Linq.Expressions;
using Storefront.Application.DTOs.Catalog;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>Ürün dizini satırının arama sonucuna dönüşümü (yazıyla, fotoğrafla ve benzerlikle aramada aynı).</summary>
internal static class StorefrontCatalogMapper
{
    public static StorefrontCatalogSearchHit ToHit(StorefrontCatalogProduct p, int criticalStock)
        => new(p.ExternalProductId, p.Name, p.Brand, p.Category, p.MinPrice, p.CurrencyCode, IsInStock(p, criticalStock));

    /// <summary>En az bir varyantın stoğu kritik stoğun üstünde mi (<see cref="InStock"/> ile aynı kural).</summary>
    public static bool IsInStock(StorefrontCatalogProduct p, int criticalStock)
        => (p.MaxVariantStock ?? p.TotalStock) > criticalStock;

    /// <summary><see cref="IsInStock"/> kuralının sorguda kullanılan hâli.</summary>
    public static Expression<Func<StorefrontCatalogProduct, bool>> InStock(int criticalStock)
        => p => (p.MaxVariantStock ?? p.TotalStock) > criticalStock;
}
