using System.Linq;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>Canlı okunan üründen sohbet kartı; asistanın ve temsilcinin gönderdiği kart aynıdır.</summary>
internal static class StorefrontProductCards
{
    /// <summary>Ürün kartının galerisindeki en fazla görsel (kart her mesajla birlikte saklanır).</summary>
    private const int MaxCardImages = 10;

    /// <summary>Ziyaretçi sitede bu ürünün sayfasındayken aracın düğmesine bastı: isteğin hangi ürün için olduğu.</summary>
    public static StorefrontViewedProductCard CreatePageView(
        string productId, string name, string? imageUrl, string? productUrl, string allowedDomains)
        => new(productId, name,
            StorefrontDomainRules.ResolveSiteUrl(imageUrl, allowedDomains),
            StorefrontDomainRules.ResolveSiteUrl(productUrl, allowedDomains),
            IsPage: true);

    /// <summary>Ürün kartı; fiyatı olmayan ürün gösterilmez. Kartın fiyatı stoktaki ilk varyantınkidir.</summary>
    public static StorefrontProductCard? Create(StorefrontCatalogProductModel product, string allowedDomains)
    {
        var variants = product.ActiveVariants
            .Where(v => v.Price > 0)
            .Select(v => new { Model = v, Card = new StorefrontProductCardVariant(v.ExternalVariantId, v.Label, v.Price, v.ListPrice, v.IsAvailable) })
            .ToList();
        if (variants.Count == 0)
            return null;

        var primary = variants.FirstOrDefault(v => v.Card.IsInStock) ?? variants[0];
        return new StorefrontProductCard(
            product.ExternalProductId,
            product.Name,
            product.Brand,
            product.Category,
            StorefrontDomainRules.ResolveSiteUrl(product.ImageUrl ?? primary.Model.ImageUrl, allowedDomains),
            product.ImageUrls
                .Select(url => StorefrontDomainRules.ResolveSiteUrl(url, allowedDomains))
                .OfType<string>()
                .Take(MaxCardImages)
                .ToList(),
            StorefrontDomainRules.ResolveSiteUrl(product.ProductUrl, allowedDomains),
            primary.Card.Price,
            primary.Card.ListPrice,
            primary.Model.CurrencyCode,
            product.IsInStock,
            variants.Select(v => v.Card).ToList());
    }
}
