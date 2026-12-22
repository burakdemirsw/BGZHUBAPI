using System;
using System.Collections.Generic;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Order;

namespace Storefront.Application.DTOs.Widget;

/// <summary>
/// Şirketin site chatbotu ayarı. Sohbetin modeli burada değil, uygulamanın AI Ayarları'ndadır (dbo.AiAppModelSettings).
/// </summary>
public record StorefrontWidgetResponse(
    Guid Id,
    Guid CompanyExtensionId,
    string PublicKey,
    IReadOnlyList<string> AllowedDomains,
    string Position,
    string Title,
    string? WelcomeMessage,
    string? AccentColor,
    bool IsPhoneVerificationEnabled,
    string? BankTransferInfo,
    int? ShippingCompanyExternalId,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    bool IsPhoneRequiredBeforeChat,
    string? LauncherText,
    StorefrontWorkingHoursSettings WorkingHours,
    decimal? MaxAiCostPerChat,
    string VisibilityMode,
    IReadOnlyList<StorefrontShortcutSetting> Shortcuts,
    int CriticalStock,
    bool IsLauncherTextEnabled,
    string ThemeCode,
    string? PrivacyNoticeUrl,
    string LauncherStyle,
    bool IsStockAlertEnabled,
    Guid? StockAlertSmsCompanyExtensionId,
    bool IsOrderStatusEnabled,
    Guid? OrderStatusSmsCompanyExtensionId,
    bool IsPriceAlertEnabled,
    bool IsTransferFollowUpEnabled,
    bool IsTransferSmsEnabled,
    int TransferReminderHours,
    bool IsSizeAdviceEnabled,
    bool IsSizeFinderEnabled,
    bool IsSizeFinderInChat,
    bool IsSizeFinderContactRequired,
    bool IsOperatorRequestEnabled,
    bool IsOrderCancelEnabled,
    string OrderCancelMode,
    IReadOnlyList<string>? OrderCancelStatusCodes,
    string? OrderSourceName,
    bool IsCartReminderEnabled,
    int CartReminderHours,
    bool IsAdvertSmsConsentAsked,
    bool IsProductPairingEnabled,
    DateTime? ProductPairsDate,
    int ProductPairsOrderCount,
    IReadOnlyList<StorefrontPageTeaserSetting> PageTeasers,
    StorefrontCouponSetting Coupon,
    StorefrontChatToolSettings ChatTools,
    string? LogoUrl,
    string? Subtitle,
    int LauncherDelaySeconds,
    bool IsOrderReturnEnabled,
    StorefrontOperatorWaitSettings OperatorWait,
    bool IsOrderEnabled,
    bool IsPhoneAskedAfterAnswer,
    bool IsOrderExchangeEnabled,
    StorefrontShippingFeeSettings Shipping,
    bool IsTeaserShortcutsEnabled,
    bool IsPoweredByEnabled,
    string? PoweredByUrl,
    string? MessageFooter,
    bool AddFooterToOperatorMessages,
    bool IsPrivacyConsentRequired,
    bool IsCombinationEnabled,
    string AssistantMode,
    bool IsLeadFormEnabled,
    StorefrontDeliveryEstimateSettings? DeliveryEstimate = null,
    bool IsCombinePageToolEnabled = false,
    bool IsStockAlertPageButtonEnabled = true,
    bool IsTryOnPageButtonEnabled = true,
    bool IsStockAlertContactRequired = true,
    bool IsCombineContactRequired = true,
    bool IsTryOnContactRequired = true,
    bool IsStockAlertInChat = true,
    bool IsCombineInChat = true,
    bool IsTryOnInChat = true,
    bool IsTestMode = false,
    bool IsComplaintRecordEnabled = true,
    string OrderStatusVerifyMethod = global::Domain.Enums.OrderVerifyMethods.Sms,
    string ProductAlertChannel = global::Storefront.Domain.Constants.StorefrontProductAlertChannels.Sms,
    bool IsOutOfStockImageSearchEnabled = false);

