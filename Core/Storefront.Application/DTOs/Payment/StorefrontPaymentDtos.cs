using System.Collections.Generic;

namespace Storefront.Application.DTOs.Payment;

/// <summary>
/// Panel: ödeme yönteminin widget'ın bağlı olduğu eklentideki karşılığı. ExternalPaymentType boşsa sipariş platformun
/// varsayılan koduyla (DefaultExternalPaymentType) gönderilir.
/// </summary>
public record StorefrontPaymentMappingResponse(
    string Code,
    string Name,
    bool IsCashOnDelivery,
    bool IsEnabled,
    int? ExternalPaymentType,
    int? DefaultExternalPaymentType,
    int? ExternalPaymentOptionId,
    int? ExternalBankAccountId);

/// <summary>Ödeme yöntemi eşlemelerini birlikte kaydeder; listede olmayan yöntem değişmez.</summary>
public record SaveStorefrontPaymentMappingsRequest(IReadOnlyList<SaveStorefrontPaymentMappingItem> Items);

/// <summary>Tek ödeme yönteminin ayarı. Kod alanları boş ya da 0 ise kullanılmaz (tipte varsayılan alınır).</summary>
public record SaveStorefrontPaymentMappingItem(
    string Code,
    bool IsEnabled,
    int? ExternalPaymentType,
    int? ExternalPaymentOptionId,
    int? ExternalBankAccountId);
