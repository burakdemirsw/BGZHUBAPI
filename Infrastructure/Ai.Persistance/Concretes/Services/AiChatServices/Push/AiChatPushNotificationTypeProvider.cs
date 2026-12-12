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
            SortOrder: 1),
        new(AiChatPushTypes.ReportReceived,
            "Size rapor gönderildi",
            "Şirketinizden biri size mail ile özel rapor gönderdiğinde (elle ya da zamanlanmış). Yalnız raporun alıcısına gider.",
            AiChatPushTypes.ReportsMenuUrl,
            IsDefaultEnabled: true,
            SortOrder: 2),
        new(AiChatPushTypes.ReportSent,
            "Zamanladığınız rapor gönderildi",
            "Kurduğunuz otomatik gönderim çalışıp rapor alıcılarına ulaştığında. Yalnız zamanlamayı kuran kişiye gider.",
            AiChatPushTypes.ReportsMenuUrl,
            IsDefaultEnabled: true,
            SortOrder: 3),
        new(AiChatPushTypes.ReportFailed,
            "Zamanladığınız rapor gönderilemedi",
            "Rapor hazırlanamadığında ya da mail bir alıcıya ulaşmadığında. Yalnız zamanlamayı kuran kişiye gider.",
            AiChatPushTypes.ReportsMenuUrl,
            IsDefaultEnabled: true,
            SortOrder: 4)
    ];
}
