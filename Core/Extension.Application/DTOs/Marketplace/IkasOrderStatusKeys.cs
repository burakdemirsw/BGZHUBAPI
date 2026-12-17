using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// ikas siparişinin durumu tek kodda. ikas durumu üç alanda tutar: sipariş durumu (<c>status</c>) iptal / iade / taslağı, paket
/// durumu (<c>orderPackageStatus</c>) gönderim aşamasını, ödeme durumu (<c>orderPaymentStatus</c>) paranın alındığını söyler.
/// Sipariş Takip ve Web Sitesi AI Asistanı aynı kodu okur.
/// </summary>
public static class IkasOrderStatusKeys
{
    /// <summary>Hazırlanmadı ve parası alınmadı: havale bekleniyor ya da kapıda ödenecek. ikas'ta karşılığı olan bir kod değildir.</summary>
    public const string WaitingPayment = "WAITING_PAYMENT";
    public const string Unfulfilled = "UNFULFILLED";
    public const string ReadyForShipment = nameof(OrderPackageFulfillStatusEnum.READY_FOR_SHIPMENT);
    public const string ReadyForPickUp = nameof(OrderPackageFulfillStatusEnum.READY_FOR_PICK_UP);
    public const string CancelRequested = nameof(OrderPackageFulfillStatusEnum.CANCEL_REQUESTED);
    public const string Cancelled = nameof(OrderStatusEnum.CANCELLED);
    public const string Refunded = nameof(OrderStatusEnum.REFUNDED);

    public static string Resolve(IkasOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);

        // Bir kısmı iptal edilmiş siparişin kalanı paketinin durumundadır; diğer sipariş durumları (iptal, iade, taslak) öne geçer.
        if (order.Status is not (OrderStatusEnum.CREATED or OrderStatusEnum.PARTIALLY_CANCELLED))
            return order.Status.ToString();

        var package = order.OrderPackageStatus?.Trim().ToUpperInvariant();
        if (!string.IsNullOrEmpty(package) && package != Unfulfilled)
            return package;

        return order.OrderPaymentStatus is OrderPaymentStatusEnum.WAITING or OrderPaymentStatusEnum.FAILED ? WaitingPayment : Unfulfilled;
    }
}
