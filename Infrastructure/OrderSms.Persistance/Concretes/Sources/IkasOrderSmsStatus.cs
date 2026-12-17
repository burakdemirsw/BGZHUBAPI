using System;
using System.Collections.Generic;

namespace OrderSms.Persistance.Concretes.Sources;

/// <summary>
/// ikas siparişinin SMS'teki durumu (dbo.OrderSmsProviderStatuses.StatusCode, ProviderCode = ikas). ikas'ta iki durum vardır: siparişin
/// durumu (<c>status</c>: CREATED, CANCELLED, REFUNDED …) ve gönderim aşamasını taşıyan paket durumu (<c>orderPackageStatus</c>:
/// UNFULFILLED, FULFILLED, DELIVERED, iptal / iade talepleri …). SMS durumu paket durumudur; tamamen iptal ya da iade edilen
/// siparişte paket durumu geride kalabileceği için siparişin durumu geçerlidir. Ödemesi beklenen (havale) ve henüz hazırlanmayan
/// sipariş <see cref="WaitingPayment"/> olur (Ticimax'teki "Ödeme Bekliyor"). Ödemesi tamamlanmamış taslak siparişin durumu yoktur
/// (SMS gitmez). Sipariş okuyucusu ve bildirim işleyicisi bu tek kuralı kullanır.
/// </summary>
internal static class IkasOrderSmsStatus
{
    /// <summary>ikas'ın kendi durumu değil: paket hazırlanmamış, ödeme bekleniyor (havale / EFT).</summary>
    public const string WaitingPayment = "WAITING_PAYMENT";

    private const string Unfulfilled = "UNFULFILLED";

    /// <summary>Paket durumundan önce gelen sipariş durumları.</summary>
    private static readonly HashSet<string> OrderLevelStatuses = new(StringComparer.OrdinalIgnoreCase) { "CANCELLED", "REFUNDED" };

    /// <summary>Henüz sipariş sayılmayan durumlar: ödeme tamamlanmadı ya da ek satış teklifi bekleniyor.</summary>
    private static readonly HashSet<string> NotPlacedStatuses = new(StringComparer.OrdinalIgnoreCase) { "DRAFT", "WAITING_UPSELL_ACTION" };

    /// <summary>Ödemenin beklendiği ödeme durumları.</summary>
    private static readonly HashSet<string> WaitingPaymentStatuses = new(StringComparer.OrdinalIgnoreCase) { "WAITING" };

    /// <summary>SMS durumu; sipariş henüz verilmemişse ya da durum okunamazsa null.</summary>
    /// <param name="orderStatus">Siparişin durumu (<c>status</c>).</param>
    /// <param name="packageStatus">Paket durumu (<c>orderPackageStatus</c>).</param>
    /// <param name="paymentStatus">Ödeme durumu (<c>orderPaymentStatus</c>).</param>
    public static string? Resolve(string? orderStatus, string? packageStatus, string? paymentStatus)
    {
        var order = Normalize(orderStatus);
        if (order is null || NotPlacedStatuses.Contains(order))
            return null;
        if (OrderLevelStatuses.Contains(order))
            return order;

        var package = Normalize(packageStatus) ?? Unfulfilled;
        return package == Unfulfilled && Normalize(paymentStatus) is { } payment && WaitingPaymentStatuses.Contains(payment)
            ? WaitingPayment
            : package;
    }

    private static string? Normalize(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToUpperInvariant();
}
