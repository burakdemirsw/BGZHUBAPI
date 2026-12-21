using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Services;
using Storefront.Domain.Constants;

namespace Storefront.Persistance.Concretes.Services.Catalog;

/// <summary>
/// ikas ürünlerini web sitesindeki hâliyle okur (listProduct; görünürlük, fiyat listesi ve depolar STOREFRONT satış
/// kanalından). Fiyat: indirimli fiyat varsa o, yoksa satış fiyatı; ikas fiyatları KDV dahildir. ikas KDV oranını ürün
/// listesinde vermez, oran 0 döner. Bildirimdeki ürün (Akıllı Uyarılar, ikas webhook'u) numarası, stok kodu ya da barkoduyla da
/// bulunur (<see cref="IStorefrontProductLookupProvider"/>).
/// </summary>
public class IkasStorefrontCatalogProvider(IIkasService ikasService) : IStorefrontCatalogProvider, IStorefrontProductLookupProvider
{
    private const string DefaultCurrency = "TRY";

    /// <summary>Stok takibi yapılmayan ürüne yazılan çok büyük adetler toplamda taşmasın diye üst sınır.</summary>
    private const int MaxStock = 1_000_000;

    // ikas her görseli boyut boyut sunar; boyut dosya adındadır (image_1080.jpeg, image_360.jpeg).
    private const string LargeImageFile = "/image_1080.";
    private const string SmallImageFile = "/image_360.";

    /// <inheritdoc />
    public string ProviderCode => StorefrontCodes.SourceProviders.Ikas;

    /// <inheritdoc />
    public async Task<StorefrontCatalogPage> GetPageAsync(Guid companyId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var result = await ikasService.GetSiteProductsAsync(companyId, page, pageSize, cancellationToken);
        return new StorefrontCatalogPage(result.Products.Select(Map).ToList(), result.HasNext);
    }

    /// <inheritdoc />
    public async Task<StorefrontCatalogProductModel?> GetProductAsync(Guid companyId, string externalProductId, CancellationToken cancellationToken = default)
    {
        // ikas ürün numarası GUID'dir; modelin uydurduğu ya da başka platformdan kalan numara ikas'a sorulmaz.
        if (!Guid.TryParse(externalProductId, out _))
            return null;

        var product = await ikasService.GetSiteProductAsync(companyId, externalProductId, cancellationToken);
        return product is null ? null : Map(product) with { DescriptionHtml = product.Description };
    }

    /// <inheritdoc />
    public async Task<StorefrontCatalogProductModel?> FindProductAsync(Guid companyId, StorefrontProductLookup lookup, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lookup);

        // Varyant / stok kaydı numarasıyla (Shopify) okunmaz; barkod sanılmasın.
        if (lookup.Kind is not (StorefrontProductLookupKind.ProductId or StorefrontProductLookupKind.StockCode or StorefrontProductLookupKind.Barcode))
            return null;

        var productId = lookup.Kind == StorefrontProductLookupKind.ProductId
            ? lookup.Value.Trim()
            : await FindProductIdAsync(companyId, lookup, cancellationToken);
        return productId is null ? null : await GetProductAsync(companyId, productId, cancellationToken);
    }

    /// <summary>Stok kodu ya da barkodu taşıyan ürünün numarası; bulunamazsa null.</summary>
    private async Task<string?> FindProductIdAsync(Guid companyId, StorefrontProductLookup lookup, CancellationToken cancellationToken)
    {
        IReadOnlyCollection<string> codes = [lookup.Value.Trim()];
        var products = lookup.Kind == StorefrontProductLookupKind.StockCode
            ? await ikasService.GetProductsBySkusAsync(companyId, codes, cancellationToken)
            : await ikasService.GetProductsByBarcodesAsync(companyId, codes, cancellationToken);
        return products.FirstOrDefault()?.Id;
    }

    /// <inheritdoc />
    public string GetSmallImageUrl(string imageUrl)
        => imageUrl.Replace(LargeImageFile, SmallImageFile, StringComparison.OrdinalIgnoreCase);

    private static StorefrontCatalogProductModel Map(IkasSiteProduct product)
    {
        // ikas'ta görseller varyanttadır; satıştaki varyantların görselleri ürünün galerisidir.
        var imageUrls = product.Variants
            .OrderByDescending(v => v.IsActive)
            .SelectMany(v => v.ImageUrls)
            .Distinct()
            .ToList();

        return new StorefrontCatalogProductModel(
            product.Id,
            string.IsNullOrWhiteSpace(product.Name) ? "Ürün" : product.Name.Trim(),
            product.Brand,
            product.Category,
            product.Slug is null ? null : "/" + product.Slug.TrimStart('/'),
            imageUrls,
            product.IsVisible,
            product.Variants.Select(MapVariant).ToList());
    }

    private static StorefrontCatalogVariantModel MapVariant(IkasSiteVariant variant)
    {
        var hasDiscount = variant.DiscountPrice is > 0 && variant.DiscountPrice < variant.SellPrice;

        return new StorefrontCatalogVariantModel(
            variant.Id,
            variant.Sku,
            variant.Barcodes.FirstOrDefault(),
            variant.Values.Count > 0 ? string.Join(" / ", variant.Values) : "Standart",
            hasDiscount ? variant.DiscountPrice!.Value : variant.SellPrice,
            hasDiscount ? variant.SellPrice : null,
            0,
            variant.Currency is { Length: 3 } currency ? currency.ToUpperInvariant() : DefaultCurrency,
            (int)Math.Floor(Math.Clamp(variant.StockCount, 0, MaxStock)),
            variant.IsActive,
            variant.ImageUrls.FirstOrDefault(),
            variant.Barcodes)
        {
            SellsWithoutStock = variant.SellIfOutOfStock,
        };
    }
}
