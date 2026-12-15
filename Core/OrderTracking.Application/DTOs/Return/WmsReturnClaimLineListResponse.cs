namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// Listelenen iade kaydının ürün satırı.
/// </summary>
public sealed record WmsReturnClaimLineListResponse(
    int SortOrder,
    string? ItemCode,
    string? ColorCode,
    string? ItemDim1Code,
    string? Barcode,
    int Quantity,
    string? ReturnReasonCode);
