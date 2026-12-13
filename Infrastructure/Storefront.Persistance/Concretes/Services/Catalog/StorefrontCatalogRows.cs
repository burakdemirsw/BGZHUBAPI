using System;
using System.Linq;
using Storefront.Application.DTOs.Catalog;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Catalog;

/// <summary>Siteden okunan ürünün ürün dizinindeki satırı (tam tarama ve ürün bildirimi aynı satırı yazar).</summary>
internal static class StorefrontCatalogRows
{
    public static StorefrontCatalogProduct ToRow(StorefrontCatalogTarget target, StorefrontCatalogProductModel item, DateTime now)
    {
        var priced = item.ActiveVariants.Where(v => v.Price > 0).ToList();
        var available = priced.Where(v => v.IsAvailable).ToList();
        var priceSource = available.Count > 0 ? available : priced;

        return new StorefrontCatalogProduct
        {
            Id = Guid.NewGuid(),
            CompanyId = target.CompanyId,
            CompanyExtensionId = target.CompanyExtensionId,
            ExternalProductId = item.ExternalProductId,
            Name = Truncate(item.Name, 300)!,
            Brand = Truncate(item.Brand, 150),
            Category = Truncate(item.Category, 200),
            ProductUrl = Truncate(item.ProductUrl, 500),
            ImageUrl = Truncate(item.ImageUrl, 500),
            MinPrice = priceSource.Count > 0 ? priceSource.Min(v => v.Price) : null,
            CurrencyCode = priceSource.FirstOrDefault()?.CurrencyCode,
            TotalStock = item.TotalStock,
            MaxVariantStock = item.MaxVariantStock,
            SearchText = StorefrontSearchText.Build(item),
            IsActive = item.IsActive && item.ActiveVariants.Any(),
            LastSyncedDate = now,
            CreatedDate = now,
            UpdatedDate = now,
        };
    }

    private static string? Truncate(string? value, int maxLength)
        => string.IsNullOrEmpty(value) ? value : value.Length <= maxLength ? value : value[..maxLength];
}
