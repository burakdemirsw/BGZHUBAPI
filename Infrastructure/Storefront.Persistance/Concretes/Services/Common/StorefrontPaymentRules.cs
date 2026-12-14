using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>Ödeme yöntemlerinin ortak kuralları (sohbet ve panel aynı kuralları kullanır).</summary>
internal static class StorefrontPaymentRules
{
    /// <summary>
    /// Kartla ödeme: ürünler sitenin sepetine eklenir, sipariş sitenin kendi ödeme sayfasında verilir. Sohbette sipariş özeti ve onayı
    /// yoktur, siteye sohbetten sipariş yazılmaz.
    /// </summary>
    public static bool IsSiteCheckout(string? code) => code == StorefrontCodes.PaymentMethods.CardOnline;

    /// <summary>Ayarı hiç kaydedilmemiş yöntem açık sayılır; kartla ödeme ise mağaza açana kadar kapalıdır.</summary>
    public static bool IsEnabled(string code, StorefrontPaymentMethodMapping? mapping) => mapping?.IsEnabled ?? !IsSiteCheckout(code);

    /// <summary>
    /// Yöntemin platformdaki kodu: mağaza kod girdiyse o (yalnız kod girilebilen platformda), yoksa platformun varsayılanı; siparişi
    /// sitede verilen kartla ödemede 0. Null ise yöntem platformda sunulamaz.
    /// </summary>
    public static int? ExternalType(IStorefrontOrderGateway gateway, string code, StorefrontPaymentMethodMapping? mapping)
    {
        if (IsSiteCheckout(code))
            return gateway.SupportsSiteCheckout ? 0 : null;
        return gateway.UsesPlatformCodes && mapping is { ExternalPaymentType: > 0 }
            ? mapping.ExternalPaymentType
            : gateway.GetDefaultPaymentType(code);
    }

    /// <summary>Yöntem platformda sunulabilir: varsayılan kodu var ya da mağaza kodunu girebilir; kartla ödemede sitenin sepetine ürün eklenebiliyor.</summary>
    public static bool IsSupported(IStorefrontOrderGateway gateway, string code)
        => IsSiteCheckout(code)
            ? gateway.SupportsSiteCheckout
            : gateway.UsesPlatformCodes || gateway.GetDefaultPaymentType(code) is not null;

    /// <summary>Sohbette alınmış eski kart ödemesinin PayTR'deki sipariş numarası (merchant_oid).</summary>
    public static string Reference(StorefrontPayment payment) => payment.Id.ToString("N");
}
