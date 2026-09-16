namespace Application.DTOs.Marketplace;

/// <summary>
/// Trendyol onaylı ürün stok ve fiyat sorgu parametreleri.
/// Barcode veya ProductCode alanlarından en az biri zorunludur.
/// </summary>
/// <param name="Barcode">Varyant barkodu; tek varyantın stoğunu döner.</param>
/// <param name="ProductCode">Ürün (model) kodu; Trendyol'daki productMainId alanına karşılık gelir ve tüm varyantları döner.</param>
public sealed record TrendyolProductInventoryQuery(
    string? Barcode = null,
    string? ProductCode = null,
    int Page = 0,
    int Size = 50);

/// <summary>
/// Trendyol ürün temel bilgisi (barkod bazlı) sorgu parametreleri.
/// </summary>
public sealed record TrendyolProductBaseQuery(string? Barcode = null);
