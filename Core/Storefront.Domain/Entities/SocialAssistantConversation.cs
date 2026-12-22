using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.SocialAssistantConversations — asistanın bir sosyal medya yazışmasındaki durumu. <see cref="BaseEntity.Id"/> kaynak
/// yazışmanın kimliğidir (dbo.InstagramConversations.Id). Hangi müşteri mesajına kadar cevap yazıldığı ve temsilcinin yazdığı
/// burada izlenir; "AI durduruldu" bilgisi Sohbetler'in satırındadır (temsilci panelden değiştirir).
/// </summary>
public class SocialAssistantConversation : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string ChannelCode { get; set; } = string.Empty;
    /// <summary>Cevaplanan (ya da atlanan) en son müşteri mesajının zamanı (UTC); bundan sonrakiler yeni sorudur.</summary>
    public DateTime? HandledUntil { get; set; }
    /// <summary>Temsilcinin yazdığına bakılan son an (UTC): bundan sonra temsilci yazarsa AI o konuşmada durur.</summary>
    public DateTime? CheckedUntil { get; set; }
    /// <summary>Son mesaja cevap üretme denemeleri; sınır dolunca mesaj temsilciye kalır.</summary>
    public int FailedAttempts { get; set; }
    public string? LastError { get; set; }
    /// <summary>Asistanın bu konuşmaya son yazdığı an (UTC).</summary>
    public DateTime? LastReplyDate { get; set; }
    /// <summary>
    /// Mesai dışı mesajının son gönderildiği an (UTC). Cevabı temsilci verecekken (AI durdu, kredi bitti) mesai dışında yazan
    /// müşteriye bir kapalı sürede bir kez gider.
    /// </summary>
    public DateTime? OutOfHoursNoticeDate { get; set; }

    // ── Asistanın yazışmada öğrendikleri (Sohbetler'de konuşmanın yanında görünür)

    /// <summary>Müşterinin asistana yazdığı adı soyadı.</summary>
    public string? CustomerName { get; set; }
    /// <summary>Müşterinin asistana yazdığı cep telefonu (5xxxxxxxxx).</summary>
    public string? CustomerPhone { get; set; }
    /// <summary>Müşterinin aydınlatma metnini onayladığı an (UTC).</summary>
    public DateTime? PrivacyConsentDate { get; set; }
    /// <summary>Müşterinin kampanya SMS'ine izin verdiği an (UTC); izin vermediyse boş.</summary>
    public DateTime? AdvertSmsConsentDate { get; set; }
    /// <summary>Puanın sorulduğu an (UTC); cevap bundan sonraki ilk müşteri mesajında aranır.</summary>
    public DateTime? RatingAskedDate { get; set; }
    /// <summary>Müşterinin puanı: 1-5 (Yeterli 5, Yetersiz 1).</summary>
    public byte? RatingScore { get; set; }
    public DateTime? RatedDate { get; set; }

    /// <summary>Kararsız müşteriye verilen kupon (Web Sitesi AI Asistanı'nın kupon kodu); yazışmada bir kez verilir.</summary>
    public string? CouponCode { get; set; }
    public DateTime? CouponOfferedDate { get; set; }

    // ── Telefon doğrulama (sipariş işlemleri; Web Sitesi AI Asistanı'nın sohbet oturumundaki alanlarla aynı anlamda)

    public string? VerifiedPhone { get; set; }
    public DateTime? PhoneVerifiedDate { get; set; }
    public string? PhoneCodeHash { get; set; }
    public string? PhoneCodePhone { get; set; }
    public DateTime? PhoneCodeExpireDate { get; set; }
    public int PhoneCodeAttemptCount { get; set; }
    public int PhoneCodeSentCount { get; set; }
    /// <summary>Sipariş bulunamayan arama sayısı; sınır dolunca yeniden aranmaz.</summary>
    public int OrderLookupFailCount { get; set; }

    // ── Sohbetten sipariş: sepet, müşteri ve sipariş Web Sitesi AI Asistanı'nın kayıtlarıdır, dbo.StorefrontChatSessions'taki bu
    // kimlikli oturuma bağlıdır (ChannelCode dolu).

    /// <summary>Müşteriye gönderilen son sipariş özetinin anahtarı; sipariş yalnız bu özet onaylanınca verilir.</summary>
    public string? OrderSummaryKey { get; set; }
    /// <summary>Özetin gönderildiği an (UTC); onay bundan sonraki müşteri mesajında aranır.</summary>
    public DateTime? OrderSummaryDate { get; set; }

    /// <summary>
    /// Müşteriye en son sunulan düğmeler ve siparişin beklediği adım (JSON: step, options[title, payload]). Müşterinin sonraki tek
    /// mesajı bir düğmenin yazısıysa iş AI'sız yapılır; yeni cevapla değişir, düğmesiz cevapta silinir.
    /// </summary>
    public string? OfferedOptionsJson { get; set; }
    /// <summary>Düğmelerin gönderildiği an (UTC); seçim bundan sonraki müşteri mesajında aranır.</summary>
    public DateTime? OptionsOfferedDate { get; set; }
}