/// <summary>
/// Widget'ın bağlanabileceği e-ticaret eklentisi. CanOrder: sohbetten sipariş alınabiliyor; değilse asistan ürün danışmanıdır
/// (ürün bulur, soru yanıtlar, ürün sayfasına götürür) ve panel ödeme / kargo ayarlarını göstermez. DefaultOrderSource: firma
/// seçmediyse siparişin siteye yazılan kaynağı; sipariş alınamayan sitede null. IsOrderEnabledByDefault: site seçilince
/// "Sohbetten sipariş al" açık başlar. UsesPlatformCodes: kargo ve ödeme yöntemine sitenin sayısal kodu girilir.
/// CanCancelOrder / CanGiveCoupon / CanPairProducts: sitede sohbetten iptal, kupon ve "birlikte alınanlar" çalışır.
/// CanUseCombinations: sitede tanımlı kombinler okunabiliyor.
/// OrderCancelStatuses: sohbetten iptali seçilebilen sipariş durumları; iptal yapılamayan sitede boş. HasCancelRequestStatus: iptal
/// talebi sitedeki siparişin durumuna yazılır; değilse talep yalnız bildirilir ve İptaller listesine düşer.
/// OrderReturnBlock: iade talebi ayarının açılamama nedeni (StorefrontCodes.OrderReturnBlocks); açılabiliyorsa null.
/// IsBankTransferOffered: sohbette havale / EFT sunuluyor; sunulmuyorsa havale takibi açılamaz.
/// HasCatalog: sitenin ürünleri okunur; değilse (Kendi Sitem) asistan ürün göstermez. "Kendi Sitem" şirkette kayıtlı olmasa da
/// listededir: CompanyExtensionId boş Guid'dir, ayar bu kimlikle kaydedilince şirketin satırı açılır.
/// </summary>
public record StorefrontSourceOptionResponse(
    Guid CompanyExtensionId,
    string Code,
    string Name,
    bool IsEnabled,
    bool CanOrder = false,
    string? DefaultOrderSource = null,
    bool IsOrderEnabledByDefault = false,
    bool UsesPlatformCodes = false,
    bool CanCancelOrder = false,
    bool CanGiveCoupon = false,
    bool CanPairProducts = false,
    string? OrderReturnBlock = null,
    bool IsBankTransferOffered = false,
    bool CanUseCombinations = false,
    bool HasCancelRequestStatus = false,
    IReadOnlyList<StorefrontCancelStatus>? OrderCancelStatuses = null,
    bool HasCatalog = true);

/// <summary>Sipariş durumunun (StorefrontSourceOptionResponse.OrderCancelStatuses) sitede müşteriye gösterilen adı.</summary>
public record StorefrontCancelStatusNameResponse(string Code, string SiteName);

/// <summary>
/// Asistanın bağlanabildiği e-ticaret altyapısı (Ticimax, ikas) ve orada çalışan ayarlar; şirketin o altyapıda sitesi olmasa da
/// gelir. Panel, her altyapıda çalışmayan ayarın yanına çalıştığı altyapının adını yazar, bağlı sitede olmayan ayarları ayrıca
/// listeler. NeedsOrderSetup: sipariş alma kapalı gelir, açılmadan önce sitede hazırlık ister. CanPayByCard: sepet sitenin ödeme
/// sayfasına taşınır. CanReadMemberOrders: siparişler yalnız telefonla bulunur; değilse sipariş numarası da istenir ve sitede
/// verilen sipariş sepet hatırlatmasından önce görülmez. CanNameOrderSource: sipariş kaynağına yeni ad yazılabilir.
/// CanWriteOrders: sipariş sohbette tamamlanıp siteye yazılır (havale, kapıda ödeme); değilse sohbetteki sepet yalnız sitenin ödeme
/// sayfasına taşınır, sipariş kaynağı, kargo ücreti ve telefon doğrulaması o sitede yoktur. CanRemindCarts: sepet hatırlatması
/// yapılabilir (sipariş siteye yazılıyor ve sitenin ödeme sayfasında verilen sipariş görülebiliyor; Shopify'da görülemez). CanTrackOrders: müşteri
/// siparişinin durumunu sohbetten sorabilir (sitenin siparişi okunabiliyor); iptal ve iade / değişim talebi de buna bağlıdır.
/// CanReturnOrder: iade / değişim talebi açılabilir (Sipariş Takip &amp; İade o altyapıda çalışıyor).
/// CanUseCombinations: sitede tanımlı kombinler okunabiliyor; sohbetten sipariş alınması gerekmez. HasCatalog: sitenin ürünleri
/// okunur. PhotoUrl: Eklenti Tanımları'ndaki görseli; panel altyapının adının yanında yuvarlak logo olarak gösterir (yoksa null).
/// </summary>
public record StorefrontPlatformResponse(
    string Code,
    string Name,
    bool CanOrder,
    bool NeedsOrderSetup,
    bool UsesPlatformCodes,
    bool CanCancelOrder,
    bool CanGiveCoupon,
    bool CanPairProducts,
    bool CanPayByCard,
    bool CanReadMemberOrders,
    bool CanNameOrderSource,
    bool HasSizeFinder,
    bool CanWriteOrders,
    bool CanRemindCarts,
    bool CanTrackOrders,
    bool CanUseCombinations,
    bool CanReturnOrder,
    bool HasCatalog,
    string? PhotoUrl = null);

