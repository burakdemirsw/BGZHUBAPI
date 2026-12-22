using System;
using System.Collections.Generic;
using Storefront.Application.DTOs.Widget;

namespace Storefront.Application.DTOs.SocialAssistant;

/// <summary>
/// Sosyal Medya AI Asistanı'nın Ayarlar ekranı. Sites: ürünlerin okunabileceği siteler (şirketin açık Ticimax / ikas / Shopify
/// eklentileri); Channels: bağlı sosyal medya hesapları ve her birinde AI açık mı. StorefrontDomain: Web Sitesi AI Asistanı'nın
/// alan adı (site adresi boşken ürün bağlantıları onunla tamamlanır). OrderTrackingUrl: seçili sitenin müşteriye açık sipariş takip
/// sayfası (Sipariş Takip &amp; İade o sitede kullanılıyorsa); asistan "siparişim nerede" diyene bu bağlantıyı verir. Features: özelliklerin
/// sosyal medyada açık olup olmadığı; Shared: ayrıntıları Web Sitesi AI Asistanı'ndan okunan özelliklerden hangilerinin orada hazır olduğu.
/// </summary>
public sealed record SocialAssistantSettingsResponse(
    Guid? CompanyExtensionId,
    string? SiteDomain,
    string AssistantMode,
    bool IsStorefrontKnowledgeShared,
    int CriticalStock,
    string? MessageFooter,
    decimal? MaxAiCostPerChat,
    bool IsPhotoEnabled,
    bool IsVoiceEnabled,
    bool IsCombinationEnabled,
    bool IsOperatorRequestEnabled,
    int ReplyDelaySeconds,
    StorefrontWorkingHoursSettings WorkingHours,
    IReadOnlyList<StorefrontShortcutSetting> Shortcuts,
    IReadOnlyList<SocialAssistantSiteOption> Sites,
    IReadOnlyList<SocialAssistantChannelResponse> Channels,
    string? StorefrontDomain,
    bool IsSaved,
    string? OrderTrackingUrl,
    SocialAssistantFeatures Features,
    SocialAssistantSharedSettings Shared);

/// <summary>
/// Sosyal medyada açılan özellikler. Ayrıntıları (teslim süreleri, kupon, iptal edilebilir durumlar, SMS terminali, birlikte alınan
/// ürünler) aynı sitenin Web Sitesi AI Asistanı ayarlarındadır. RatingStyle: <see cref="Storefront.Domain.Constants.SocialAssistantCodes.RatingStyles"/>.
/// PrivacyNoticeUrl boşsa Web Sitesi AI Asistanı'ndaki aydınlatma metni kullanılır. IsComplaintRecordEnabled: müşterinin şikâyeti
/// Müşteri Şikâyetleri'ne kendiliğinden kaydedilir (verilmezse açık). IsOrderEnabled: sipariş mesajlaşmadan alınır (havale /
/// kapıda ödeme; kartla ödemede doldurulmuş sepet ya da ürün bağlantısı); ödeme, kargo ve banka bilgileri sitedeki asistanın
/// "Sohbetten sipariş" ayarındadır. IsAddToCartButtonsEnabled: ürün kartlarının ardından ürün başına "sepete ekle" düğmesi gider.
/// IsOrderButtonsEnabled: siparişin seçimli adımları (devam, ödeme yöntemi, kayıtlı bilgi / adres, kod) düğmeyle sorulur; ikisinde de
/// düğmeye basınca iş AI'sız yapılır. İkisi de yalnız IsOrderEnabled açıkken çalışır (verilmezse açık). IsChannelPhoneVerified:
/// müşterinin WhatsApp numarası doğrulanmış sayılır, o numaraya SMS kodu gönderilmez (verilmezse açık).
/// </summary>
public sealed record SocialAssistantFeatures(
    bool IsDeliveryEstimateEnabled,
    bool IsProductPairingEnabled,
    bool IsLeadEnabled,
    bool IsCouponEnabled,
    bool IsStockAlertEnabled,
    bool IsPriceAlertEnabled,
    bool IsSalesTrackingEnabled,
    bool IsRatingEnabled,
    string RatingStyle,
    bool IsOrderReturnEnabled,
    bool IsOrderCancelEnabled,
    bool IsPhoneAsked,
    bool IsPrivacyConsentRequired,
    string? PrivacyNoticeUrl,
    bool IsAdvertSmsConsentAsked,
    bool IsTryOnEnabled = false,
    bool IsComplaintRecordEnabled = true,
    bool IsOrderEnabled = false,
    bool IsAddToCartButtonsEnabled = true,
    bool IsOrderButtonsEnabled = true,
    bool IsChannelPhoneVerified = true);

