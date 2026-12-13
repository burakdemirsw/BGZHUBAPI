using System.Collections.Generic;
using Application.DTOs.PushNotification;
using Application.Services;
using OrderSms.Application.DTOs;

namespace OrderSms.Persistance.Concretes.Services.Dispatch;

/// <summary>
/// E-Ticaret SMS'in bildirim tipleri. API açılırken dbo.PushNotificationTypes'a yazılır; şirket Bildirim Ayarları'ndan
/// aç / kapatır. Bildirimi, bildirimin açtığı ekranın menüsüne yetkili kullanıcılar alır.
/// </summary>
public sealed class OrderSmsPushNotificationTypeProvider : IPushNotificationTypeProvider
{
    public string AppCode => OrderSmsPushTypes.AppCode;

    public string AppName => "E-Ticaret SMS";

    public int SortOrder => 30;

    public IReadOnlyList<PushNotificationTypeDefinition> Types { get; } =
    [
        new(OrderSmsPushTypes.SourceFailed,
            "Siteden sipariş okunamıyor",
            "E-ticaret sitenizden siparişler okunamadığında; bu sırada müşterilere SMS gitmez. Yalnız sorun ilk başladığında gelir, düzelene kadar tekrar etmez.",
            OrderSmsPushTypes.SettingsMenuUrl,
            IsDefaultEnabled: true,
            SortOrder: 1),
        new(OrderSmsPushTypes.SendFailed,
            "SMS'ler gönderilemiyor",
            "SMS'ler bütün denemelere rağmen gönderilemediğinde ya da SMS ayarı eksik olduğunda (ör. onaylı gönderici adı yok). Her SMS için ayrı değil, toplu gelir.",
            OrderSmsPushTypes.MessagesMenuUrl,
            IsDefaultEnabled: true,
            SortOrder: 2,
            PushNotificationParameterDefinition.Int(
                "En sık kaç saatte bir",
                "Sorun sürerse bildirim en fazla bu aralıkla tekrar gelir (1-24 saat).",
                3, 1, 24)),
        new(OrderSmsPushTypes.StatusChanged,
            "Yeni sipariş ve durum değişikliği",
            "Sitenizde yeni sipariş oluştuğunda ve bir siparişin durumu değiştiğinde (ör. Kargoya Verildi); o durum için müşteriye SMS gitmese de gelir. Aynı siparişin yeni bildirimi öncekinin yerine geçer. Siparişiniz çoksa sık bildirim gelir.",
            OrderSmsPushTypes.MessagesMenuUrl,
            IsDefaultEnabled: true,
            SortOrder: 3)
    ];
}
