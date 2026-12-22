using System;
using Domain.Entities.Common;
using Storefront.Domain.Constants;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontWidgets — şirketin sitesine gömülen sohbet widget'ı (şirket başına tek kayıt).
/// <see cref="PublicKey"/> script'e yazılır ve gizli değildir; erişim izinli domain kontrolüyle sınırlanır.
/// </summary>
public class StorefrontWidget : BaseEntity
{
    public Guid CompanyId { get; set; }
    /// <summary>Widget'ın bağlı olduğu site: e-ticaret eklentisi ya da firmanın kendi sitesi (StorefrontCodes.SourceProviders).</summary>
    public Guid CompanyExtensionId { get; set; }
    /// <summary>Sitenin ne yaptığı (<see cref="StorefrontCodes.AssistantModes"/>); ürün satmayan sitede ürün ve sipariş özellikleri sunulmaz.</summary>
    public string AssistantMode { get; set; } = StorefrontCodes.AssistantModes.Sales;
    /// <summary>Asistan teklif, demo ya da görüşme isteyen ziyaretçiye talep formunu gösterir (varsayılan kapalı); talepler Talepler ekranına düşer.</summary>
    public bool IsLeadFormEnabled { get; set; }
    /// <summary>
    /// Asistan ziyaretçinin şikâyetini Müşteri Şikâyetleri'ne kendiliğinden kaydeder (varsayılan açık). Kapalıyken asistana şikâyet
    /// kaydetme aracı verilmez; Sohbetler'den elle kayıt sürer.
    /// </summary>
    public bool IsComplaintRecordEnabled { get; set; } = true;
    public string PublicKey { get; set; } = string.Empty;
    /// <summary>Virgülle ayrılmış alan adları (www'siz, küçük harf).</summary>
    public string AllowedDomains { get; set; } = string.Empty;
    public string Position { get; set; } = "right";
    public string Title { get; set; } = string.Empty;
    public string? WelcomeMessage { get; set; }
    /// <summary>Sohbet düğmesinin yanında çıkan balonun yazısı; boşsa balon çıkmaz.</summary>
    public string? LauncherText { get; set; }
    /// <summary>Balon sayfa açılınca kendiliğinden çıksın (varsayılan açık); kapalıyken yazı kayıtlı kalır.</summary>
    public bool IsLauncherTextEnabled { get; set; } = true;
    /// <summary>
    /// Dokunmatik ekranda (telefon, tablet) "sohbet düğmesinde göster"i açık yönlendirmeler karşılama balonunun altında durur
    /// (varsayılan açık). Kapalıyken balonda yalnız yazı vardır; bilgisayardaki yelpaze ve sohbetin başındaki düğmeler sürer.
    /// </summary>
    public bool IsTeaserShortcutsEnabled { get; set; } = true;
    /// <summary>Sitedeki sohbet düğmesinin biçimi (StorefrontCodes.LauncherStyles): yuvarlak simge, başlıklı çubuk ya da logo.</summary>
    public string LauncherStyle { get; set; } = "round";
    /// <summary>Karşılama balonunun sayfa açıldıktan kaç saniye sonra çıkacağı.</summary>
    public int LauncherDelaySeconds { get; set; } = 3;
    /// <summary>Mağazanın logosu (https); sohbette asistanın simgesi yerine görünür. Boşsa hazır simge çizilir.</summary>
    public string? LogoUrl { get; set; }
    /// <summary>Sohbet başlığının altındaki yazı; boşsa hazır metin kullanılır.</summary>
    public string? Subtitle { get; set; }
    /// <summary>Sohbetin altında "Powered by" bağlantısı görünsün (varsayılan açık).</summary>
    public bool IsPoweredByEnabled { get; set; } = true;
    /// <summary>"Powered by" bağlantısının adresi (https); boşsa <see cref="StorefrontCodes.PoweredBy.DefaultUrl"/>.</summary>
    public string? PoweredByUrl { get; set; }
    /// <summary>
    /// Asistanın her cevabının sonuna olduğu gibi eklenen kelime, cümle ya da emoji; boşsa eklenmez. Temsilcinin mesajına yalnız
    /// <see cref="AddFooterToOperatorMessages"/> açıksa eklenir.
    /// </summary>
    public string? MessageFooter { get; set; }
    /// <summary>Açıksa <see cref="MessageFooter"/> temsilcinin Sohbetler'den yazdığı mesajların sonuna da eklenir (gönderilirken).</summary>
    public bool AddFooterToOperatorMessages { get; set; }
    public string? AccentColor { get; set; }
    /// <summary>Sohbet penceresinin hazır görünümü (StorefrontCodes.WidgetThemes); renk <see cref="AccentColor"/>'dan gelir.</summary>
    public string ThemeCode { get; set; } = "classic";
    public bool IsPhoneVerificationEnabled { get; set; }
    /// <summary>Ziyaretçi sohbete yazmadan önce cep telefonunu girer; telefon oturuma yazılır.</summary>
    public bool IsPhoneRequiredBeforeChat { get; set; }
    /// <summary>
    /// Ad soyad ve telefon ilk cevaptan sonra istenir (yeni widget'ta açık). Ziyaretçi girmeden de yazabilir; yetkiliye bildirmede
    /// zorunludur. <see cref="IsPhoneRequiredBeforeChat"/> açıkken geçerli değildir.
    /// </summary>
    public bool IsPhoneAskedAfterAnswer { get; set; } = true;
    /// <summary>Mağazanın KVKK aydınlatma metni (https); ad / telefon istenen formlarda bağlantı olarak gösterilir. Boşsa gösterilmez.</summary>
    public string? PrivacyNoticeUrl { get; set; }
    /// <summary>
    /// Ad / telefon istenen formlarda KVKK aydınlatma metni zorunlu onay kutusuyla istenir; işaretlenmeden form gönderilmez.
    /// Yalnız <see cref="PrivacyNoticeUrl"/> doluyken açılabilir (varsayılan kapalı: yalnız bağlantı gösterilir).
    /// </summary>
    public bool IsPrivacyConsentRequired { get; set; }
    public string? BankTransferInfo { get; set; }
    /// <summary>Siparişin gönderileceği Ticimax kargo firması (KargoFirmaId).</summary>
    public int? ShippingCompanyExternalId { get; set; }
    /// <summary>Sohbetten verilen siparişe eklenen kargo ücreti (TL, KDV dahil); boş ya da 0 ise ücret alınmaz.</summary>
    public decimal? ShippingFee { get; set; }
    /// <summary>Ürün toplamı (kupon indirimi düşülmüş) bu tutar ve üzerindeyse kargo ücretsizdir; boşsa her siparişte ücret alınır.</summary>
    public decimal? FreeShippingMinTotal { get; set; }
    /// <summary>
    /// Sohbetten verilen siparişin sitedeki kaynağı (Ticimax SiparisKaynagi). Boşsa platformun varsayılanı yazılır
    /// (IStorefrontOrderGateway.DefaultOrderSource). E-Ticaret SMS bu adı asistanın kaynağı olarak tanır.
    /// </summary>
    public string? OrderSourceName { get; set; }
    /// <summary>Müşteri temsilcisi mesai saatleri ziyaretçiye bildirilsin.</summary>
    public bool IsWorkingHoursEnabled { get; set; }
    /// <summary>Açık günler ve saatleri (JSON; gün 1 Pazartesi ... 7 Pazar, Türkiye saati); listede olmayan gün kapalıdır.</summary>
    public string? WorkingHoursJson { get; set; }
    /// <summary>Mesai dışında temsilciye yazan ziyaretçiye giden metin; boşsa hazır metin kullanılır.</summary>
    public string? OutOfHoursMessage { get; set; }
    /// <summary>
    /// Sohbetin sitede göründüğü zaman (StorefrontCodes.VisibilityModes): her zaman, yalnız mesai saatlerinde ya da yalnız
    /// mesai dışında. Saatler <see cref="WorkingHoursJson"/>'dan okunur; mesai bildirimi kapalı olsa da geçerlidir.
    /// </summary>
    public string VisibilityMode { get; set; } = "always";
    /// <summary>Bir sohbette yapay zekâya harcanabilecek en fazla tutar (TL); boşsa sınır yoktur.</summary>
    public decimal? MaxAiCostPerChat { get; set; }
    /// <summary>
    /// Kritik stok: sitedeki stok gerçeği tutmayabilir diye her varyantın satılmayan son adetleri. Sohbette satılabilir stok
    /// "sitedeki stok - kritik stok"tur; 0 ise stoğun tamamı satılır.
    /// </summary>
    public int CriticalStock { get; set; }
    /// <summary>
    /// Resimle arama stokta olmayan ürünlerin görsellerini de tarar (varsayılan kapalı: yalnız stoktakiler taranır, Qdrant'ta yer
    /// tutmasın diye). Kapatılınca stoksuz ürünlerin vektörleri görsel tarama işinde silinir.
    /// </summary>
    public bool IsOutOfStockImageSearchEnabled { get; set; }
    /// <summary>"Gelince haber ver": asistan stokta olmayan ürün için haber isteği alır (varsayılan kapalı).</summary>
    public bool IsStockAlertEnabled { get; set; }
    /// <summary>
    /// "Gelince haber ver" sitenin ürün sayfasında kendi düğmesiyle de görünür (varsayılan açık); kapalıyken yalnız sohbette sunulur.
    /// </summary>
    public bool IsStockAlertPageButtonEnabled { get; set; } = true;
    /// <summary>
    /// Ürün sayfasındaki "Gelince Haber Ver" düğmesi bedenleri göstermeden önce ad soyad ve telefon ister (varsayılan açık). Kapalıyken
    /// bedenler doğrudan gelir; haberin gideceği telefonu ya da e-postayı kart sorar.
    /// </summary>
    public bool IsStockAlertContactRequired { get; set; } = true;
    /// <summary>
    /// Ürün sayfasındaki "Gelince Haber Ver" müşteriyi sohbete aktarır (varsayılan açık). Kapalıyken beden seçimi ve kayıt sayfadaki
    /// pencerededir (storefront-chat/stock-alert), sohbete bir şey yazılmaz.
    /// </summary>
    public bool IsStockAlertInChat { get; set; } = true;
    /// <summary>
    /// Asistanın haber SMS'lerinin gideceği terminal (şirketin NetGSM / Telsam eklentisi). "Gelince haber ver", "fiyatı düşünce
    /// haber ver", havale takibi ve sepet hatırlatmasının SMS'i ortak kullanır; biri açıkken zorunludur (haber verme yalnız SMS yolu
    /// açıkken: <see cref="ProductAlertChannel"/>).
    /// </summary>
    public Guid? StockAlertSmsCompanyExtensionId { get; set; }
    /// <summary>"Fiyatı düşünce haber ver": asistan ürünün fiyatını bekleyen ziyaretçinin haber isteğini alır (varsayılan kapalı).</summary>
    public bool IsPriceAlertEnabled { get; set; }
    /// <summary>
    /// "Gelince haber ver" ve "fiyatı düşünce haber ver" ziyaretçiye nasıl gider (StorefrontProductAlertChannels): sms (varsayılan),
    /// email (SMS terminali gerekmez) ya da both (ziyaretçi kartta seçer).
    /// </summary>
    public string ProductAlertChannel { get; set; } = StorefrontProductAlertChannels.Sms;
    /// <summary>Havale takibi: sohbetten havaleyle verilen siparişin ödemesi bildirilir, gecikirse hatırlatılır (varsayılan kapalı).</summary>
    public bool IsTransferFollowUpEnabled { get; set; }
    /// <summary>Havale takibinde sohbete yazılan mesaj SMS ile de gönderilsin.</summary>
    public bool IsTransferSmsEnabled { get; set; }
    /// <summary>Siparişten kaç saat sonra ödemenin hatırlatılacağı.</summary>
    public int TransferReminderHours { get; set; } = 24;
    /// <summary>
    /// Yarım kalan sepet hatırlatması: siparişe dönmeyen sepet için, izin veren ziyaretçiye bir kez SMS gider (varsayılan kapalı).
    /// </summary>
    public bool IsCartReminderEnabled { get; set; }
    /// <summary>Ziyaretçinin son hareketinden kaç saat sonra hatırlatılacağı.</summary>
    public int CartReminderHours { get; set; } = 3;
    /// <summary>
    /// Telefon istenen formlarda kampanya ve hatırlatma SMS'i izni sorulur (varsayılan açık; yalnız sepet hatırlatması açıkken).
    /// Kapalıyken kutu hiçbir formda çıkmaz, yeni izin toplanmaz; hatırlatma yalnız daha önce izin vermiş müşteriye gider.
    /// </summary>
    public bool IsAdvertSmsConsentAsked { get; set; } = true;
    /// <summary>Sepete eklenen ürünün yanında, sitenin siparişlerinde birlikte alınan ürünler önerilir (varsayılan kapalı).</summary>
    public bool IsProductPairingEnabled { get; set; }
    /// <summary>Birlikte alınan ürünlerin son çıkarıldığı an (UTC); boşsa henüz çıkarılmadı.</summary>
    public DateTime? ProductPairsDate { get; set; }
    /// <summary>Son hesaplamada bakılan sipariş sayısı.</summary>
    public int ProductPairsOrderCount { get; set; }
    /// <summary>Mağazanın sitesinde tanımladığı kombinler sepete eklenen ürünün yanında ve asistanın cevaplarında önerilir (varsayılan kapalı).</summary>
    public bool IsCombinationEnabled { get; set; }
    /// <summary>Asistan, telefonunu SMS koduyla doğrulayan ziyaretçiye siparişlerinin durumunu gösterir (varsayılan kapalı).</summary>
    public bool IsOrderStatusEnabled { get; set; }
    /// <summary>
    /// Sipariş durumu için doğrulama kodunu gönderen terminal (şirketin NetGSM / Telsam eklentisi); özellik açıkken, SMS yolu da
    /// açıksa (<see cref="OrderStatusVerifyMethod"/>) zorunludur.
    /// </summary>
    public Guid? OrderStatusSmsCompanyExtensionId { get; set; }
    /// <summary>
    /// Ziyaretçi siparişine nasıl ulaşır (Domain.Enums.OrderVerifyMethods): sms (SMS kodu, varsayılan), phone (sipariş numarası +
    /// siparişteki telefon numarası; SMS gönderilmez), both (ziyaretçi seçer). Kart işlemleri de uygular.
    /// </summary>
    public string OrderStatusVerifyMethod { get; set; } = global::Domain.Enums.OrderVerifyMethods.Sms;
    /// <summary>
    /// Sohbetten sepet ve sipariş alınır. Kapalıyken asistan ürün danışmanıdır: ürünü bulur, anlatır ve sitedeki sayfasını açar;
    /// verilmiş siparişlerin durumu, iptali ve havale takibi sürer. Yeni widget'ta platforma göre başlar (ikas'ta kapalı).
    /// </summary>
    public bool IsOrderEnabled { get; set; } = true;
    /// <summary>
    /// Telefonunu doğrulayan ziyaretçi siparişini sohbetten iptal edebilir (varsayılan kapalı). Yalnız
    /// <see cref="IsOrderStatusEnabled"/> açıkken çalışır: iptal düğmesi sipariş durumu kartındadır.
    /// </summary>
    public bool IsOrderCancelEnabled { get; set; }
    /// <summary>İptal hemen mi yapılır, mağazaya talep olarak mı gider (<see cref="StorefrontCodes.OrderCancelModes"/>).</summary>
    public string OrderCancelMode { get; set; } = StorefrontCodes.OrderCancelModes.Cancel;
    /// <summary>
    /// Sohbetten iptal edilebilecek siparişlerin sitedeki durum kodları, virgülle ayrılmış (Ticimax "0,1,3", ikas
    /// "WAITING_PAYMENT,UNFULFILLED"). Null: mağaza seçmedi, platformun önerdiği durumlar geçerlidir. Site değişince sıfırlanır.
    /// </summary>
    public string? OrderCancelStatusCodes { get; set; }
    /// <summary>
    /// Telefonunu doğrulayan ziyaretçi sohbetten iade talebi açabilir: para iadesi, hediye çeki gibi değişim dışındaki işlemler
    /// (varsayılan kapalı). Talep Sipariş Takip &amp; İade'ye düşer. Yalnız <see cref="IsOrderStatusEnabled"/> açıkken çalışır.
    /// </summary>
    public bool IsOrderReturnEnabled { get; set; }
    /// <summary>
    /// Telefonunu doğrulayan ziyaretçi sohbetten değişim talebi açabilir: ürünün yerine başka beden / renk ister (varsayılan
    /// kapalı). İade talebinden ayrı açılır; talep yine Sipariş Takip &amp; İade'ye düşer. Yalnız <see cref="IsOrderStatusEnabled"/>
    /// açıkken çalışır.
    /// </summary>
    public bool IsOrderExchangeEnabled { get; set; }
    /// <summary>Asistan çözemediği konuda "Yetkiliye bildireyim mi?" diye sorar (varsayılan açık).</summary>
    public bool IsOperatorRequestEnabled { get; set; } = true;
    /// <summary>
    /// İdare etme modu: yetkiliye bildirilen talebe <see cref="OperatorWaitMinutes"/> içinde cevap yazılmazsa müşteriye bir kez
    /// talebinin iletildiği yazılır (varsayılan kapalı). Yalnız <see cref="IsOperatorRequestEnabled"/> açıkken çalışır.
    /// </summary>
    public bool IsOperatorWaitMessageEnabled { get; set; }
    public int OperatorWaitMinutes { get; set; } = 15;
    /// <summary>İdare etme modunda yazılan metin; boşsa hazır metin.</summary>
    public string? OperatorWaitMessage { get; set; }
    /// <summary>
    /// "Bedenimi Bul" (beden önerisi) açık (varsayılan açık): asistan sohbette boy ve kiloya göre beden önerir (recommend_size).
    /// Kapalıyken sohbette de ürün sayfasında da beden önerilmez. Ürün sayfasındaki düğmesi ayrıca <see cref="IsSizeFinderEnabled"/>'dır.
    /// </summary>
    public bool IsSizeAdviceEnabled { get; set; } = true;
    /// <summary>
    /// Sitenin ürün sayfasında "Bedenimi Bul" düğmesi görünsün (varsayılan açık); yalnız <see cref="IsSizeAdviceEnabled"/> açıkken.
    /// Kapalıyken beden yalnız sohbette önerilir.
    /// </summary>
    public bool IsSizeFinderEnabled { get; set; } = true;
    /// <summary>
    /// "Bedenimi Bul" müşteriyi sohbete aktarır (varsayılan açık); kapalıysa beden ürün sayfasındaki pencerede söylenir, sohbet
    /// açılmaz. Ad soyad ve telefonun istenip istenmediği <see cref="IsSizeFinderContactRequired"/>'dadır.
    /// </summary>
    public bool IsSizeFinderInChat { get; set; } = true;
    /// <summary>
    /// "Bedenimi Bul" bedeni söylemeden önce ad soyad ve telefon ister (varsayılan açık); iki yolda da (sohbet / sayfadaki pencere)
    /// geçerlidir. Kapalıyken form doğrudan gelir. "Sohbetten önce telefon" açıksa sohbet yolunda o ayar yine çalışır.
    /// </summary>
    public bool IsSizeFinderContactRequired { get; set; } = true;
    /// <summary>
    /// Ürün sayfasındaki düğmede "Ne Zaman Gelir?" ve teslim süreleri (JSON, StorefrontDeliveryEstimateSettings); boşsa hiç
    /// kaydedilmemiştir, araç kapalıdır.
    /// </summary>
    public string? DeliveryEstimateJson { get; set; }
    /// <summary>
    /// Ürün sayfasındaki düğmede "Kombinini Gör" (varsayılan kapalı): mağazanın kombini, yoksa sitenin siparişlerinde birlikte
    /// alınanlar sohbette gösterilir.
    /// </summary>
    public bool IsCombinePageToolEnabled { get; set; }
    /// <summary>"Kombinini Gör" ürünleri göstermeden önce ad soyad ve telefon ister (varsayılan açık); kapalıyken ürünler doğrudan gelir.</summary>
    public bool IsCombineContactRequired { get; set; } = true;
    /// <summary>
    /// "Kombinini Gör" müşteriyi sohbete aktarır (varsayılan açık). Kapalıyken ürünler sayfadaki penceredir (storefront-chat/combination),
    /// sohbete bir şey yazılmaz; ürünler sitede açılır.
    /// </summary>
    public bool IsCombineInChat { get; set; } = true;
    /// <summary>Ziyaretçi fotoğraf gönderip ürün arayabilir (varsayılan açık); sunucuda resimle arama kapalıysa etkisi yoktur.</summary>
    public bool IsPhotoEnabled { get; set; } = true;
    /// <summary>Ziyaretçi sesli mesaj gönderebilir (varsayılan açık); sunucuda yazıya dökme kapalıysa etkisi yoktur.</summary>
    public bool IsVoiceEnabled { get; set; } = true;
    /// <summary>Sohbetin sonunda puan istenir, başlıkta yıldız durur (varsayılan açık).</summary>
    public bool IsRatingEnabled { get; set; } = true;
    /// <summary>Asistanın cevabının altında Yeterli / Yetersiz düğmeleri durur (varsayılan açık).</summary>
    public bool IsFeedbackEnabled { get; set; } = true;
    /// <summary>
    /// Ziyaretçi ürünün kendisinde nasıl duracağını tahmini görselle görebilir (varsayılan kapalı; AI kredisi harcar). Sunucuda görsel
    /// üretme yoksa etkisi yoktur.
    /// </summary>
    public bool IsTryOnEnabled { get; set; }
    /// <summary>
    /// Tahmini görsel sitenin ürün sayfasında "Üzerimde Gör" düğmesiyle de sunulur (varsayılan açık); kapalıyken yalnız sohbette.
    /// </summary>
    public bool IsTryOnPageButtonEnabled { get; set; } = true;
    /// <summary>"Üzerimde Gör" düğmesi formu göstermeden önce ad soyad ve telefon ister (varsayılan açık); kapalıyken form doğrudan gelir.</summary>
    public bool IsTryOnContactRequired { get; set; } = true;
    /// <summary>
    /// "Üzerimde Gör" müşteriyi sohbete aktarır (varsayılan açık). Kapalıyken form ve hazırlanan görsel sayfadaki penceredir
    /// (storefront-chat/try-on), sohbete bir şey yazılmaz.
    /// </summary>
    public bool IsTryOnInChat { get; set; } = true;
    /// <summary>Mağazanın bir günde (Türkiye günü) oluşturulabilecek tahmini görsel sayısı; dolunca o gün yenisi oluşturulmaz.</summary>
    public int TryOnDailyLimit { get; set; } = 20;
    /// <summary>
    /// Tahmini görsel yalnız ziyaretçinin fotoğrafında hazırlanır (varsayılan açık): fotoğrafsız görsel, boy ve kiloya göre model
    /// üzerinde görsel olmaz; fotoğrafa uygulanmayan ürünlerde (iç giyim, mayo) görsel hazırlanmaz. Kapalıysa form yine önce
    /// fotoğraf ister, ziyaretçi ölçülerine göre bir model üzerinde hazırlanmasını da seçebilir.
    /// </summary>
    public bool IsTryOnPhotoRequired { get; set; } = true;
    /// <summary>
    /// Yönlendirmeler (JSON): balondaki ve sohbetin başındaki düğmeler ile asistanın gösterdiği sayfalar. Boşsa hiç
    /// kaydedilmemiştir (yalnız sipariş takip); "[]" firmanın bütün yönlendirmeleri kaldırdığını söyler.
    /// </summary>
    public string? ShortcutsJson { get; set; }
    /// <summary>Ürün sayfasında ve sepette kendiliğinden açılan balonlar (JSON); boşsa hiç kaydedilmemiştir, ikisi de kapalıdır.</summary>
    public string? PageTeasersJson { get; set; }
    /// <summary>Asistan, kuralı tutan ziyaretçiye mağazanın sitesinde açtığı kuponu verir (varsayılan kapalı).</summary>
    public bool IsCouponEnabled { get; set; }
    public string? CouponCode { get; set; }
    /// <summary>Site indirimin yüzde mi tutar mı olduğunu yazmıyorsa firmanın seçimi (<see cref="StorefrontCodes.CouponDiscountTypes"/>).</summary>
    public string? CouponDiscountType { get; set; }
    /// <summary>Sohbetteki sepet bu tutara ulaşınca kupon verilir; boşsa sepet kuralı yoktur.</summary>
    public decimal? CouponMinCartTotal { get; set; }
    /// <summary>Ürünlere baktığı hâlde karar veremeyen ziyaretçiye asistan kupon verebilir.</summary>
    public bool IsCouponForUndecided { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>
    /// Test modu (varsayılan kapalı): sohbet sitede yayınlanmaz. Sitenin ziyaretçisine hiçbir şey çizilmez; yalnız test bayrağı
    /// taşıyan istek (panelin önizlemesi, sitede ?bgz_test=1 ile açılan tarayıcı) sohbeti kullanır. Yalnız IsActive açıkken anlamlıdır.
    /// </summary>
    public bool IsTestMode { get; set; }
    public Guid? CreatedUserId { get; set; }
    public Guid? LastUpdatedUserId { get; set; }
}
