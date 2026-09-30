namespace Wms.Application.DTOs.Return;

/// <summary>
/// İade edilecek tek ürün satırı. Ürün kodu sitenin tedarikçi kodu olarak birleşik gelebilir
/// (<c>NEBIMV3|EH-6023|017|M</c>): ürün, renk ve beden kodu bu değerden ayrıştırılır, istekte
/// <paramref name="ColorCode"/> / <paramref name="ItemDim1Code"/> verilmişse onlar kullanılır.
/// Barkod verilirse WMS kataloğundaki kodlar barkoddan çözülür.
/// </summary>
public sealed record CreateWmsReturnClaimLineRequest(
    int Quantity,
    string? ReturnReasonCode = null,
    string? ItemCode = null,
    string? ColorCode = null,
    string? ItemDim1Code = null,
    string? Barcode = null,
    string? SourceImageUrl = null,
    string? ExternalClaimLineId = null);
