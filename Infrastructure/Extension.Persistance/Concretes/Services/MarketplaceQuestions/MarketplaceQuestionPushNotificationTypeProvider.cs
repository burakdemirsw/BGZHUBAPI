using System.Collections.Generic;
using Application.DTOs.PushNotification;
using Application.Services;
using Extension.Application.DTOs.MarketplaceQuestions;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>
/// Soru &amp; Cevap Merkezi'nin bildirim tipleri. API açılırken dbo.PushNotificationTypes'a yazılır; şirket Bildirim
/// Ayarları'ndan aç / kapatır. Bildirimi soruların menüsüne yetkili kullanıcılar alır.
/// </summary>
public sealed class MarketplaceQuestionPushNotificationTypeProvider : IPushNotificationTypeProvider
{
    public string AppCode => MarketplaceQuestionPushTypes.AppCode;

    public string AppName => "Soru & Cevap Merkezi";

    public int SortOrder => 10;

    public IReadOnlyList<PushNotificationTypeDefinition> Types { get; } =
    [
        new(MarketplaceQuestionPushTypes.NewQuestion,
            "Yeni soru geldi",
            "Pazaryerinden yeni bir müşteri sorusu geldiğinde.",
            MarketplaceQuestionPushTypes.MenuUrl,
            IsDefaultEnabled: true,
            SortOrder: 1,
            PushNotificationParameterDefinition.Bool(
                "Otomatik cevaplanan pazaryerlerinde gönderme",
                "Otomatik cevaplaması açık pazaryerlerinin sorularında bildirim gelmez; AI cevabı gönderince \"AI soruyu cevapladı\", göndermezse \"AI cevabı kontrol bekliyor\" bildirimi gelir.",
                true)),
        new(MarketplaceQuestionPushTypes.AiAnswered,
            "AI soruyu cevapladı",
            "Otomatik cevaplama bir sorunun cevabını müşteriye gönderdiğinde; bildirimde soru ve AI'ın verdiği cevap yazar.",
            MarketplaceQuestionPushTypes.MenuUrl,
            IsDefaultEnabled: true,
            SortOrder: 2),
        new(MarketplaceQuestionPushTypes.AiHeld,
            "AI cevabı kontrol bekliyor",
            "Otomatik cevaplama bir soruyu göndermeyip kontrolünüze bıraktığında (AI emin olmadığında ya da cevap üretemediğinde).",
            MarketplaceQuestionPushTypes.MenuUrl,
            IsDefaultEnabled: true,
            SortOrder: 3),
        new(MarketplaceQuestionPushTypes.Deadline,
            "Sorunun süresi dolmak üzere",
            "Cevaplanmamış bir sorunun cevap süresi dolmak üzereyken.",
            MarketplaceQuestionPushTypes.MenuUrl,
            IsDefaultEnabled: true,
            SortOrder: 4,
            PushNotificationParameterDefinition.Int(
                "Kaç saat kala",
                "Süresinin dolmasına bu kadar saat ya da daha az kalan sorular için bildirim gelir (1-24 saat).",
                3, 1, 24))
    ];
}
