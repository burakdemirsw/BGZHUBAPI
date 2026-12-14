using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Order;
using Storefront.Application.DTOs.Payment;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Widget'ta sunulan ödeme yöntemleri: aktif ortak yöntemler (StorefrontPaymentMethods), eklenti için kapatılanlar
/// (StorefrontPaymentMethodMappings.IsEnabled = 0) çıkarılır. Dış sistem kodu eşlemede yoksa platformun varsayılanı alınır.
/// Kartla ödeme mağaza açmadıkça ve platform sitenin sepetine ürün taşımayı desteklemedikçe sunulmaz
/// (<see cref="IStorefrontOrderGateway.SupportsSiteCheckout"/>).
/// </summary>
public interface IStorefrontPaymentMethodService
{
    /// <summary>
    /// Sohbette sunulan yöntemler. Kapıda ödemenin üst limiti burada uygulanmaz (yöntemle birlikte döner); sepetin tutarına çağıran
    /// bakar.
    /// </summary>
    Task<IReadOnlyList<StorefrontPaymentMethodOption>> GetAvailableAsync(StorefrontWidget widget, CancellationToken cancellationToken = default);

    /// <summary>
    /// Mağazanın bu sitede açık bıraktığı, siparişi siteye sohbetten yazılan yöntemler (kartla ödeme dahil değildir); widget
    /// kaydedilmeden ve sipariş alma açılmadan önce de okunur.
    /// </summary>
    Task<IReadOnlyList<StorefrontGatewayPaymentMethod>> GetEnabledAsync(Guid companyId, Guid companyExtensionId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Sunulabilir ödeme yöntemi ve dış sistemdeki karşılığı (siparişi sitede verilen kartla ödemede 0). MaxOrderAmount ve FeeTiers yalnız kapıda ödemede dolu olur
/// (bkz. <see cref="StorefrontCashOnDeliverySettings"/>).
/// </summary>
public sealed record StorefrontPaymentMethodOption(
    string Code,
    string Name,
    bool IsCashOnDelivery,
    int ExternalPaymentType,
    int? ExternalPaymentOptionId,
    int? ExternalBankAccountId,
    decimal? MaxOrderAmount,
    IReadOnlyList<StorefrontPaymentFeeTier> FeeTiers);
