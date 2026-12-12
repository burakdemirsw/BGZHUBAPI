using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Widget'ta sunulan ödeme yöntemleri: aktif ortak yöntemler (StorefrontPaymentMethods), eklenti için kapatılanlar
/// (StorefrontPaymentMethodMappings.IsEnabled = 0) çıkarılır. Dış sistem kodu eşlemede yoksa platformun varsayılanı alınır.
/// </summary>
public interface IStorefrontPaymentMethodService
{
    Task<IReadOnlyList<StorefrontPaymentMethodOption>> GetAvailableAsync(StorefrontWidget widget, CancellationToken cancellationToken = default);
}

/// <summary>Sunulabilir ödeme yöntemi ve dış sistemdeki karşılığı.</summary>
public sealed record StorefrontPaymentMethodOption(
    string Code,
    string Name,
    bool IsCashOnDelivery,
    int ExternalPaymentType,
    int? ExternalPaymentOptionId,
    int? ExternalBankAccountId);
