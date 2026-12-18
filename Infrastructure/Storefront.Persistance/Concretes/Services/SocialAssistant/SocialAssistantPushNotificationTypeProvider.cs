using System.Collections.Generic;
using Application.DTOs.PushNotification;
using Application.Services;
using Storefront.Application.DTOs.SocialAssistant;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Sosyal Medya AI Asistanı'nın bildirim tipleri. API açılırken dbo.PushNotificationTypes'a yazılır; şirket uygulamanın
/// Ayarlar → Bildirimler bölümünden aç / kapatır. Bildirimi Sohbetler'e yetkili kullanıcılar alır.
/// </summary>
public sealed class SocialAssistantPushNotificationTypeProvider : IPushNotificationTypeProvider
{
    public string AppCode => SocialAssistantPushTypes.AppCode;

    public string AppName => "Sosyal Medya AI Asistanı";

    public int SortOrder => 45;

    public IReadOnlyList<PushNotificationTypeDefinition> Types { get; } =
    [
        new(SocialAssistantPushTypes.OperatorRequested,
            "Müşteri yetkili bekliyor",
            "Müşteri Instagram'dan bir yetkiliyle görüşmek istediğinde ya da asistan konuyu çözemediğinde gelir; asistan o konuşmaya yazmayı bırakır. Konu bildirimde yazar, cevabınızı Sohbetler'den yazarsınız. Asistanın konuşmayı hiç bırakmamasını Ayarlar → Genel'den seçersiniz.",
            SocialAssistantPushTypes.ConversationsUrl,
            IsDefaultEnabled: true,
            SortOrder: 0,
            SupportsEmail: true),
    ];
}
