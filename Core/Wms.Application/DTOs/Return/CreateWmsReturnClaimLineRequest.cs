using System;

namespace Wms.Application.DTOs.Return;

/// <summary>
/// İade edilecek tek ürün satırı. Sipariş WMS'e aktarılmışsa <paramref name="OrderLineId"/> ve
/// <paramref name="ItemCode"/> dolar; aktarılmamışsa sağlayıcının stok kodu (<paramref name="SourceItemCode"/>)
/// ve barkod yeterlidir, katalog eşleşmesi sonradan yapılır.
/// </summary>
public sealed record CreateWmsReturnClaimLineRequest(
    int Quantity,
    string? ReturnReasonCode = null,
    string? SourceItemCode = null,
    string? ItemCode = null,
    string? ColorCode = null,
    string? ItemDim1Code = null,
    string? UsedBarcode = null,
    string? SourceImageUrl = null,
    Guid? OrderLineId = null,
    string? ExternalClaimLineId = null,
    string? CustomerNote = null);
