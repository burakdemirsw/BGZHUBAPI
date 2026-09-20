namespace Extension.Application.DTOs.Marketplace;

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
