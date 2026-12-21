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
/// Ticimax ürün servisinden (SelectUrun) ürün okur. Fiyat: indirimli fiyat varsa o, yoksa satış fiyatı;
/// KDV hariç girilmiş fiyata KDV eklenir. Üstü çizili fiyat: indirim varsa satış fiyatı, yoksa piyasa fiyatı (yüksekse).
/// </summary>
public class TicimaxStorefrontCatalogProvider(ITicimaxService ticimaxService) : IStorefrontCatalogProvider, IStorefrontProductLookupProvider
{
    private const string DefaultCurrency = "TRY";

    // Ticimax her ürün görselini aynı adla iki klasörde tutar: asıl (buyuk) ve liste görünümündeki küçük kopya (thumb).
    private const string LargeImageFolder = "/UrunResimleri/buyuk/";
    private const string SmallImageFolder = "/UrunResimleri/thumb/";

    /// <inheritdoc />
    public string ProviderCode => StorefrontCodes.SourceProviders.Ticimax;

    /// <inheritdoc />
    public async Task<StorefrontCatalogPage> GetPageAsync(Guid companyId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var products = await ticimaxService.GetProductsAsync(
            companyId, new TicimaxProductQuery(IsActive: null, Page: page, PageSize: pageSize), cancellationToken);
        // Ticimax sonraki sayfa bilgisini vermez: eksik gelen sayfa son sayfadır.
        return new StorefrontCatalogPage(products.Select(Map).ToList(), products.Count >= pageSize);
    }

    /// <inheritdoc />
    public async Task<StorefrontCatalogProductModel?> GetProductAsync(Guid companyId, string externalProductId, CancellationToken cancellationToken = default)
    {
        if (!int.TryParse(externalProductId, out var productCardId) || productCardId <= 0)
            return null;

        var products = await ticimaxService.GetProductsAsync(
            companyId, new TicimaxProductQuery(ProductCardId: productCardId, PageSize: 1), cancellationToken);
        var product = products.FirstOrDefault(p => p.Id == productCardId);
        return product is null ? null : Map(product) with { DescriptionHtml = NullIfEmpty(product.Description) };
    }

    /// <inheritdoc />
    public async Task<StorefrontCatalogProductModel?> FindProductAsync(Guid companyId, StorefrontProductLookup lookup, CancellationToken cancellationToken = default)
    {
        switch (lookup.Kind)
        {
            case StorefrontProductLookupKind.StockCode:
                var byCode = await ticimaxService.GetProductsByProductCodeAsync(companyId, lookup.Value, cancellationToken);
                // Site benzer kodları da döndürebilir; yalnız kodu birebir tutan ürün alınır.
                return FirstOrNull(byCode, v => IsSame(v.StockCode, lookup.Value));
            case StorefrontProductLookupKind.Barcode:
                var byBarcode = await ticimaxService.GetProductsByBarcodeAsync(companyId, lookup.Value, cancellationToken);
                return FirstOrNull(byBarcode, v => IsSame(v.Barcode, lookup.Value) || v.Barcodes.Any(b => IsSame(b, lookup.Value)));
            case StorefrontProductLookupKind.ProductId:
                return await GetProductAsync(companyId, lookup.Value, cancellationToken);
            default:
                // Varyant / stok kaydı numarasıyla (Shopify) okunmaz; ürün numarası sanılmasın.
                return null;
        }
    }

    /// <inheritdoc />
    public string GetSmallImageUrl(string imageUrl)
        => imageUrl.Replace(LargeImageFolder, SmallImageFolder, StringComparison.OrdinalIgnoreCase);

    private static StorefrontCatalogProductModel? FirstOrNull(List<TicimaxProductResponse> products, Func<TicimaxVariantResponse, bool> isMatch)
        => products.FirstOrDefault(p => p.Variants.Any(isMatch)) is { } product ? Map(product) : null;

    private static bool IsSame(string? left, string right) => string.Equals(left?.Trim(), right, StringComparison.OrdinalIgnoreCase);

    private static StorefrontCatalogProductModel Map(TicimaxProductResponse product)
    {
        var variants = product.Variants.Select(MapVariant).ToList();
        // Ürün kartında görsel yoksa varyantların görselleri kullanılır.
        var imageUrls = CleanImages(product.Images);
        if (imageUrls.Count == 0)
            imageUrls = CleanImages(variants.Select(v => v.ImageUrl));

        return new StorefrontCatalogProductModel(
            product.Id.ToString(),
            string.IsNullOrWhiteSpace(product.Name) ? $"Ürün {product.Id}" : product.Name.Trim(),
            NullIfEmpty(product.Brand),
            NullIfEmpty(product.MainCategory),
            NullIfEmpty(product.Url),
            imageUrls,
            product.IsActive,
            variants);
    }

    private static List<string> CleanImages(IEnumerable<string?> images)
        => images.Select(NullIfEmpty).OfType<string>().Distinct().ToList();

    private static StorefrontCatalogVariantModel MapVariant(TicimaxVariantResponse variant)
    {
        var vatRate = NormalizeVatRate(variant.VatRate);
        var salePrice = WithVat((decimal)variant.SalePrice, variant.IsVatIncluded, vatRate);
        var discounted = WithVat((decimal)variant.DiscountedPrice, variant.IsVatIncluded, vatRate);
        var market = WithVat((decimal)variant.MarketPrice, variant.IsVatIncluded, vatRate);

        var hasDiscount = discounted > 0 && discounted < salePrice;
        var price = hasDiscount ? discounted : salePrice;
        decimal? listPrice = hasDiscount ? salePrice : market > price ? market : null;

        return new StorefrontCatalogVariantModel(
            variant.Id.ToString(),
            NullIfEmpty(variant.StockCode),
            NullIfEmpty(variant.Barcode),
            BuildLabel(variant),
            price,
            listPrice,
            vatRate,
            NormalizeCurrency(variant.Currency),
            (int)Math.Floor(Math.Max(variant.StockQuantity, 0)),
            variant.IsActive,
            NullIfEmpty(variant.ImageUrl),
            variant.Barcodes.Where(b => !string.IsNullOrWhiteSpace(b)).ToList());
    }

    /// <summary>Varyantın adı: özellik değerleri ("Siyah / M"); özellik yoksa "Standart".</summary>
    private static string BuildLabel(TicimaxVariantResponse variant)
    {
        var values = variant.Attributes
            .Select(a => a.Value?.Trim())
            .Where(v => !string.IsNullOrEmpty(v))
            .ToList();
        return values.Count > 0 ? string.Join(" / ", values) : "Standart";
    }

    /// <summary>KDV oranı yüzde olarak (20); 0,20 gibi kesirli gelirse yüzdeye çevrilir.</summary>
    private static decimal NormalizeVatRate(double vatRate)
    {
        var rate = (decimal)Math.Max(vatRate, 0);
        return rate is > 0 and < 1 ? rate * 100 : rate;
    }

    private static decimal WithVat(decimal amount, bool isVatIncluded, decimal vatRate)
    {
        if (amount <= 0)
            return 0;
        var value = isVatIncluded ? amount : amount * (1 + vatRate / 100);
        return Math.Round(value, 2, MidpointRounding.AwayFromZero);
    }

    private static string NormalizeCurrency(string? currency)
    {
        var code = currency?.Trim().ToUpperInvariant();
        return code switch
        {
            null or "" or "TL" or "YTL" => DefaultCurrency,
            _ when code.Length == 3 => code,
            _ => DefaultCurrency,
        };
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
