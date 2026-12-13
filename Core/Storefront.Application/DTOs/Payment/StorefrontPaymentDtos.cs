using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Payment;

/// <summary>
/// Panel: ödeme yönteminin widget'ın bağlı olduğu eklentideki karşılığı. ExternalPaymentType boşsa sipariş platformun
/// varsayılan koduyla (DefaultExternalPaymentType) gönderilir. RequiresAccount: yöntem mağazanın ödeme hesabını (PayTR)
/// ister; hesap kaydedilmediyse IsConfigured false'tur ve yöntem açılamaz.
/// </summary>
public record StorefrontPaymentMappingResponse(
    string Code,
    string Name,
    bool IsCashOnDelivery,
    bool IsEnabled,
    int? ExternalPaymentType,
    int? DefaultExternalPaymentType,
    int? ExternalPaymentOptionId,
    int? ExternalBankAccountId,
    bool RequiresAccount,
    bool IsConfigured);

/// <summary>Ödeme yöntemi eşlemelerini birlikte kaydeder; listede olmayan yöntem değişmez.</summary>
public record SaveStorefrontPaymentMappingsRequest(IReadOnlyList<SaveStorefrontPaymentMappingItem> Items);

/// <summary>Tek ödeme yönteminin ayarı. Kod alanları boş ya da 0 ise kullanılmaz (tipte varsayılan alınır).</summary>
public record SaveStorefrontPaymentMappingItem(
    string Code,
    bool IsEnabled,
    int? ExternalPaymentType,
    int? ExternalPaymentOptionId,
    int? ExternalBankAccountId);

/// <summary>
/// Panel: mağazanın PayTR hesabı. Parola ve gizli anahtar dönmez, yalnız kayıtlı olduğu (IsConfigured) bilinir. CallbackUrl
/// PayTR Mağaza Paneli'ndeki "Bildirim URL" alanına yazılacak adrestir.
/// </summary>
public record StorefrontPaymentAccountResponse(
    bool IsConfigured,
    string? MerchantId,
    bool IsTestMode,
    int MaxInstallment,
    string CallbackUrl,
    DateTime? UpdatedDate);

/// <summary>
/// Hesabı kaydeder. MerchantKey ve MerchantSalt boş gelirse kayıtlı değer korunur. MaxInstallment: 1 tek çekim, 2-12 en fazla
/// taksit, 0 mağazanın PayTR'deki sınırı.
/// </summary>
public record SaveStorefrontPaymentAccountRequest(
    string? MerchantId,
    string? MerchantKey,
    string? MerchantSalt,
    bool IsTestMode,
    int MaxInstallment)
{
    /// <summary>Anahtarlar loga yazılmasın.</summary>
    public override string ToString() => $"PayTR {MerchantId}";
}

/// <summary>PayTR formundan dönen ziyaretçiye gösterilen sayfa. ReturnUrl sohbetin açık olduğu sitedir.</summary>
public sealed record StorefrontPaymentReturn(string Status, string? ReturnUrl);
