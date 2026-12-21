using System;

namespace OrderTracking.Application.DTOs;

/// <summary>
/// SMS kodu yerine telefonla doğrulama: müşterinin sipariş takip ekranında yazdığı telefon numarası, doğrulanacak siparişle
/// birlikte. Numara siparişin teslimat telefonuyla (doğrulama SMS'inin gittiği numara) karşılaştırılır.
/// </summary>
public sealed record VerifyOrderTrackingPhoneRequest(
    Guid CompanyId,
    Guid ExtensionId,
    string OrderNo,
    string Phone);
