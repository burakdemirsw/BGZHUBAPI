using System;
using Domain.Entities.Common;
using Storefront.Domain.Constants;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.SocialAssistantSettings — Sosyal Medya AI Asistanı'nın şirket ayarı (şirkette tek kayıt). Asistan Instagram (ileride
/// WhatsApp) mesajlarına cevap yazar; ürün araçları Web Sitesi AI Asistanı ile ortaktır, ürünler <see cref="CompanyExtensionId"/>
/// sitesinden okunur. Kanal başına AI açık / kapalı <see cref="SocialAssistantChannel"/>'dadır.
/// </summary>
public class SocialAssistantSetting : BaseEntity
{
    public Guid CompanyId { get; set; }
    /// <summary>Ürünlerin okunduğu site (Ticimax / ikas / Shopify eklentisi); boşsa asistan ürün göstermez, Bilgi Bankası'ndan cevaplar.</summary>
    public Guid? CompanyExtensionId { get; set; }
    /// <summary>Sitenin alan adı (www'siz); ürün bağlantıları bununla tamamlanır. Boşsa Web Sitesi AI Asistanı'nın alan adı kullanılır.</summary>
    public string? SiteDomain { get; set; }
    /// <summary>Firmanın ne yaptığı (<see cref="StorefrontCodes.AssistantModes"/>); ürün satmayan firmada ürün araçları verilmez.</summary>
    public string AssistantMode { get; set; } = StorefrontCodes.AssistantModes.Sales;
    /// <summary>Web Sitesi AI Asistanı'nın Bilgi Bankası da okunur (varsayılan açık): iki asistana aynı bilgileri yeniden yazmak gerekmez.</summary>
    public bool IsStorefrontKnowledgeShared { get; set; } = true;
    /// <summary>Kritik stok: her varyantın satılmayan son adetleri (Web Sitesi AI Asistanı'ndaki gibi).</summary>
    public int CriticalStock { get; set; }
    /// <summary>Asistanın her cevabının sonuna eklenen kelime, cümle ya da emoji; boşsa eklenmez.</summary>
    public string? MessageFooter { get; set; }
    /// <summary>Bir konuşmada yapay zekâya harcanabilecek en fazla tutar (TL); dolunca asistan o konuşmaya yazmaz. Boşsa sınır yoktur.</summary>
    public decimal? MaxAiCostPerChat { get; set; }
    /// <summary>Müşteri fotoğraf gönderirse mağazada benzeyen ürünler aranır (varsayılan açık).</summary>
    public bool IsPhotoEnabled { get; set; } = true;
    /// <summary>Müşterinin sesli mesajı yazıya dökülüp cevaplanır (varsayılan açık).</summary>
    public bool IsVoiceEnabled { get; set; } = true;
    /// <summary>Mağazanın sitesinde tanımladığı kombinler önerilir (varsayılan kapalı; Ticimax).</summary>
    public bool IsCombinationEnabled { get; set; }
    /// <summary>Asistan çözemediği konuda ya da müşteri yetkili isteyince konuşmayı temsilciye bırakır ve bildirim gönderir (varsayılan açık).</summary>
    public bool IsOperatorRequestEnabled { get; set; } = true;
    /// <summary>Müşterinin son mesajından sonra kaç saniye beklenip cevap yazılacağı (art arda mesajlar tek cevapla yanıtlanır).</summary>
    public int ReplyDelaySeconds { get; set; } = SocialAssistantCodes.DefaultReplyDelaySeconds;
    /// <summary>Müşteri temsilcisi mesai saatleri müşteriye söylensin (Web Sitesi AI Asistanı'ndaki gibi).</summary>
    public bool IsWorkingHoursEnabled { get; set; }
    /// <summary>Açık günler ve saatleri (JSON; gün 1 Pazartesi ... 7 Pazar, Türkiye saati).</summary>
    public string? WorkingHoursJson { get; set; }
    /// <summary>Mesai dışında temsilci isteyen müşteriye söylenen metin; boşsa hazır metin.</summary>
    public string? OutOfHoursMessage { get; set; }
    /// <summary>Asistanın müşteriye bağlantısını verebileceği sayfalar (JSON, yönlendirmeler); boşsa yalnız sipariş takip.</summary>
    public string? ShortcutsJson { get; set; }

    // ── Özellikler. Ayrıntıları (süreler, kupon, iptal edilebilir durumlar, SMS terminali) aynı sitenin Web Sitesi AI Asistanı
    // ayarlarından okunur; burada yalnız sosyal medyada açık olup olmadıkları durur (SocialAssistantWidgets).

