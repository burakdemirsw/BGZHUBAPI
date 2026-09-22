using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Ürün kodu (varyant SKU) ile ürün kartı sorgusu. Tam eşleşme yoksa kod model kodu kabul edilip
/// SKU öneki ile aranır (ABC123 → ABC123-RED-M).
/// </summary>
public sealed record ShopifyProductCodeQuery(string ProductCode);

/// <summary>
/// Barkod ile ürün kartı sorgusu (tam eşleşme).
/// </summary>
public sealed record ShopifyProductBarcodeQuery(string Barcode);

/// <summary>
/// Tarih filtresinin uygulanacağı ürün alanı.
/// </summary>
public enum ShopifyProductDateField
{
    /// <summary>Ürünün son güncellenme tarihi (değişen ürünleri çekmek için).</summary>
    Updated = 0,

    /// <summary>Ürünün oluşturulma tarihi (yeni ürünleri çekmek için).</summary>
    Created = 1
}

/// <summary>
/// Tarih aralığına göre ürün kartı sorgusu. Tarihlerden en az biri zorunludur; ürünler tüm varyantlarıyla döner.
/// </summary>
/// <param name="Limit">Sayfa başına ürün sayısı (1-5). Varyantlar da çekildiği için sorgu maliyeti sınırı düşüktür.</param>
/// <param name="After">Sonraki sayfa için önceki yanıttaki EndCursor.</param>
public sealed record ShopifyProductDateRangeQuery(
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    ShopifyProductDateField DateField = ShopifyProductDateField.Updated,
    int Limit = 5,
    string? After = null);

/// <summary>
/// Shopify ürün listeleme sorgu parametreleri.
/// </summary>
/// <param name="Search">Shopify arama söz dizimi veya serbest metin (örn: "title:tişört", "vendor:Nike").</param>
/// <param name="Limit">Sayfa başına ürün sayısı (1-25).</param>
/// <param name="After">Sonraki sayfa için önceki yanıttaki EndCursor.</param>
public sealed record ShopifyProductQuery(
    string? Search = null,
    int Limit = 10,
    string? After = null);

/// <summary>
/// Shopify stok sorgu parametreleri. Barcode veya ProductCode'dan en az biri zorunludur;
/// ikisi birlikte verilirse herhangi birine uyan varyantlar döner.
/// </summary>
/// <param name="Barcode">Varyant barkodu (tam eşleşme).</param>
/// <param name="ProductCode">Ürün/stok kodu (varyant SKU). Tam eşleşme yoksa bu kodla başlayan SKU'lar (model kodu) aranır.</param>
/// <param name="Limit">Dönecek en fazla varyant sayısı (1-50).</param>
public sealed record ShopifyStockQuery(
    string? Barcode = null,
    string? ProductCode = null,
    int Limit = 50)
{
    public bool HasFilter =>
        !string.IsNullOrWhiteSpace(Barcode)
        || !string.IsNullOrWhiteSpace(ProductCode);
}
