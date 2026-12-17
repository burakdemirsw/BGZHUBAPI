using System.Collections.Generic;
using Application.DTOs.PushNotification;
using Application.Services;
using OrderTracking.Application.DTOs.Return;

namespace OrderTracking.Persistance.Concretes.Services.Return;

/// <summary>
/// Sipariş Takip &amp; İade'nin bildirim tipleri. API açılırken dbo.PushNotificationTypes'a yazılır; şirket Bildirim
/// Ayarları'ndan aç / kapatır, isterse mail olarak da alır. Bildirimi İade Talepleri menüsüne yetkili kullanıcılar alır.
/// </summary>
public sealed class OrderTrackingPushNotificationTypeProvider : IPushNotificationTypeProvider
{
    public string AppCode => OrderTrackingPushTypes.AppCode;

    public string AppName => "Sipariş Takip & İade";

    public int SortOrder => 20;

    public IReadOnlyList<PushNotificationTypeDefinition> Types { get; } =
    [
        new(OrderTrackingPushTypes.NewClaim,
            "Yeni iade talebi geldi",
            "Müşteri sitenizden iade talebi açtığında. İade kargosu açılamadıysa ya da müşteriye SMS gidemediyse bildirimde yazar.",
            OrderTrackingPushTypes.ClaimsMenuUrl,
            IsDefaultEnabled: true,
            SortOrder: 1,
            SupportsEmail: true)
    ];
}
