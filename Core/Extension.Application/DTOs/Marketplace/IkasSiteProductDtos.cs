using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// İkas mağazasının web sitesinde (STOREFRONT satış kanalı) satılan ürünler. HasNext true ise Page + 1 ile devam edilir;
/// silinmiş ürünler ayıklandığı için sayfadaki ürün sayısına bakılarak son sayfa anlaşılmaz.
/// </summary>
public sealed record IkasSiteProductPage(List<IkasSiteProduct> Products, bool HasNext);

/// <summary>
/// Sitedeki ürün. Slug ürün sayfasının adresidir ("/" içermez); Description HTML'dir ve yalnız tek ürün okunurken dolar.
/// IsVisible: ürün sitenin satış kanalında görünür durumda (gizli ya da kanala kapalı değil).
/// </summary>
public sealed record IkasSiteProduct(
    string Id,
    string Name,
    string? Brand,
    string? Category,
    string? Slug,
    string? Description,
    bool IsVisible,
    List<IkasSiteVariant> Variants);

/// <summary>
/// Sitedeki ürünün varyantı. Fiyat sitenin fiyat listesinden, stok sitenin satış yaptığı depolardan gelir.
/// Values varyant değerlerinin adlarıdır ("Siyah", "M"); ImageUrls ana görsel önce olmak üzere tam adreslerdir (video hariç).
/// </summary>
public sealed record IkasSiteVariant(
    string Id,
    string? Sku,
    List<string> Barcodes,
    bool IsActive,
    bool SellIfOutOfStock,
    decimal SellPrice,
    decimal? DiscountPrice,
    string? Currency,
    decimal StockCount,
    List<string> Values,
    List<string> ImageUrls);
