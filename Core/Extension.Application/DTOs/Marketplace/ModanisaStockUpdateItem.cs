namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Modanisa stok güncelleme kalemi. Ürün <c>VariantId</c> veya <c>Barcode</c> ile belirtilir.
/// </summary>
/// <param name="VariantId">Tedarikçi varyant kodu.</param>
/// <param name="Barcode">Varyant barkodu.</param>
/// <param name="Quantity">Varyantın yeni stok adedi.</param>
public sealed record ModanisaStockUpdateItem(
    string? VariantId = null,
    string? Barcode = null,
    int? Quantity = null);
