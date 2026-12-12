using System.Collections.Generic;
using Ai.Application.DTOs.Chat;
using Application.DTOs.PushNotification;
using Application.Services;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Push;

/// <summary>
/// AI Sohbet'in bildirim tipleri. API açılırken dbo.PushNotificationTypes'a yazılır; şirket Bildirim Ayarları'ndan
/// aç / kapatır.
/// </summary>
public sealed class AiChatPushNotificationTypeProvider : IPushNotificationTypeProvider
{
    public string AppCode => AiChatPushTypes.AppCode;

    public string AppName => "AI Sohbet";

    public int SortOrder => 5;

    public IReadOnlyList<PushNotificationTypeDefinition> Types { get; } =
    [
        new(AiChatPushTypes.AnswerReady,
            "Cevabınız hazır",
            "Sorduğunuz sorunun cevabı geldiğinde sohbet ekranınızda açık değilse (uygulamayı kapattıysanız ya da başka ekrana geçtiyseniz). Yalnız soruyu soran kişiye gider.",
            AiChatPushTypes.MenuUrl,
            IsDefaultEnabled: true,
            SortOrder: 1)
    ];
}
