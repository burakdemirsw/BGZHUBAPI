using System.Collections.Generic;
using Application.DTOs.PushNotification;
using Application.Services;
using CartReminder.Application.DTOs;

namespace CartReminder.Persistance.Concretes.Services.Dispatch;

/// <summary>
/// Sepet Hatırlatma'nın bildirim tipleri. API açılırken dbo.PushNotificationTypes'a yazılır; şirket uygulamanın Ayarlar ekranındaki
/// Bildirimler bölümünden aç / kapatır.
/// </summary>
public sealed class CartReminderPushNotificationTypeProvider : IPushNotificationTypeProvider
{
    public string AppCode => CartReminderPushTypes.AppCode;

    public string AppName => "Sepet Hatırlatma";

    public int SortOrder => 32;

    public IReadOnlyList<PushNotificationTypeDefinition> Types { get; } =
    [
        new(CartReminderPushTypes.Failed,
            "Hatırlatmalar gönderilemiyor",
            "Siteden siparişler okunamadığında ya da SMS firması hatırlatmaları kabul etmediğinde. Her SMS için ayrı değil, toplu gelir.",
            CartReminderPushTypes.MessagesMenuUrl,
            IsDefaultEnabled: true,
            SortOrder: 1,
            PushNotificationParameterDefinition.Int(
                "En sık kaç saatte bir",
                "Sorun sürerse bildirim en fazla bu aralıkla tekrar gelir (1-24 saat).",
                CartReminderPushNotifier.DefaultIntervalHours, 1, 24),
            SupportsEmail: true)
    ];
}
