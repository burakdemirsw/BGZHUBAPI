using System;
using System.Collections.Generic;

namespace Wms.Application.DTOs.Return;

/// <summary>
/// İade talebinin tüm detayı: belge başlığı, kod açıklamaları, kargo bilgisi ve ürün satırları.
/// Kod alanlarının yanındaki <c>*Name</c> alanları şirketin kod tablolarından (TR) okunur.
/// </summary>
public sealed record WmsReturnClaimDetailResponse(
    Guid Id,
    string ClaimNumber,
    DateTime ClaimDate,
    string OrderNumber,
    string ExtensionCode,
    byte SyncSource,
    byte StatusCode,
    string? StatusName,
    string? ReturnReasonCode,
    string? ReturnReasonName,
    string? AfterReturnActionCode,
    string? AfterReturnActionName,
    string? CustomerNote,
    string? Iban,
    string? IbanAccountDescription,
    string? CustomerDescription,
    Guid? CargoExtensionId,
    string? CargoExtensionCode,
    string? CargoCompanyName,
    string? CargoCustomerNo,
    string? CargoAccountTitle,
    string? CargoReferenceId,
    string? CargoTrackingNumber,
    DateTime? ReceivedDate,
    string? Note,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    List<WmsReturnClaimDetailLineResponse> Items);
