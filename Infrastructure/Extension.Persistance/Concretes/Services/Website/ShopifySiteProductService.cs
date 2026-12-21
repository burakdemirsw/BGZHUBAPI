#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Persistance.Concretes.Services.Website.GraphQl;

namespace Extension.Persistance.Concretes.Services.Website;

/// <inheritdoc />
public sealed class ShopifySiteProductService(IShopifyService shopifyService) : IShopifySiteProductService
{
    private const string DefaultCurrency = "TRY";
    private const string DefaultVariantTitle = "Default Title";
    private const string ActiveStatus = "ACTIVE";
    private const string SellWithoutStockPolicy = "CONTINUE";

    /// <summary>Bir sorguda okunan en çok ürün; puanı Shopify'ın sorgu sınırının altında tutar.</summary>
    private const int MaxProducts = 50;

    /// <inheritdoc />
    public async Task<ShopifySiteProducts> GetByIdsAsync(
        Guid companyId, IReadOnlyCollection<string> productIds, CancellationToken cancellationToken = default)
    {
        var ids = productIds.Select(Blank).OfType<string>().Distinct(StringComparer.Ordinal).Take(MaxProducts).ToList();
        if (ids.Count == 0)
            return new ShopifySiteProducts(DefaultCurrency, []);

        var data = await shopifyService.QueryAsync<NodesData>(
            companyId, ShopifyOrderDetailQueries.ProductsByIds, new { ids }, cancellationToken);
        return ToProducts(data.Shop, data.Nodes);
    }

    /// <inheritdoc />
    public async Task<ShopifySiteProducts> GetNewestAsync(
        Guid companyId, string? productType, int limit, CancellationToken cancellationToken = default)
    {
        var data = await shopifyService.QueryAsync<ProductsData>(
            companyId, ShopifyOrderDetailQueries.NewestProducts,
            new { first = Math.Clamp(limit, 1, MaxProducts), query = ShopifyOrderDetailQueries.ActiveProductSearch(productType) },
            cancellationToken);
        return ToProducts(data.Shop, data.Products?.Nodes);
    }

    private static ShopifySiteProducts ToProducts(ShopNode? shop, List<ProductNode?>? nodes)
    {
        var currency = shop?.CurrencyCode is { Length: 3 } code ? code.ToUpperInvariant() : DefaultCurrency;
        // nodes(ids:) bulunamayan kimlik için null döner.
        var products = (nodes ?? [])
            .Where(node => Blank(node?.Id) is not null)
            .Select(node => ToProduct(node!))
            .ToList();
        return new ShopifySiteProducts(currency, products);
    }

    private static ShopifySiteProduct ToProduct(ProductNode product)
    {
        var url = Blank(product.OnlineStoreUrl);
        return new ShopifySiteProduct(
            product.Id!.Trim(),
            Blank(product.Title) ?? "Ürün",
            Blank(product.ProductType),
            url,
            string.Equals(product.Status, ActiveStatus, StringComparison.OrdinalIgnoreCase),
            Blank(product.FeaturedMedia?.Preview?.Image?.Url),
            (product.Variants?.Nodes ?? []).Where(v => Blank(v.Id) is not null).Select(ToVariant).ToList());
    }

    private static ShopifySiteVariant ToVariant(VariantNode variant)
    {
        var title = Blank(variant.Title);
        return new ShopifySiteVariant(
            variant.Id!.Trim(),
            title == DefaultVariantTitle ? null : title,
            ParseMoney(variant.Price) ?? 0m,
            ParseMoney(variant.CompareAtPrice),
            variant.AvailableForSale,
            Math.Max(variant.InventoryQuantity ?? 0, 0),
            // Stoğu takip edilmeyen varyant adedi 0 görünür ama satılır.
            string.Equals(variant.InventoryPolicy, SellWithoutStockPolicy, StringComparison.OrdinalIgnoreCase)
                || (variant.AvailableForSale && (variant.InventoryQuantity ?? 0) <= 0));
    }

    private static decimal? ParseMoney(string? value)
        => decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) ? amount : null;

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed record NodesData(ShopNode? Shop, List<ProductNode?>? Nodes);
    private sealed record ProductsData(ShopNode? Shop, ProductList? Products);
    private sealed record ProductList(List<ProductNode?>? Nodes);
    private sealed record ShopNode(string? CurrencyCode);
    private sealed record ProductNode(
        string? Id, string? Title, string? ProductType, string? Status, string? OnlineStoreUrl, MediaNode? FeaturedMedia, VariantList? Variants);
    private sealed record MediaNode(PreviewNode? Preview);
    private sealed record PreviewNode(ImageNode? Image);
    private sealed record ImageNode(string? Url);
    private sealed record VariantList(List<VariantNode>? Nodes);
    private sealed record VariantNode(
        string? Id, string? Title, string? Price, string? CompareAtPrice, bool AvailableForSale, int? InventoryQuantity, string? InventoryPolicy);
}
