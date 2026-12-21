using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontChatSessions — ziyaretçinin sohbet oturumu. Token'ın kendisi saklanmaz, yalnız SHA-256 özeti
/// (<see cref="TokenHash"/>) tutulur; oturum her istekte <see cref="ExpireDate"/> ileri alınır.
/// </summary>
public class StorefrontChatSession : BaseEntity
{
    /// <summary>
    /// Panelde listelenen oturum: yazışması olan ya da telefonunu bırakıp hiç yazmayan (mağaza arayabilsin). Pencereyi açıp
    /// hiçbir şey bırakmadan kapatan ziyaretçi listelenmez. Sohbetler'in iki listesi de (oturumlar ve Inbox) bu kuralı kullanır.
    /// Sosyal medya konuşmasının sepet kaydı (<see cref="ChannelCode"/>) hiç listelenmez: yazışması kanalın kendi kaydındadır.
    /// </summary>
    public static readonly Expression<Func<StorefrontChatSession, bool>> IsListed
        = s => s.ChannelCode == null && (s.LastMessageDate != null || s.VisitorPhone != null);

    /// <summary>
    /// Doluysa oturum sitedeki sohbet değil, sosyal medya konuşmasının (Sosyal Medya AI Asistanı, SocialAssistantCodes.Channels)
    /// sepet ve sipariş kaydıdır: kimliği konuşmanın kimliğidir (dbo.SocialAssistantConversations.Id), mesajı yoktur ve Sohbetler'de
    /// site sohbeti olarak görünmez. Sepet ve sipariş Web Sitesi AI Asistanı'nınkilerle aynı kayıtlardır.
    /// </summary>
    public string? ChannelCode { get; set; }

    public Guid CompanyId { get; set; }
    public Guid WidgetId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public Guid? CustomerId { get; set; }
    public string? Origin { get; set; }
    public string? CreatedIp { get; set; }
    public string? UserAgent { get; set; }
    public int MessageCount { get; set; }
    public DateTime LastActivityDate { get; set; }
    public DateTime ExpireDate { get; set; }

    /// <summary>
    /// Ziyaretçinin sohbet başında girdiği cep telefonu (5XXXXXXXXX; doğrulanmaz). Widget'ta
    /// <see cref="StorefrontWidget.IsPhoneRequiredBeforeChat"/> açıksa bu dolmadan mesaj ve kart işlemi kabul edilmez.
    /// </summary>
    public string? VisitorPhone { get; set; }

    /// <summary>
    /// Ziyaretçinin sohbet başında tek kutuya yazdığı ad soyad ("Ayşe Yılmaz"). Sitedeki üyenin adı değil, ziyaretçinin
    /// kendi yazdığıdır; bu yüzden maskelenmeden gösterilebilir ve formlar bununla dolu gelir.
    /// </summary>
    public string? VisitorName { get; set; }

    /// <summary>
    /// Müşteri (<see cref="CustomerId"/>) girilen telefonla e-ticaret sitesindeki üyeden (site numarayla bulamadıysa aynı
    /// numaranın önceki sohbetlerdeki üye kaydından) bulundu, bilgileri bu oturumda yazılmadı. Telefon SMS ile doğrulanmadıkça ad ve e-posta ziyaretçiye maskeli gösterilir; ziyaretçi müşteri formunu
    /// kendisi doldurunca kapanır.
    /// </summary>
    public bool IsCustomerRecognized { get; set; }

    /// <summary>Bu oturumda SMS koduyla doğrulanan cep telefonu (5XXXXXXXXX).</summary>
    public string? VerifiedPhone { get; set; }
    /// <summary><see cref="VerifiedPhone"/>'un doğrulandığı an; geri alınamayan işlem (sipariş iptali) yeni doğrulama ister.</summary>
    public DateTime? PhoneVerifiedDate { get; set; }
    /// <summary>Bekleyen doğrulama kodunun SHA-256 özeti; kodun kendisi saklanmaz.</summary>
    public string? PhoneCodeHash { get; set; }
    /// <summary>Kodun gönderildiği numara.</summary>
    public string? PhoneCodePhone { get; set; }
    public DateTime? PhoneCodeExpireDate { get; set; }
    public int PhoneCodeAttemptCount { get; set; }
    public int PhoneCodeSentCount { get; set; }
    /// <summary>
    /// Sohbette aranıp bulunamayan sipariş sayısı. Sınıra (3) ulaşınca sipariş bu sohbette yeniden aranmaz, ziyaretçi Sipariş
    /// Takip sayfasına (sayfa yoksa yetkiliye) yönlendirilir (StorefrontOrderStatusService).
    /// </summary>
    public int OrderLookupFailCount { get; set; }
    /// <summary>
    /// Ziyaretçinin sipariş numarasıyla birlikte yazdığı ve siparişteki telefonla uyuşan numara (5XXXXXXXXX). SMS ile doğrulanmış
    /// sayılmaz (<see cref="VerifiedPhone"/> değildir): yalnız numarası yazılan ya da sohbette gösterilen siparişler açılır, üyenin
    /// bütün siparişleri listelenmez.
    /// </summary>
    public string? OrderMatchPhone { get; set; }
    /// <summary><see cref="OrderMatchPhone"/>'un uyuştuğu an (UTC); iptal / iade yakın zamanda uyuşmuş numara ister.</summary>
    public DateTime? OrderMatchDate { get; set; }

