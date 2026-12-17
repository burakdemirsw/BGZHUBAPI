using System.Collections.Generic;
using Application.DTOs.PushNotification;
using Application.Services;
using Storefront.Application.DTOs.Order;

namespace Storefront.Persistance.Concretes.Services.Push;

/// <summary>
/// Web Sitesi AI Asistanı'nın bildirim tipleri. API açılırken dbo.PushNotificationTypes'a yazılır; şirket Bildirim
/// Ayarları'ndan aç / kapatır. Bildirimi, bildirimin açtığı ekranın menüsüne yetkili kullanıcılar alır: sipariş ve mesaj
/// bildirimlerini Sohbetler'e, ürün listesi bildirimini Ayarlar'a yetkili olanlar.
/// </summary>
public sealed class StorefrontPushNotificationTypeProvider : IPushNotificationTypeProvider
{
    public string AppCode => StorefrontPushTypes.AppCode;

    public string AppName => "Web Sitesi AI Asistanı";

    public int SortOrder => 40;

    public IReadOnlyList<PushNotificationTypeDefinition> Types { get; } =
    [
        new(StorefrontPushTypes.OperatorRequested,
            "Müşteri yetkili bekliyor",
            "Asistan bir konuyu çözemediğinde müşteriye \"Yetkiliye bildireyim mi?\" diye sorar; müşteri onaylarsa gelir. Konu ve müşterinin telefonu bildirimde yazar, cevabınızı sohbete yazarsınız. Kapatırsanız yalnız bildirim gelmez, sohbet yine Cevap Bekleyen'e düşer; asistanın hiç sormamasını Ayarlar → Çalışma Saatleri'nden seçersiniz.",
            StorefrontPushTypes.ConversationsUrl,
            IsDefaultEnabled: true,
            SortOrder: 0,
            SupportsEmail: true),
        new(StorefrontPushTypes.OrderUncertain,
            "Sonucu belirsiz sipariş",
            "Asistan siparişi sitenize gönderdi ama sonucu alamadığında. Müşteriye mağazanın kendisine döneceği söylenir; siparişin sitede açılıp açılmadığını kontrol edip müşteriye dönün.",
            StorefrontPushTypes.ConversationsUrl,
            IsDefaultEnabled: true,
            SortOrder: 1,
            SupportsEmail: true),
        new(StorefrontPushTypes.NewOrder,
            "Asistan üzerinden yeni sipariş",
            "Asistan üzerinden verilen sipariş sitenizde oluştuğunda. Havale / EFT ile ödenecek siparişte ödemenin beklendiği yazar. Kartla ödemek için sitenizin ödeme sayfasına geçen müşterinin siparişi bu bildirime girmez.",
            StorefrontPushTypes.ConversationsUrl,
            IsDefaultEnabled: true,
            SortOrder: 2,
            SupportsEmail: true),
        new(StorefrontPushTypes.OrderFailed,
            "Sipariş oluşturulamadı",
            "Siteniz siparişi kabul etmediğinde ya da müşterinin üyelik / adres bilgisi yazılamadığında; satış kaçmış olabilir.",
            StorefrontPushTypes.ConversationsUrl,
            IsDefaultEnabled: true,
            SortOrder: 3,
            SupportsEmail: true),
        new(StorefrontPushTypes.OrderCancelled,
            "Müşteri siparişini iptal etti",
            "Müşteri siparişini sohbetten iptal ettiğinde ya da iptal talebi gönderdiğinde. Sipariş ödenmişse tutarı sizin iade etmeniz gerektiği yazar.",
            StorefrontPushTypes.ConversationsUrl,
            IsDefaultEnabled: true,
            SortOrder: 4,
            SupportsEmail: true),
        new(StorefrontPushTypes.CatalogSyncFailed,
            "Ürün listesi güncellenemiyor",
            "Asistan ürünleri sitenizden okuyamadığında; ürün, fiyat ve stok bilgisi güncel olmayabilir. Yalnız sorun ilk başladığında gelir, düzelene kadar tekrar etmez.",
            StorefrontPushTypes.SettingsMenuUrl,
            IsDefaultEnabled: true,
            SortOrder: 5,
            SupportsEmail: true),
        new(StorefrontPushTypes.NewLead,
            "Yeni talep bırakıldı",
            "Ziyaretçi sohbetteki formla teklif, demo ya da görüşme istediğinde. Adı, telefonu ve ne istediği bildirimde yazar; talebi Talepler ekranından izlersiniz.",
            StorefrontPushTypes.LeadsUrl,
            IsDefaultEnabled: true,
            SortOrder: 7,
            SupportsEmail: true),
        new(StorefrontPushTypes.NewMessage,
            "Yeni mesaj geldi",
            "Ziyaretçi sitenizdeki sohbete mesaj yazdığında; asistan cevap verse de gelir (aşağıdaki seçenek kapalıyken). Aynı sohbetin yeni bildirimi öncekinin yerine geçer. Sohbeti siz devraldıysanız cevabınızın beklendiği yazar. Maili açarsanız aynı sohbet için saatte en çok bir mail gider.",
            StorefrontPushTypes.ConversationsUrl,
            IsDefaultEnabled: true,
            SortOrder: 6,
            PushNotificationParameterDefinition.Bool(
                "Yalnız cevabımı bekleyen sohbetlerde gönder",
                "Asistanın cevapladığı sohbetlerde bildirim gelmez; yalnız sizin devraldığınız ya da müşterinin yetkili beklediği sohbetlere mesaj yazılınca gelir.",
                false),
            SupportsEmail: true)
    ];
}
