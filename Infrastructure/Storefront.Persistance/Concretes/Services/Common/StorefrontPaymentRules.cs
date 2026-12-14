using System;
using Application.DTOs.Billing;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>Ödeme yöntemlerinin ortak kuralları (sohbet, panel ve ödeme bildirimi aynı kuralları kullanır).</summary>
internal static class StorefrontPaymentRules
{
    public const int MaxErrorLength = 500;

    /// <summary>Yöntem mağazanın kendi ödeme hesabını (PayTR) ister.</summary>
    public static bool RequiresAccount(string code) => code == StorefrontCodes.PaymentMethods.CardOnline;

    /// <summary>Ayarı hiç kaydedilmemiş yöntem açık sayılır; hesap isteyen yöntem ise mağaza açana kadar kapalıdır.</summary>
    public static bool IsEnabled(string code, StorefrontPaymentMethodMapping? mapping) => mapping?.IsEnabled ?? !RequiresAccount(code);

    /// <summary>
    /// Yöntemin platformdaki kodu: mağaza kod girdiyse o (yalnız kod girilebilen platformda), yoksa platformun varsayılanı. Null ise
    /// yöntem platformda sunulamaz.
    /// </summary>
    public static int? ExternalType(IStorefrontOrderGateway gateway, string code, StorefrontPaymentMethodMapping? mapping)
        => gateway.UsesPlatformCodes && mapping is { ExternalPaymentType: > 0 }
            ? mapping.ExternalPaymentType
            : gateway.GetDefaultPaymentType(code);

    /// <summary>Yöntem platformda sunulabilir: varsayılan kodu var ya da mağaza kodunu girebilir.</summary>
    public static bool IsSupported(IStorefrontOrderGateway gateway, string code)
        => gateway.UsesPlatformCodes || gateway.GetDefaultPaymentType(code) is not null;

    /// <summary>PayTR formu yalnız TL ile açılır.</summary>
    public static bool SupportsCurrency(string code, string? currencyCode)
        => !RequiresAccount(code) || currencyCode is null || string.Equals(currencyCode, "TRY", StringComparison.OrdinalIgnoreCase);

    public static PayTrAccount ToPayTr(StorefrontPaymentAccount account)
        => new(account.MerchantId, account.MerchantKey, account.MerchantSalt, account.IsTestMode);

    /// <summary>Ödemenin PayTR'deki sipariş numarası (merchant_oid); yalnız harf ve rakam olabilir.</summary>
    public static string Reference(StorefrontPayment payment) => payment.Id.ToString("N");
}
