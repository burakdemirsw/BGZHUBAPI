using System;
using System.Collections.Generic;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// İade talebinin tüm detayı: belge başlığı, kod açıklamaları, kargo bilgisi ve ürün satırları.
/// Kod alanlarının yanındaki <c>*Name</c> alanları şirketin kod tablolarından (TR) okunur.
/// Müşteriye açık uçlardan da döner: hediye çekinin kodu burada yer almaz, personel onu
/// <see cref="WmsReturnClaimResolutionResponse"/> ile görür. Müşteriye açık uçlarda IBAN ve hesap sahibi de boştur.
/// </summary>
/// <param name="ExchangeOrderNumber">Talebin değişim siparişi; açılmadıysa null.</param>
/// <param name="GiftVoucherDate">İade karşılığı hediye çekinin açıldığı an; açılmadıysa null.</param>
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
    List<WmsReturnClaimDetailLineResponse> Items,
    string? ExchangeOrderNumber,
    DateTime? GiftVoucherDate);
