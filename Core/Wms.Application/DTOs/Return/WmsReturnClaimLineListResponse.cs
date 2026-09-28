namespace Wms.Application.DTOs.Return;

/// <summary>
/// Listelenen iade kaydının ürün satırı.
/// </summary>
public sealed record WmsReturnClaimLineListResponse(
    int SortOrder,
    string? SourceItemCode,
    string? ItemCode,
    string? ColorCode,
    string? ItemDim1Code,
    string? UsedBarcode,
    int Quantity,
    string? ReturnReasonCode);