/// <summary>
/// Ayar ekranının ilk yüklemesi: kayıtlı widget (yoksa null), seçilebilecek eklentiler, ürün dizininin durumu (widget
/// yoksa ya da sitenin ürünleri okunamıyorsa null), müşteriye açık sipariş takip sayfası (site Sipariş Takip &amp; İade'de kullanılmıyorsa null).
/// SmsTerminals: asistanın haber (stok, fiyat, havale, sepet) ve sipariş durumu SMS'lerinin gidebileceği eklentiler (NetGSM, Telsam).
/// IsPhotoAvailable / IsVoiceAvailable: sunucuda resimle arama / sesi yazıya dökme çalışıyor; çalışmıyorsa mağazanın ayarı açık
/// olsa da sohbette görünmez. Platforms: hangi ayarın hangi e-ticaret altyapısında çalıştığı.
/// DefaultPoweredByUrl: mağaza adres yazmadıysa sohbetin altındaki "Powered by" bağlantısının gittiği adres.
/// IsTryOnAvailable: sunucuda görsel üretme çalışıyor (tahmini görsel). TryOnTodayCount: bugün (Türkiye günü) oluşturulan tahmini
/// görsel sayısı (günlük sınıra sayılanlar).
/// Themes: Görünüm'de seçilebilecek temalar (Tasarım Ayarları'nda aktif olanlar ve şirketin seçtiği).
/// </summary>
public record StorefrontWidgetPageResponse(
    StorefrontWidgetResponse? Widget,
    IReadOnlyList<StorefrontSourceOptionResponse> Sources,
    StorefrontCatalogStatusResponse? Catalog,
    string? OrderTrackingUrl,
    IReadOnlyList<StorefrontSmsTerminalResponse> SmsTerminals,
    bool IsPhotoAvailable,
    bool IsVoiceAvailable,
    IReadOnlyList<StorefrontPlatformResponse> Platforms,
    string DefaultPoweredByUrl,
    bool IsTryOnAvailable,
    int TryOnTodayCount,
    IReadOnlyList<StorefrontWidgetThemeOptionResponse> Themes);

/// <summary>Şirketin SMS gönderebilen eklentisi.</summary>
public record StorefrontSmsTerminalResponse(Guid CompanyExtensionId, string Name, bool IsEnabled);