    /// <summary>"Ne Zaman Gelir?": müşteri sorunca tahmini teslim günü yazılır (süreler Web Sitesi AI Asistanı'ndan).</summary>
    public bool IsDeliveryEstimateEnabled { get; set; }
    /// <summary>Beğenilen ürünle birlikte alınan ürünler önerilir (Web Sitesi AI Asistanı'nın çıkardığı eşleşmeler).</summary>
    public bool IsProductPairingEnabled { get; set; }
    /// <summary>Teklif, randevu, demo isteyenden ad, telefon ve istek sorulur; kayıt Talepler'e düşer.</summary>
    public bool IsLeadEnabled { get; set; }
    /// <summary>
    /// Müşterinin şikâyeti Müşteri Şikâyetleri'ne kendiliğinden kaydedilir (varsayılan açık). Kapalıyken asistana şikâyet kaydetme
    /// aracı verilmez; Sohbetler'den elle kayıt sürer.
    /// </summary>
    public bool IsComplaintRecordEnabled { get; set; } = true;
    /// <summary>Kararsız müşteriye bir kez indirim kuponu verilir (kupon Web Sitesi AI Asistanı'nınkidir).</summary>
    public bool IsCouponEnabled { get; set; }
    /// <summary>Tükenen ürün gelince SMS ile haber verilir (Instagram 24 saatten sonra mesaja izin vermez).</summary>
    public bool IsStockAlertEnabled { get; set; }
    /// <summary>Fiyatı düşünce SMS ile haber verilir.</summary>
    public bool IsPriceAlertEnabled { get; set; }
    /// <summary>Ürün bağlantılarına takip kodu eklenir; Instagram'dan gelen satış raporlarda görünür.</summary>
    public bool IsSalesTrackingEnabled { get; set; }
    /// <summary>Konuşma bitince müşteriden puan istenir (Instagram'ın hızlı cevap düğmeleriyle).</summary>
    public bool IsRatingEnabled { get; set; }
    /// <summary>Puanın biçimi (<see cref="SocialAssistantCodes.RatingStyles"/>): 1-5 yıldız ya da Yeterli / Yetersiz.</summary>
    public string RatingStyle { get; set; } = SocialAssistantCodes.RatingStyles.Stars;
    /// <summary>
    /// Tahmini görsel: giysinin müşteride nasıl duracağı görselle gönderilir (müşterinin fotoğrafında ya da ölçülerine göre bir model
    /// üzerinde). Günlük sınır ve "yalnız fotoğrafta" seçeneği Web Sitesi AI Asistanı'ndandır; AI kredisi harcar.
    /// </summary>
    public bool IsTryOnEnabled { get; set; }

    // ── Sipariş işlemleri: telefon SMS koduyla doğrulanır (SMS terminali ve iptal kuralları Web Sitesi AI Asistanı'ndan).

    /// <summary>İade / değişim talebi alınır; talep Sipariş Takip &amp; İade'ye düşer.</summary>
    public bool IsOrderReturnEnabled { get; set; }
    /// <summary>İptal edilebilir durumdaki sipariş iptal edilir.</summary>
    public bool IsOrderCancelEnabled { get; set; }
    /// <summary>
    /// Sohbetten sipariş: asistan ürünü sepete ekler; havale ve kapıda ödemede siparişi mesajlaşarak alıp siteye yazar (telefon SMS
    /// koduyla doğrulanır, özet onaylanmadan sipariş verilmez), kartla ödemede sitenin ödeme sayfasına bağlantı gönderir. Ödeme
    /// yöntemleri, kargo ve havale bilgisi Web Sitesi AI Asistanı'nın sohbetten sipariş ayarlarıdır; orada kapalıysa çalışmaz.
    /// </summary>
    public bool IsOrderEnabled { get; set; }
    /// <summary>
    /// Sohbetten siparişte ürün kartlarının ardından "Sepete eklemek istediğiniz ürüne dokunun" mesajı ve ürün başına düğme gider
    /// (kartlar numaralanır). Düğmeye basınca ürün AI'sız sepete eklenir, birden çok beden / renk varsa stoktakiler düğme olarak sorulur.
    /// </summary>
    public bool IsAddToCartButtonsEnabled { get; set; } = true;
    /// <summary>
    /// Sohbetten siparişin seçimli adımları düğmeyle sorulur: sepetten sonra "Siparişi tamamla / Alışverişe devam / Sepeti göster",
    /// ödeme yöntemi, kayıtlı bilgiler, kayıtlı adresler, "Kod gelmedi". Düğmeye basınca adım AI'sız ilerler (kredi düşmez).
    /// </summary>
    public bool IsOrderButtonsEnabled { get; set; } = true;
    /// <summary>
    /// Müşterinin WhatsApp numarası doğrulanmış sayılır (varsayılan açık): numarayı WhatsApp doğruladığı için siparişte, sipariş
    /// sorgulamada, iade ve iptalde o numaraya SMS kodu gönderilmez. Başka bir numara verilirse ona yine kod gider. Instagram numara
    /// vermez, etkisi yoktur.
    /// </summary>
    public bool IsChannelPhoneVerified { get; set; } = true;

    // ── Müşteri bilgileri

    /// <summary>İlk sorusu cevaplanan müşteriden bir kez telefonu istenir (vermek zorunda değildir).</summary>
    public bool IsPhoneAsked { get; set; }
    /// <summary>Telefon kaydedilmeden önce aydınlatma metni gösterilir ve onay istenir.</summary>
    public bool IsPrivacyConsentRequired { get; set; }
    /// <summary>Aydınlatma metninin adresi; boşsa Web Sitesi AI Asistanı'ndaki adres kullanılır.</summary>
    public string? PrivacyNoticeUrl { get; set; }
    /// <summary>Telefonunu veren müşteriye kampanya SMS'i almak isteyip istemediği sorulur.</summary>
    public bool IsAdvertSmsConsentAsked { get; set; }
    public Guid? LastUpdatedUserId { get; set; }
}