/// <summary>
/// Seçili sitenin Web Sitesi AI Asistanı'nda hazır olanlar (özellik açık olsa da bunlar yoksa çalışmaz). HasStorefront: sitenin Web
/// Sitesi AI Asistanı kaydı var. HasDeliveryEstimate: teslim süreleri ve gönderilen il yazılmış. HasProductPairs: birlikte alınan
/// ürünler çıkarılmış. HasCoupon: kupon kodu yazılmış. HasAlertSms / HasOrderSms: haber ve doğrulama SMS terminalleri seçili.
/// AlertChannel: haber verme (gelince / fiyat) orada nasıl gider (StorefrontProductAlertChannels: sms / email / both); haber
/// gönderilemiyorsa (yalnız SMS ve terminal yok) null.
/// ReturnKindName: talebin adı ("İade", "Değişim", "İade / değişim").
/// PrivacyNoticeUrl: oradaki aydınlatma metni. HasTryOn: orada tahmini görsel açık; TryOnPhotoRequired: görsel yalnız müşterinin
/// fotoğrafında hazırlanır (ölçülere göre model yok). HasOrdering: orada sohbetten sipariş açık (satış çalışma şekli).
/// StorefrontLinks / StorefrontWorkingHours: Web Sitesi AI Asistanı'nın sayfa bağlantıları (yalnız adresli "link" türü) ve mesai
/// saatleri; ayar ekranı "Web Sitesi AI Asistanı'ndan al" ile forma kopyalar (kaydedilene kadar bir şey değişmez). Ürün sitesinin
/// asistanı, site seçilmediyse şirketin tek asistanı; yoksa ya da yazılmadıysa null.
/// </summary>
public sealed record SocialAssistantSharedSettings(
    bool HasStorefront,
    bool HasDeliveryEstimate,
    bool HasProductPairs,
    bool HasCoupon,
    bool HasAlertSms,
    bool HasOrderSms,
    string ReturnKindName,
    string? PrivacyNoticeUrl,
    bool HasTryOn = false,
    bool TryOnPhotoRequired = false,
    bool HasOrdering = false,
    string? AlertChannel = null,
    IReadOnlyList<StorefrontShortcutSetting>? StorefrontLinks = null,
    StorefrontWorkingHoursSettings? StorefrontWorkingHours = null);

/// <summary>Ürünlerin okunabileceği site. CanUseCombinations: sitede tanımlı kombinler okunabiliyor.</summary>
public sealed record SocialAssistantSiteOption(Guid CompanyExtensionId, string Code, string Name, bool CanUseCombinations);

/// <summary>
/// Bağlı sosyal medya hesabı. Name: hesabın adı ("@magazam"); IsConnected: bağlantı açık; IsAiEnabled: asistan bu hesaba gelen
/// mesajlara cevap yazıyor (AiEnabledDate'ten sonra gelenlere).
/// </summary>
public sealed record SocialAssistantChannelResponse(
    Guid CompanyExtensionId,
    string ChannelCode,
    string Name,
    bool IsConnected,
    bool IsAiEnabled,
    DateTime? AiEnabledDate);

/// <summary>
/// Ayarların kaydı. WorkingHours, Shortcuts ve Features verilmezse kayıtlı değer korunur. CompanyExtensionId boşsa asistan ürün göstermez.
/// </summary>
public sealed record SaveSocialAssistantSettingsRequest(
    Guid? CompanyExtensionId,
    string? SiteDomain,
    string AssistantMode,
    bool IsStorefrontKnowledgeShared,
    int CriticalStock,
    string? MessageFooter,
    decimal? MaxAiCostPerChat,
    bool IsPhotoEnabled,
    bool IsVoiceEnabled,
    bool IsCombinationEnabled,
    bool IsOperatorRequestEnabled,
    int ReplyDelaySeconds,
    StorefrontWorkingHoursSettings? WorkingHours = null,
    IReadOnlyList<StorefrontShortcutSetting>? Shortcuts = null,
    SocialAssistantFeatures? Features = null);

/// <summary>Bir hesapta AI'ı açar / kapatır.</summary>
public sealed record SetSocialAssistantChannelRequest(Guid CompanyExtensionId, bool IsAiEnabled);

/// <summary>Asistanın cevap yazmadığı hesap. Username: kanaldaki kullanıcı adı ("@" olmadan).</summary>
public sealed record SocialAssistantBlockedAccountResponse(Guid Id, string ChannelCode, string Username, string? Note, DateTime CreatedDate);

/// <summary>Hesabı engeller. Username "@" ile ya da profil bağlantısıyla da yazılabilir; ChannelCode boşsa Instagram.</summary>
public sealed record AddSocialAssistantBlockedAccountRequest(string Username, string? Note = null, string? ChannelCode = null);

/// <summary>Asistanın yazışmada öğrendiği bir bilgi: ekrandaki adı ve değeri ("Telefon", "0532 *** ** 12").</summary>
public sealed record SocialAssistantInfoItem(string Label, string Value);
