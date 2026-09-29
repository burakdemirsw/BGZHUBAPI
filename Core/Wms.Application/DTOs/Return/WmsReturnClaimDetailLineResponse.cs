using System;

namespace Wms.Application.DTOs.Return;

/// <summary>
/// İade talebi detayındaki ürün satırı. Ürün WMS'e aktarılmamış olabileceği için katalog kodları
/// (<c>ItemCode</c>, <c>ColorCode</c>, <c>ItemDim1Code</c>) boş olabilir; sağlayıcının kodu
/// <c>SourceItemCode</c>'dadır. Ad alanları ilgili açıklama tablolarından (TR) okunur.
/// </summary>
public sealed record WmsReturnClaimDetailLineResponse(
    Guid Id,
    int SortOrder,
    Guid? OrderLineId,
    string? ExternalClaimLineId,
    string? SourceItemCode,
    string? ItemCode,
    string? ItemName,
    string? ColorCode,
    string? ColorName,
    string? ItemDim1Code,
    string? UsedBarcode,
    string? SourceImageUrl,
    int Quantity,
    int AcceptedQuantity,
    int RejectedQuantity,
    string? ReturnReasonCode,
    string? ReturnReasonName,
    string? SourceReason,
    string? CustomerNote,
    byte StatusCode,
    string? StatusName);
