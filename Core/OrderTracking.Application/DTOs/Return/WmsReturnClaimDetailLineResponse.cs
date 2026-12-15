using System;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// İade talebi detayındaki ürün satırı. Kodlar sitenin tedarikçi kodundan ayrıştırılır, ürün WMS'e
/// aktarılmışsa barkodla kataloğa da eşlenir; ad alanları ilgili açıklama tablolarından (TR) okunur
/// ve ürün katalogda yoksa boş kalır.
/// </summary>
/// <param name="ExchangeVariantDescription">Müşterinin yerine istediği beden / renk; değişim seçimi yoksa null.</param>
public sealed record WmsReturnClaimDetailLineResponse(
    Guid Id,
    int SortOrder,
    string? ExternalClaimLineId,
    string? ItemCode,
    string? ItemName,
    string? ColorCode,
    string? ColorName,
    string? ItemDim1Code,
    string? Barcode,
    string? SourceImageUrl,
    int Quantity,
    string? ReturnReasonCode,
    string? ReturnReasonName,
    string? ExchangeVariantDescription);