    /// <summary>
    /// Ziyaretçinin kampanya ve hatırlatma SMS'ine izin verdiği numara (5XXXXXXXXX); izin vermediyse ya da geri aldıysa null.
    /// İzin numaraya aittir: başka numara yazılırsa yeniden sorulur.
    /// </summary>
    public string? AdvertSmsPhone { get; set; }
    public DateTime? AdvertSmsConsentDate { get; set; }

    // ── Panel (Sohbetler ekranı) ──
    /// <summary>Temsilci sohbeti devraldı: ziyaretçi mesajına AI cevap vermez; panelden "AI'ya devret" ile açılır.</summary>
    public bool IsAiPaused { get; set; }
    public Guid? AiPausedByUserId { get; set; }
    public DateTime? AiPausedDate { get; set; }
    /// <summary>Son mesajın tarihi; hiç mesaj yoksa null (o zaman yalnız telefonunu bırakan listelenir, bkz. <see cref="IsListed"/>).</summary>
    public DateTime? LastMessageDate { get; set; }
    /// <summary>Son mesajın listede görünen kısa metni.</summary>
    public string? LastMessagePreview { get; set; }
    public byte? LastMessageRoleCode { get; set; }
    /// <summary>Panelde okunmamış ziyaretçi mesajı sayısı; sohbet panelde açılınca ya da temsilci yazınca sıfırlanır.</summary>
    public int UnreadCount { get; set; }
    /// <summary>Widget'ın son isteği (sohbet penceresi sayfada açık); panelde "çevrimiçi" bununla gösterilir.</summary>
    public DateTime? LastSeenDate { get; set; }
    /// <summary>
    /// Ziyaretçinin gördüğü son cevabın (AI / temsilci) tarihi: bu tarihe kadar yazılanlar görülmüştür. Widget, sohbet
    /// ekranda açıkken bildirir. Bu bilgi tutulmadan önce açılan oturumda ilk bildirime kadar null'dır (bilinmiyor).
    /// </summary>
    public DateTime? VisitorReadDate { get; set; }
    /// <summary>Mesai dışı bilgisinin son gönderildiği zaman; aynı kapalı sürede ikinci kez gönderilmez.</summary>
    public DateTime? OutOfHoursNoticeDate { get; set; }

    /// <summary>
    /// Asistan konuyu çözemedi, ziyaretçi yetkiliye bildirilmesini istedi (açık istek). Temsilci yazınca, istek panelde
    /// kapatılınca ya da sohbet arşivlenince boşalır; açıkken AI cevaplamayı sürdürür (IStorefrontOperatorRequestService).
    /// </summary>
    public DateTime? OperatorRequestedDate { get; set; }
    /// <summary>Mağazaya son bildirimin gittiği an; bekleyen ziyaretçi için hatırlatmaların arası bununla ölçülür.</summary>
    public DateTime? OperatorNotifiedDate { get; set; }
    /// <summary>İsteğin asistanın yazdığı konusu. Onay sorulurken yazılır; istek ancak <see cref="OperatorRequestedDate"/> doluysa açıktır.</summary>
    public string? OperatorRequestReason { get; set; }
    /// <summary>
    /// İdare etme modunda müşteriye mesaj yazılacak an; mod kapalıysa, mesaj yazıldıysa ya da istek kapandıysa null
    /// (IStorefrontOperatorWaitService).
    /// </summary>
    public DateTime? OperatorWaitMessageDate { get; set; }

    /// <summary>Sohbetle ilgilenecek panel kullanıcısı; atanmadıysa null. AI'yı ve kimin cevap yazabileceğini etkilemez.</summary>
    public Guid? AssignedUserId { get; set; }
    public Guid? AssignedByUserId { get; set; }
    public DateTime? AssignedDate { get; set; }

    /// <summary>
    /// Panelde arşive kaldırıldı: yalnız "Arşiv" görünümünde listelenir. Ziyaretçi yeniden yazınca ya da işlem yapınca
    /// kendiliğinden arşivden çıkar; ziyaretçi arşivlendiğini görmez.
    /// </summary>
    public bool IsArchived { get; set; }
    public Guid? ArchivedByUserId { get; set; }
    public DateTime? ArchivedDate { get; set; }

    /// <summary>Sohbet listenin başında durur (şirketteki herkes için).</summary>
    public bool IsPinned { get; set; }
    /// <summary>Sessizde: yeni mesajında telefon bildirimi gitmez ve panelde ses çalmaz; sipariş bildirimleri gider.</summary>
    public bool IsMuted { get; set; }
    /// <summary>Temsilci elle "okunmadı" işaretledi; sohbet yeniden okununca ya da cevap yazılınca kalkar.</summary>
    public bool IsMarkedUnread { get; set; }
    /// <summary>
    /// Ziyaretçi engellendi: yeni mesajı ve kart işlemi kabul edilmez. Telefonu bilinen kişinin engeli
    /// <see cref="StorefrontBlockedPhone"/> listesindedir, bu işaret listeye göre yazılır (IStorefrontBlockedPhoneService).
    /// </summary>
    public bool IsBlocked { get; set; }
    public Guid? BlockedByUserId { get; set; }
    public DateTime? BlockedDate { get; set; }

    // ── Ziyaretçinin sohbete verdiği puan (sohbet başına tek puan; yeniden verilirse son hâli kalır) ──
    /// <summary>1-5; puan verilmediyse null.</summary>
    public byte? RatingScore { get; set; }
    /// <summary>Puanla birlikte yazılan isteğe bağlı yorum.</summary>
    public string? RatingComment { get; set; }
    public DateTime? RatedDate { get; set; }

    public virtual StorefrontWidget? Widget { get; set; }
    public virtual ICollection<StorefrontChatMessage> Messages { get; set; } = [];
}
