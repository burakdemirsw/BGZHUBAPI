using System.Collections.Generic;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Website;

/// <summary>
/// ikas siparişinin fatura ve kapanma durumu: satış özeti (AI Sohbet) ile fatura süzgeci (<see cref="IkasInvoiceStatuses"/>) aynı
/// tanımı kullanır, özetteki "faturasız" sayısı listedekiyle tutar.
/// </summary>
internal static class IkasOrderStates
{
    /// <summary>Ciroya sayılmayan, kapanmış sipariş durumları.</summary>
    private static readonly HashSet<OrderStatusEnum> ClosedStatuses =
    [
        OrderStatusEnum.DRAFT,
        OrderStatusEnum.CANCELLED,
        OrderStatusEnum.REFUNDED
    ];

    /// <summary>
    /// Siparişin faturası kesilmiş mi: faturayı kesen uygulama (e-fatura entegratörü) ikas'ta siparişe ekler (<c>addOrderInvoice</c>);
    /// faturasız siparişte liste boş ya da hiç gelmez.
    /// </summary>
    public static bool IsInvoiced(IkasOrder order) => order.Invoices is { Count: > 0 };

    /// <summary>Taslak, iptal, tamamı iade edilmiş ya da ödemesi başarısız / iade edilmiş sipariş: ciroya girmez, faturası beklenmez.</summary>
    public static bool IsClosed(IkasOrder order)
        => ClosedStatuses.Contains(order.Status)
            || order.OrderPaymentStatus is OrderPaymentStatusEnum.FAILED or OrderPaymentStatusEnum.REFUNDED;

    /// <summary>Siparişin fatura süzgecine uyup uymadığı; süzgeç tanınmıyorsa her sipariş uyar.</summary>
    public static bool Matches(IkasOrder order, string? invoiceStatus) => invoiceStatus switch
    {
        IkasInvoiceStatuses.Invoiced => IsInvoiced(order),
        IkasInvoiceStatuses.NotInvoiced => !IsInvoiced(order) && !IsClosed(order),
        _ => true
    };
}
