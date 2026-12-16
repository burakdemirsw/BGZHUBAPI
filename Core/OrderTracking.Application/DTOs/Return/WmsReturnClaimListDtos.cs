using System;
using System.Collections.Generic;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// Personel ekranındaki İade Talepleri listesinin (/otp/claims) isteği: sayfa, arama ve süzgeçler. Boş süzgeç uygulanmaz.
/// Tarihler Türkiye günüdür ve talep tarihine uygulanır; iki gün de aralığa girer.
/// </summary>
/// <param name="SearchTerm">Talep no, sipariş no, müşteri adı ya da kargo takip no içinde geçen metin.</param>
/// <param name="StatusCode">dbo.WmsReturnClaimStatus kodu.</param>
/// <param name="HasPhoto">true: müşterinin fotoğraf eklediği talepler; false: fotoğrafsız talepler; null: hepsi.</param>
public sealed record WmsReturnClaimListRequest(
    Guid CompanyId,
    int PageNumber = 1,
    int PageSize = 10,
    string? SearchTerm = null,
    byte? StatusCode = null,
    string? ReturnReasonCode = null,
    string? AfterReturnActionCode = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    bool? HasPhoto = null);

/// <summary>İade Talepleri listesinin satırı.</summary>
/// <param name="PhotoUrls">Müşterinin talepte eklediği fotoğraflar (ürün sırasıyla); fotoğraf yoksa boş.</param>
public sealed record WmsReturnClaimRowResponse(
    Guid Id,
    Guid CompanyId,
    string ClaimNumber,
    string OrderNumber,
    string ExtensionCode,
    DateTime ClaimDate,
    byte StatusCode,
    string? ReturnReasonCode,
    string? AfterReturnActionCode,
    string? CustomerDescription,
    string? CargoReferenceId,
    string? CargoTrackingNumber,
    List<string> PhotoUrls);
