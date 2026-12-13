using System.Collections.Generic;
using System.Linq;
using Storefront.Application.DTOs.Catalog;

namespace Storefront.Persistance.Concretes.Services.PriceAlert;

/// <summary>Ürünün karşılaştırılan fiyatı (KDV dahil).</summary>
internal sealed record StorefrontProductPrice(decimal Amount, string CurrencyCode);

/// <summary>
/// "Fiyatı düştü" sayılmanın kuralı. Beklenen fiyat ürünün bütün seçeneklerinin, güncel fiyat yalnız satın alınabilenlerin en
/// düşüğüdür: stoğu biten ucuz bir bedenin yeniden gelmesi indirim sayılmaz.
/// </summary>
internal static class StorefrontPriceRules
{
    /// <summary>Şu an satın alınabilen seçeneklerin en düşük fiyatı; ürün stokta değilse null.</summary>
    public static StorefrontProductPrice? Current(StorefrontCatalogProductModel product)
        => product.IsActive ? Min(product.ActiveVariants.Where(v => v.IsAvailable)) : null;

    /// <summary>Stokta olmayanlar dahil satıştaki seçeneklerin en düşük fiyatı.</summary>
    public static StorefrontProductPrice? Lowest(StorefrontCatalogProductModel product)
        => Min(product.ActiveVariants.Where(v => v.Price > 0));

    /// <summary>Kuruş farkı haber sayılmaz; fiyat en az <paramref name="minDropPercent"/> kadar düşmelidir.</summary>
    public static bool IsDropped(decimal basePrice, string baseCurrency, StorefrontProductPrice current, int minDropPercent)
        => baseCurrency == current.CurrencyCode && current.Amount < basePrice && current.Amount <= basePrice * (100 - minDropPercent) / 100m;

    private static StorefrontProductPrice? Min(IEnumerable<StorefrontCatalogVariantModel> variants)
        => variants.MinBy(v => v.Price) is { } cheapest ? new StorefrontProductPrice(cheapest.Price, cheapest.CurrencyCode) : null;
}
