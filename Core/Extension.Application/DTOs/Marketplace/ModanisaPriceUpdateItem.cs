namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Modanisa fiyat güncelleme kalemi. Ürün <c>VariantId</c> veya <c>Barcode</c> ile belirtilir.
/// </summary>
/// <param name="VariantId">Tedarikçi varyant kodu.</param>
/// <param name="Barcode">Ürünün barkodlarından herhangi biri.</param>
/// <param name="Price">Satış fiyatı.</param>
/// <param name="OldPrice">Üstü çizili fiyat; satış fiyatından büyük olmalıdır.</param>
public sealed record ModanisaPriceUpdateItem(
    string? VariantId = null,
    string? Barcode = null,
    decimal? Price = null,
    decimal? OldPrice = null);
