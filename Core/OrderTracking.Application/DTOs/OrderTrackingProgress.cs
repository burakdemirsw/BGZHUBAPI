namespace OrderTracking.Application.DTOs;

/// <summary>
/// Siparişin müşteri sayfasında gösterilen aşaması (<see cref="OrderTrackingDetailResponse.Progress"/>): alındı → hazırlanıyor →
/// kargoda → teslim edildi. Sağlayıcının durumundan (<see cref="OrderTrackingOrderState"/>) ve kargo takip numarasından çıkar;
/// iptal, iade edilmiş ya da iade talebi alınmış siparişte aşama yoktur (null).
/// </summary>
public static class OrderTrackingProgress
{
    public const string Received = "received";
    public const string Preparing = "preparing";
    public const string Shipped = "shipped";
    public const string Delivered = "delivered";

    public static string? From(OrderTrackingProviderOrder order) => order.State switch
    {
        OrderTrackingOrderState.Received => Received,
        OrderTrackingOrderState.InProgress => string.IsNullOrWhiteSpace(order.CargoTrackingNumber) ? Preparing : Shipped,
        OrderTrackingOrderState.Delivered => Delivered,
        _ => null
    };
}