/// <summary>
/// Widget ayarını kaydeder (yoksa açar, varsa günceller). Şirket istekte gelmez, oturumdaki kullanıcıdan okunur.
/// AllowedDomains: "www.ornek.com", "https://ornek.com/" gibi yazımlar alan adına çevrilir.
/// IsPhoneRequiredBeforeChat: ziyaretçi yazmadan önce ad soyad ve telefonunu girer. IsPhoneAskedAfterAnswer: aynı bilgiler ilk
/// cevaptan sonra istenir, girmeden de yazılabilir; yetkiliye bildirmede zorunludur. İkisi birlikte açılmaz (önce isteniyorsa
/// sonra istenmez), verilmeyen korunur; yeni widget'ta ilk cevaptan sonra istenir. LauncherText: sohbet düğmesinin
/// yanında çıkan balonun yazısı (en fazla 80 karakter; boşsa balon çıkmaz). IsLauncherTextEnabled: balon sayfa açılınca
/// kendiliğinden çıksın; verilmezse kayıtlı değer korunur (yeni widget'ta açık).
/// WorkingHours (müşteri temsilcisi mesai saatleri) verilmezse kayıtlı değer korunur.
/// MaxAiCostPerChat: bir sohbette yapay zekâya harcanabilecek en fazla tutar (TL); boşsa sınır yoktur.
/// VisibilityMode: sohbet sitede her zaman (always), yalnız mesai saatlerinde (within) ya da yalnız mesai dışında (outside)
/// görünür; saatler WorkingHours günleridir. Verilmezse kayıtlı değer korunur.
/// Shortcuts (yönlendirmeler) verilmezse kayıtlı değer korunur; boş liste bütün yönlendirmeleri kaldırır.
/// IsTeaserShortcutsEnabled: dokunmatik ekranda sohbet düğmesindeki yönlendirmeler karşılama balonunun altında da durur.
/// Verilmezse kayıtlı değer korunur (yeni widget'ta açık).
/// CriticalStock: sohbette satılabilir stok bulunurken sitedeki stoktan her varyant için düşülen adet (0: düşülmez).
/// Verilmezse kayıtlı değer korunur.
/// IsOutOfStockImageSearchEnabled: resimle arama stokta olmayan ürünlerin görsellerini de tarar; kapalıyken yalnız stoktakiler
/// taranır. Verilmezse kayıtlı değer korunur (yeni widget'ta kapalı).
/// ThemeCode: sohbet penceresinin hazır görünümü (Tasarım Ayarları'ndaki aktif bir temanın kodu, örn. classic). Verilmezse kayıtlı değer korunur.
/// PrivacyNoticeUrl: mağazanın KVKK aydınlatma metninin adresi (yalnız https, en fazla 500 karakter). Verilmezse kayıtlı
/// değer korunur; boş metin bağlantıyı kaldırır.
/// IsPrivacyConsentRequired: ad / telefon istenen formlarda metin zorunlu onay kutusuyla istenir. Verilmezse kayıtlı değer
/// korunur (yeni widget'ta kapalı); açıkken aydınlatma metninin adresi boş kalamaz (STOREFRONT_210).
/// LauncherStyle: sitedeki sohbet düğmesinin biçimi; round (yuvarlak simge), bar (başlıklı çubuk) ya da logo (LogoUrl'deki
/// logo ve "AI" etiketi; logo yoksa yuvarlak simge). Verilmezse kayıtlı
/// değer korunur.
/// IsStockAlertEnabled: asistan stokta olmayan ürün için "gelince haber ver" isteği alır. IsPriceAlertEnabled: ürünün fiyatı
/// düşünce haber isteği alır. IsTransferFollowUpEnabled: sohbetten havaleyle verilen siparişin ödemesi onaylanınca müşteriye
/// yazılır, TransferReminderHours (1-168) saat içinde gelmezse bir kez hatırlatılır; IsTransferSmsEnabled: bu mesajlar SMS ile
/// de gider. Verilmeyen ayar korunur. SMS gönderen bir özellik istekte açılıyorsa StockAlertSmsCompanyExtensionId (ortak SMS
/// terminali) zorunludur. Havale takibi açılırken sohbette havale / EFT sunulduğu denetlenir.
/// ProductAlertChannel (StorefrontProductAlertChannels): gelince haber ve fiyat haberi nasıl gider; sms (varsayılan), email ya da
/// both (ziyaretçi seçer). Yalnız email'de haber verme SMS terminali istemez. Verilmezse korunur.
/// IsPhoneVerificationEnabled: siparişten önce telefon SMS koduyla doğrulanır; açılırken şirketin açık SMS terminali aranır.
/// IsOrderStatusEnabled: asistan, siparişinin kendisine ait olduğunu doğrulayan ziyaretçiye siparişlerinin durumunu gösterir.
/// OrderStatusVerifyMethod: nasıl doğrulanır (Domain.Enums.OrderVerifyMethods): sms (SMS kodu), phone (sipariş numarası + siparişteki
/// telefon), both (ziyaretçi seçer); verilmezse korunur (yeni widget'ta sms). Açıkken ve SMS yolu da açıksa
/// OrderStatusSmsCompanyExtensionId (kodu gönderen SMS terminali) zorunludur. Verilmezse ikisi de korunur.
/// IsSizeAdviceEnabled: "Bedenimi Bul" açık; asistan sohbette boy ve kiloya göre beden önerir, kapalıyken beden hiç önerilmez.
/// IsSizeFinderEnabled: sitenin ürün sayfasında "Bedenimi Bul" düğmesi de görünür (yalnız IsSizeAdviceEnabled açıkken). İkisi de
/// verilmezse kayıtlı değer korunur (yeni widget'ta açık).
/// IsSizeFinderInChat: düğme müşteriyi sohbete aktarır; değilse beden sayfadaki pencerede söylenir. Verilmezse kayıtlı değer korunur
/// (yeni widget'ta açık).
/// IsSizeFinderContactRequired: "Bedenimi Bul" bedeni söylemeden önce ad soyad ve telefon ister (iki yolda da); kapalıyken beden formu
/// doğrudan gelir. Verilmezse kayıtlı değer korunur (yeni widget'ta açık).
/// IsOperatorRequestEnabled: asistan çözemediği konuda "Yetkiliye bildireyim mi?" diye sorar. Verilmezse kayıtlı değer korunur
/// (yeni widget'ta açık).
/// IsOrderCancelEnabled: telefonunu doğrulayan ziyaretçi siparişini sohbetten iptal edebilir; yalnız sipariş durumu açıkken
/// çalışır. OrderCancelMode: cancel (sipariş sitede hemen iptal edilir) ya da request (iptal talebi olur, mağaza sonuçlandırır).
/// Verilmeyen korunur. OrderCancelStatusCodes: iptal edilebilecek siparişlerin sitedeki durum kodları
/// (StorefrontSourceOptionResponse.OrderCancelStatuses'tan); iptal açıkken en az biri seçilir. Verilmezse kayıtlı seçim korunur,
/// hiç seçilmediyse ve site değişince sitenin önerilen durumları geçerlidir. İptal hemen yapılacaksa, açılırken bağlantının sitede
/// sipariş iptal etme izni denetlenir.
/// OrderSourceName: sohbetten verilen siparişin sitedeki kaynağı (en fazla 50 karakter). Verilmezse kayıtlı değer korunur; boş
/// metin sitenin varsayılan kaynağına (DefaultOrderSource) döner.
/// IsCartReminderEnabled: siparişe dönmeyen sepet için, kampanya SMS'ine izin veren ziyaretçiye son hareketinden
/// CartReminderHours (1-72) saat sonra bir kez SMS gider; izin formlarda sorulur. Ortak SMS terminalini kullanır. Verilmeyen korunur.
/// IsAdvertSmsConsentAsked: izin formlarda sorulur (yeni widget'ta açık); kapalıyken kutu çıkmaz, hatırlatma yalnız önceden izin
/// vermiş müşteriye gider. Verilmezse kayıtlı değer korunur.
/// IsProductPairingEnabled: sepete eklenen ürünün yanında birlikte alınan ürünler önerilir. Verilmezse kayıtlı değer korunur.
/// IsCombinationEnabled: mağazanın sitesinde tanımladığı kombinler önerilir (sepete eklenen ürünün yanında ve asistanın
/// cevaplarında); kombini olan üründe birlikte alınanların yerine geçer. Verilmezse kayıtlı değer korunur (yeni widget'ta kapalı).
/// AssistantMode: sitenin ne yaptığı (StorefrontCodes.AssistantModes); ürün satmayan sitede ürün ve sipariş özellikleri sunulmaz,
/// ayarları kayıtlı kalır. Verilmezse kayıtlı değer korunur (yeni widget'ta sales). IsLeadFormEnabled: asistan teklif, demo ya da
/// görüşme isteyene talep formu gösterir; her çalışma şeklinde açılabilir. Verilmezse korunur (yeni widget'ta kapalı).
/// PageTeasers: ürün sayfasında ve sepette kendiliğinden açılan balonlar; verilmeyen sayfanın kaydı korunur.
/// Coupon: kurala bağlı kupon; açılırken ya da kupon değişince kupon siteden okunup denetlenir. Verilmezse kayıtlı ayar korunur.
/// ChatTools: sohbetteki araçlar (fotoğraf, sesli mesaj, puanlama, cevap değerlendirme). Verilmezse kayıtlı ayar korunur (yeni
/// widget'ta hepsi açık).
/// LogoUrl: asistanın simgesi yerine görünen logo (yalnız https, en fazla 500 karakter). Subtitle: sohbet başlığının altındaki
/// yazı (en fazla 40 karakter). İkisi de verilmezse kayıtlı değer korunur; boş metin hazır simgeye / metne döner.
/// LauncherDelaySeconds: karşılama balonunun sayfa açıldıktan kaç saniye sonra çıkacağı (1-300). Verilmezse kayıtlı değer korunur.
/// IsOrderReturnEnabled: telefonunu doğrulayan ziyaretçi sohbetten iade talebi (para iadesi, hediye çeki gibi değişim dışındaki
/// işlemler), IsOrderExchangeEnabled: değişim talebi (yerine başka beden / renk) açabilir; ikisi ayrı açılır, yalnız sipariş
/// durumu açıkken çalışır. Biri açılırken şirketin Sipariş Takip &amp; İade lisansı ve sitenin orada açık olduğu denetlenir.
/// Verilmeyen korunur.
/// OperatorWait: idare etme modu; yetkiliye bildirilen talebe cevap yazılmazsa müşteriye giden mesaj. Verilmezse korunur.
/// IsOrderEnabled: sohbetten sipariş alınır; kapalıyken asistan ürün danışmanıdır. Açılırken (ya da site değişince) siteye sipariş
/// yazılabildiği denetlenir. Verilmezse korunur; yeni widget'ta ve site değişince sitenin varsayılanı geçerlidir.
/// Shipping: sohbetten verilen siparişin kargo ücreti ve ücretsiz kargo sınırı (StorefrontShippingFeeSettings). Verilmezse korunur.
/// IsPoweredByEnabled: sohbetin altında "Powered by" bağlantısı görünür. PoweredByUrl: bağlantının adresi (yalnız https, en fazla
/// 500 karakter); boş metin hazır adrese (DefaultPoweredByUrl) döner. İkisi de verilmezse kayıtlı değer korunur (yeni widget'ta
/// açık, hazır adres).
/// MessageFooter: asistanın her cevabının sonuna olduğu gibi eklenen kelime, cümle ya da emoji (en fazla 200 karakter, tek
/// satır). AddFooterToOperatorMessages: metin temsilcinin Sohbetler'den yazdığı mesajlara da eklenir. Verilmeyen korunur; boş
/// metin kaldırır.
/// DeliveryEstimate: ürün sayfasındaki "Ne Zaman Gelir?" ve teslim süreleri (StorefrontDeliveryEstimateSettings).
/// IsCombinePageToolEnabled: ürün sayfasındaki "Kombinini Gör". İkisi de verilmezse korunur (yeni widget'ta kapalı).
/// IsStockAlertPageButtonEnabled: "Gelince haber ver" ürün sayfasında kendi düğmesiyle de görünür; IsTryOnPageButtonEnabled: tahmini
/// görsel ürün sayfasında "Üzerimde Gör" düğmesiyle de sunulur. Kapalıyken yalnız sohbette çalışırlar. Verilmezse korunur (yeni
/// widget'ta açık).
/// IsStockAlertContactRequired / IsCombineContactRequired / IsTryOnContactRequired: ürün sayfasındaki "Gelince Haber Ver", "Kombinini
/// Gör", "Üzerimde Gör" düğmesi aracı göstermeden önce ad soyad ve telefon ister ("Bedenimi Bul"da IsSizeFinderContactRequired, "Ne
/// Zaman Gelir?"de DeliveryEstimate.IsContactRequired). Verilmezse korunur (yeni widget'ta açık).
/// IsStockAlertInChat / IsCombineInChat / IsTryOnInChat: bu düğmeler müşteriyi sohbete aktarır; kapalıyken araç sayfadaki
/// penceredir, sohbete bir şey yazılmaz ("Bedenimi Bul"da IsSizeFinderInChat, "Ne Zaman Gelir?"de DeliveryEstimate.IsInChat).
/// Verilmezse korunur (yeni widget'ta açık).
/// IsTestMode: sohbet sitede yayınlanmaz; yalnız panelin önizlemesinde ve sitede ?bgz_test=1 ile açılan tarayıcıda görünür. Verilmezse
/// korunur (yeni widget'ta kapalı).
/// IsComplaintRecordEnabled: asistan ziyaretçinin şikâyetini Müşteri Şikâyetleri'ne kendiliğinden kaydeder; her çalışma şeklinde
/// vardır. Verilmezse korunur (yeni widget'ta açık).
/// </summary>
public record SaveStorefrontWidgetRequest(
    Guid CompanyExtensionId,
    IReadOnlyList<string> AllowedDomains,
    string Position,
    string Title,
    string? WelcomeMessage,
    string? AccentColor,
    bool IsPhoneVerificationEnabled,
    string? BankTransferInfo,
    int? ShippingCompanyExternalId,
    bool IsActive,
    bool? IsPhoneRequiredBeforeChat = null,
    string? LauncherText = null,
    StorefrontWorkingHoursSettings? WorkingHours = null,
    decimal? MaxAiCostPerChat = null,
    string? VisibilityMode = null,
    IReadOnlyList<StorefrontShortcutSetting>? Shortcuts = null,
    int? CriticalStock = null,
    bool? IsLauncherTextEnabled = null,
    string? ThemeCode = null,
    string? PrivacyNoticeUrl = null,
    string? LauncherStyle = null,
    bool? IsStockAlertEnabled = null,
    Guid? StockAlertSmsCompanyExtensionId = null,
    bool? IsOrderStatusEnabled = null,
    Guid? OrderStatusSmsCompanyExtensionId = null,
    bool? IsPriceAlertEnabled = null,
    bool? IsTransferFollowUpEnabled = null,
    bool? IsTransferSmsEnabled = null,
    int? TransferReminderHours = null,
    bool? IsSizeAdviceEnabled = null,
    bool? IsSizeFinderEnabled = null,
    bool? IsSizeFinderInChat = null,
    bool? IsSizeFinderContactRequired = null,
    bool? IsOperatorRequestEnabled = null,
    bool? IsOrderCancelEnabled = null,
    string? OrderCancelMode = null,
    IReadOnlyList<string>? OrderCancelStatusCodes = null,
    string? OrderSourceName = null,
    bool? IsCartReminderEnabled = null,
    int? CartReminderHours = null,
    bool? IsAdvertSmsConsentAsked = null,
    bool? IsProductPairingEnabled = null,
    IReadOnlyList<StorefrontPageTeaserSetting>? PageTeasers = null,
    StorefrontCouponSetting? Coupon = null,
    StorefrontChatToolSettings? ChatTools = null,
    string? LogoUrl = null,
    string? Subtitle = null,
    int? LauncherDelaySeconds = null,
    bool? IsOrderReturnEnabled = null,
    StorefrontOperatorWaitSettings? OperatorWait = null,
    bool? IsOrderEnabled = null,
    bool? IsPhoneAskedAfterAnswer = null,
    bool? IsOrderExchangeEnabled = null,
    StorefrontShippingFeeSettings? Shipping = null,
    bool? IsTeaserShortcutsEnabled = null,
    bool? IsPoweredByEnabled = null,
    string? PoweredByUrl = null,
    string? MessageFooter = null,
    bool? AddFooterToOperatorMessages = null,
    bool? IsPrivacyConsentRequired = null,
    bool? IsCombinationEnabled = null,
    string? AssistantMode = null,
    bool? IsLeadFormEnabled = null,
    StorefrontDeliveryEstimateSettings? DeliveryEstimate = null,
    bool? IsCombinePageToolEnabled = null,
    bool? IsStockAlertPageButtonEnabled = null,
    bool? IsTryOnPageButtonEnabled = null,
    bool? IsStockAlertContactRequired = null,
    bool? IsCombineContactRequired = null,
    bool? IsTryOnContactRequired = null,
    bool? IsStockAlertInChat = null,
    bool? IsCombineInChat = null,
    bool? IsTryOnInChat = null,
    bool? IsTestMode = null,
    bool? IsComplaintRecordEnabled = null,
    string? OrderStatusVerifyMethod = null,
    string? ProductAlertChannel = null,
    bool? IsOutOfStockImageSearchEnabled = null);
