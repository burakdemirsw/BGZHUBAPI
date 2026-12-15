using System;
using System.Collections.Generic;
using System.Linq;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// Şirketin iade kuralları (Sipariş Takip &amp; İade → Ayarlar → Değişim, Fotoğraf, Hediye Çeki, Otomatik Onay). Kaydı olmayan şirkette hepsi kapalıdır
/// (<see cref="Default"/>).
/// </summary>
/// <param name="IsExchangeEnabled">Değişim isteyen müşteri yerine istediği bedeni / rengi seçer.</param>
/// <param name="IsPhotoEnabled">Müşteri ürünün fotoğrafını ekleyebilir.</param>
/// <param name="IsPhotoRequired">Fotoğraf istenen nedenlerde fotoğrafsız talep açılamaz.</param>
/// <param name="PhotoReasonCodes">Fotoğraf istenen iade nedenleri; boşsa hepsi.</param>
/// <param name="IsGiftVoucherEnabled">Para iadesi yerine hediye çeki, ödeme tipinden bağımsız olarak her siparişte sunulur.</param>
/// <param name="GiftVoucherBonusPercent">Çeke iade tutarının üstüne eklenecek yüzde.</param>
/// <param name="GiftVoucherValidDays">Çekin geçerli olduğu gün sayısı.</param>
/// <param name="IsAutoApprovalEnabled">Kurallardan birine uyan talep kendiliğinden onaylanır.</param>
public sealed record WmsReturnClaimPolicyDto(
    bool IsExchangeEnabled,
    bool IsPhotoEnabled,
    bool IsPhotoRequired,
    List<string> PhotoReasonCodes,
    bool IsGiftVoucherEnabled,
    int GiftVoucherBonusPercent,
    int GiftVoucherValidDays,
    bool IsAutoApprovalEnabled,
    List<WmsReturnClaimAutoApprovalRuleDto> Rules)
{
    public const int DefaultGiftVoucherValidDays = 180;

    public static WmsReturnClaimPolicyDto Default =>
        new(false, false, false, [], false, 0, DefaultGiftVoucherValidDays, false, []);

    /// <summary>Bu nedenle iade edilen üründen fotoğraf istenir mi.</summary>
    public bool IsPhotoReason(string? reasonCode) =>
        IsPhotoEnabled && (PhotoReasonCodes.Count == 0
            || (reasonCode is not null && PhotoReasonCodes.Contains(reasonCode, StringComparer.OrdinalIgnoreCase)));
}

/// <summary>Otomatik onay kuralı. Verilmeyen koşul "fark etmez" demektir; talep verilen koşulların hepsine uymalıdır.</summary>
/// <param name="Id">Yeni kuralda boş.</param>
/// <param name="ReasonCodes">Talebin bütün ürünlerinin nedeni bu listede olmalı; boşsa bütün nedenler.</param>
/// <param name="ActionCodes">Müşterinin istediği işlem (REFUND, BANK, EXCHANGE, GIFTCARD); boşsa hepsi.</param>
/// <param name="MaxOrderAgeDays">Sipariş tarihinden itibaren en çok bu kadar gün geçmiş olmalı.</param>
/// <param name="MaxAmount">Talebin toplam tutarı en çok bu kadar olmalı (KDV dahil).</param>
public sealed record WmsReturnClaimAutoApprovalRuleDto(
    Guid? Id,
    string Name,
    List<string> ReasonCodes,
    List<string> ActionCodes,
    int? MaxOrderAgeDays,
    decimal? MaxAmount,
    bool IsActive);

/// <summary>Şirketin iade kurallarını okuma isteği.</summary>
public sealed record WmsReturnClaimPolicyRequest(Guid CompanyId);

/// <summary>İade kurallarının tamamını kaydeder; listede olmayan otomatik onay kuralı silinir.</summary>
public sealed record SaveWmsReturnClaimPolicyRequest(Guid CompanyId, WmsReturnClaimPolicyDto Policy);
