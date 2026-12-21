using Storefront.Domain.Entities;
using OrderVerifyMethods = Domain.Enums.OrderVerifyMethods;

namespace Storefront.Persistance.Concretes.Services.OrderStatus;

/// <summary>
/// "Siparişim nerede?" kartında ziyaretçinin siparişine hangi yolla ulaşacağı (StorefrontWidget.OrderStatusVerifyMethod): SMS kodu,
/// sipariş numarası + siparişteki telefon ya da ikisi. SMS terminali seçilmemişse SMS yolu yoktur.
/// </summary>
public static class StorefrontOrderVerifyRules
{
    public static bool AllowsSms(StorefrontWidget widget)
        => OrderVerifyMethods.AllowsSms(Setting(widget)) && widget.OrderStatusSmsCompanyExtensionId is not null;

    public static bool AllowsPhone(StorefrontWidget widget) => OrderVerifyMethods.AllowsPhone(Setting(widget));

    /// <summary>Kartın sunduğu yol (OrderVerifyMethods); ayar "ikisi" olsa da terminal yoksa yalnız telefondur.</summary>
    public static string CardMethod(StorefrontWidget widget) => (AllowsSms(widget), AllowsPhone(widget)) switch
    {
        (true, true) => OrderVerifyMethods.Both,
        (false, true) => OrderVerifyMethods.Phone,
        _ => OrderVerifyMethods.Sms,
    };

    private static string Setting(StorefrontWidget widget)
        => OrderVerifyMethods.Normalize(widget.OrderStatusVerifyMethod) ?? OrderVerifyMethods.Sms;
}
