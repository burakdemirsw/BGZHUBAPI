using System;
using System.Collections.Generic;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>İade formunun müşteriye açık kuralları: hangi işlem sunulur, hangi nedende fotoğraf istenir.</summary>
/// <param name="IsExchangeEnabled">Şirket değişimi açtı ve siparişin sitesi ürün seçeneklerini verebiliyor.</param>
/// <param name="PhotoReasonCodes">Boşsa bütün nedenler.</param>
public sealed record WmsReturnClaimOptionsResponse(
    bool IsExchangeEnabled,
    bool IsGiftVoucherEnabled,
    int GiftVoucherBonusPercent,
    int GiftVoucherValidDays,
    bool IsPhotoEnabled,
    bool IsPhotoRequired,
    List<string> PhotoReasonCodes,
    int MaxPhotosPerLine);

/// <summary>İade formunun kurallarını okuma isteği.</summary>
public sealed record WmsReturnClaimOptionsRequest(Guid CompanyId, Guid ExtensionId);

/// <summary>Seçilen sipariş satırlarının değişim seçeneklerini okuma isteği.</summary>
public sealed record WmsExchangeOptionsRequest(Guid CompanyId, Guid ExtensionId, string OrderNo, List<string> LineIds);

/// <summary>Sipariş bağlantısıyla gelen müşterinin değişim seçenekleri isteği.</summary>
public sealed record WmsExchangeOptionsByLinkRequest(string Token, List<string> LineIds);

/// <summary>Bir sipariş satırının yerine istenebilecek beden / renkler; uygun seçenek kalmadıysa liste boştur.</summary>
public sealed record WmsExchangeLineOptionsResponse(string LineId, List<WmsExchangeVariantResponse> Variants);

/// <param name="MaxQuantity">Seçilebilecek en fazla adet (stok, siparişteki adetle sınırlı).</param>
/// <param name="IsSameVariant">Siparişteki ürünün aynısı (yenisi gönderilir).</param>
public sealed record WmsExchangeVariantResponse(
    string VariantId,
    string Description,
    int MaxQuantity,
    bool IsSameVariant,
    string? ImageUrl);

/// <summary>Müşterinin bir sipariş satırı için istediği beden / renk; henüz sitede doğrulanmamıştır.</summary>
public sealed record WmsExchangeSelectionRequest(string LineId, string? VariantId, int Quantity, string? ProductName);

/// <summary>Müşterinin bir sipariş satırı için seçtiği beden / renk; talep açılırken sitede doğrulanmıştır.</summary>
public sealed record WmsExchangeSelection(string VariantId, string Description);

/// <summary>Onaylanmış değişim talebi için sipariş açma isteği.</summary>
/// <param name="OrderNumber">
/// Siparişi mağaza sitenin kendi panelinden açtıysa numarası; doluysa sitede sipariş açılmaz, yalnız talebe yazılır.
/// </param>
public sealed record WmsReturnClaimExchangeOrderRequest(Guid CompanyId, string ClaimNumber, string? OrderNumber = null);

/// <param name="IsExisting">Bu talebin siparişi sitede zaten vardı; yenisi açılmadı.</param>
public sealed record WmsReturnClaimExchangeOrderResponse(string OrderNumber, DateTime OrderDate, bool IsExisting);

/// <summary>Onaylanmış talep için hediye çeki açma isteği.</summary>
/// <param name="Amount">Çekin tutarı; boşsa iade tutarı ve şirketin ek yüzdesinden hesaplanır.</param>
/// <param name="Code">Çeki mağaza sitenin kendi panelinden açtıysa kodu; doluysa sitede çek açılmaz, yalnız talebe yazılır.</param>
/// <param name="IsSendSms">Kod müşteriye SMS ile gönderilsin mi.</param>
public sealed record WmsReturnClaimGiftVoucherRequest(
    Guid CompanyId,
    string ClaimNumber,
    decimal? Amount = null,
    string? Code = null,
    bool IsSendSms = true);

/// <param name="ValidUntil">Son kullanma günü; mağazanın kendi açtığı çekte bilinmez, null döner.</param>
public sealed record WmsReturnClaimGiftVoucherResponse(
    string Code,
    decimal Amount,
    DateTime? ValidUntil,
    bool IsSmsSent,
    string? MaskedPhone,
    string? SmsError);

/// <summary>Talebin personel ekranındaki sonuç bilgileri: fotoğraflar, değişim siparişi ve hediye çeki.</summary>
/// <param name="ApprovalRuleName">Talebi kendiliğinden onaylayan kural; personel onayladıysa null.</param>
/// <param name="TotalAmount">İade edilen ürünlerin tutarı (KDV dahil); fiyatı tutulmamış eski talepte null.</param>
/// <param name="CanCreateExchangeOrder">Siparişin sitesinde değişim siparişi buradan açılabiliyor.</param>
/// <param name="CanCreateGiftVoucher">Siparişin sitesinde hediye çeki buradan açılabiliyor.</param>
/// <param name="SuggestedVoucherAmount">İade tutarı + şirketin ek yüzdesi.</param>
/// <param name="IsApprovedSmsEnabled">Şirket onay SMS'ini kapatmadı; kapalıysa karar penceresinde SMS seçeneği sunulmaz.</param>
/// <param name="IsRejectedSmsEnabled">Şirket ret SMS'ini kapatmadı.</param>
public sealed record WmsReturnClaimResolutionResponse(
    string? ApprovalRuleName,
    decimal? TotalAmount,
    bool CanCreateExchangeOrder,
    string? ExchangeOrderNumber,
    DateTime? ExchangeOrderDate,
    bool CanCreateGiftVoucher,
    decimal? SuggestedVoucherAmount,
    int GiftVoucherBonusPercent,
    string? GiftVoucherCode,
    decimal? GiftVoucherAmount,
    DateTime? GiftVoucherDate,
    bool IsApprovedSmsEnabled,
    bool IsRejectedSmsEnabled,
    List<WmsReturnClaimResolutionLineResponse> Lines);

/// <param name="ExchangeVariantDescription">Müşterinin yerine istediği beden / renk; değişim seçimi yoksa null.</param>
public sealed record WmsReturnClaimResolutionLineResponse(
    Guid LineId,
    string? ItemDescription,
    string? VariantDescription,
    decimal? UnitPrice,
    int Quantity,
    string? ExchangeVariantDescription,
    List<string> PhotoUrls);

/// <summary>Onaylanmış ama değişim siparişi ya da hediye çeki henüz açılmamış talep.</summary>
/// <param name="ActionCode">Müşterinin istediği işlem (EXCHANGE ya da GIFTCARD).</param>
public sealed record WmsReturnClaimPendingActionResponse(
    Guid ClaimId,
    string ClaimNumber,
    string OrderNumber,
    string ActionCode,
    DateTime? DecidedDate);

/// <summary>Şirketin bekleyen değişim siparişlerini ve hediye çeklerini okuma isteği.</summary>
public sealed record WmsReturnClaimPendingActionRequest(Guid CompanyId);

/// <summary>Talebin sonuç bilgilerini okuma isteği.</summary>
public sealed record WmsReturnClaimResolutionRequest(Guid CompanyId, string ClaimNumber);
