using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Payment;

/// <summary>
/// Panel: ödeme yönteminin widget'ın bağlı olduğu eklentideki karşılığı. ExternalPaymentType boşsa sipariş platformun
/// varsayılan koduyla (DefaultExternalPaymentType) gönderilir. RequiresAccount: yöntem mağazanın ödeme hesabını (PayTR)
/// ister; hesap kaydedilmediyse IsConfigured false'tur ve yöntem açılamaz. CashOnDelivery yalnız kapıda ödemede doludur.
/// UsesPlatformCode: yönteme sitenin sayısal kodu girilebilir; false ise yöntem sitede türüyle bulunur, kod sorulmaz.
/// IsOrderEnabled: sohbetten sipariş alınıyor; kapalıyken açık yöntemler de müşteriye sunulmaz.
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
    bool IsConfigured,
    StorefrontCashOnDeliverySettings? CashOnDelivery,
    bool UsesPlatformCode,
    bool IsOrderEnabled);

/// <summary>
/// Kapıda ödemenin üst limiti ve ücret aralıkları. MaxOrderAmount: yöntemin sunulduğu en yüksek sepet tutarı (dahil), null sınır
/// yok. Aralıklar küçükten büyüğedir ve birbirine bitişiktir; hiçbirine girmeyen tutardan ücret alınmaz.
/// </summary>
public record StorefrontCashOnDeliverySettings(decimal? MaxOrderAmount, IReadOnlyList<StorefrontPaymentFeeTier> FeeTiers);

/// <summary>
/// Sepet tutarı MinAmount ile MaxAmount arasındaysa (ikisi de dahil) siparişe Fee eklenir. İki aralığın ortak sınırındaki tutar
/// alttaki aralığındır: 0-900 ve 900-1.885'te 900 TL ilk aralığa girer.
/// </summary>
public record StorefrontPaymentFeeTier(decimal MinAmount, decimal MaxAmount, decimal Fee);

/// <summary>Ödeme yöntemi eşlemelerini birlikte kaydeder; listede olmayan yöntem değişmez.</summary>
public record SaveStorefrontPaymentMappingsRequest(IReadOnlyList<SaveStorefrontPaymentMappingItem> Items);

/// <summary>
/// Tek ödeme yönteminin ayarı. Kod alanları boş ya da 0 ise kullanılmaz (tipte varsayılan alınır). CashOnDelivery null ise kayıtlı
/// limit ve ücretler değişmez; kapıda ödeme olmayan yöntemde kullanılmaz.
/// </summary>
public record SaveStorefrontPaymentMappingItem(
    string Code,
    bool IsEnabled,
    int? ExternalPaymentType,
    int? ExternalPaymentOptionId,
    int? ExternalBankAccountId,
    StorefrontCashOnDeliverySettings? CashOnDelivery = null);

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
