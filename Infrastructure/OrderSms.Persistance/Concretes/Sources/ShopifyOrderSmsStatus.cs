using System;
using System.Collections.Generic;
using System.Linq;
using Extension.Application.DTOs.Marketplace;
using Keys = Extension.Application.DTOs.Marketplace.ShopifyOrderStatusKeys;

namespace OrderSms.Persistance.Concretes.Sources;

/// <summary>
/// Shopify siparişinin SMS'teki durumu (dbo.OrderSmsProviderStatuses.StatusCode, ProviderCode = shopify). Shopify durumu ayrı alanlarda
/// tutar (iptal, ödeme, gönderim); tek koda ortak kural <see cref="ShopifyOrderStatusKeys"/> indirir, Sipariş Takip ve Web Sitesi AI
/// Asistanı da onu kullanır. SMS için iki fark vardır:
/// <list type="bullet">
/// <item>Kapıda ödemeli sipariş ödeme bekliyor sayılmaz (para teslimatta alınır): "Sipariş Alındı" olur, "Ödeme Bekliyor" SMS'i
/// yalnız havale / EFT gibi ödemesi beklenen siparişe gider.</item>
/// <item>Beklemedeki (ON_HOLD) ve ileri tarihli (SCHEDULED) sipariş henüz hazırlanmamıştır, "Sipariş Alındı" sayılır. İptal ya da tam
/// iade olmadan stoğa geri alınan (RESTOCKED) siparişin SMS durumu yoktur.</item>
/// </list>
/// Sipariş okuyucusu ve bildirim işleyicisi bu tek kuralı kullanır.
/// </summary>
internal static class ShopifyOrderSmsStatus
{
    private const string Restocked = "RESTOCKED";

    /// <summary>Kapıda ödeme yönteminin adında geçenler (Shopify'ın "Cash on Delivery (COD)"u ve mağazanın kendi adlandırdığı yöntemler).</summary>
    private static readonly string[] CashOnDeliveryWords = ["cash on delivery", "(cod)", "kapıda", "kapida"];

    /// <summary>SMS durumu; siparişin SMS'i ilgilendiren durumu yoksa null.</summary>
    public static string? Resolve(ShopifySiteOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);

        return Keys.Resolve(order) switch
        {
            Keys.WaitingPayment when IsCashOnDelivery(order.PaymentNames) => Keys.Unfulfilled,
            Keys.OnHold or Keys.Scheduled => Keys.Unfulfilled,
            Restocked => null,
            var status => status,
        };
    }

    private static bool IsCashOnDelivery(IEnumerable<string> paymentNames)
        => paymentNames.Any(name => CashOnDeliveryWords.Any(word => name.Contains(word, StringComparison.OrdinalIgnoreCase)));
}
