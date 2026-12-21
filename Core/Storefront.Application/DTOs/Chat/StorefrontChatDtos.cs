using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using Storefront.Application.DTOs.Widget;

namespace Storefront.Application.DTOs.Chat;

/// <summary>
/// İsteğin geldiği yer: Origin başlığı, istemci IP'si ve tarayıcı bilgisi (controller doldurur). IsTest: istek test bayrağı
/// taşıyor (adreste test=1): panelin önizlemesi ya da sitede ?bgz_test=1 ile açılmış tarayıcı. Test modundaki asistan yalnız
/// bu istekleri kabul eder.
/// </summary>
public record StorefrontClientContext(string? Origin, string? Ip, string? UserAgent, bool IsTest = false);

/// <summary>Widget'ın görünüm ayarlarını ister; anahtar script'teki data-key değeridir.</summary>
public record StorefrontChatConfigRequest(string PublicKey);

/// <summary>
/// Widget'ın görünümü (müşteriye açık; iç ayar dönmez). WelcomeMessage: sohbetin ilk mesajı; mağaza yazmadıysa asistanın
/// o mağazada yapabildiklerini sayan hazır metin (satır sonlu). LauncherText: sohbet düğmesinden çıkan balonun yazısı
/// (balon ayardan kapatıldıysa null).
/// CanSendPhoto: ziyaretçi fotoğraf gönderebilir (mağazada açık ve sunucuda resimle arama çalışıyor); değilse widget fotoğraf düğmesini göstermez.
/// CanSendVoice: ziyaretçi sesli mesaj gönderebilir (mağazada açık ve sunucuda yazıya dökme çalışıyor); MaxVoiceSeconds kaydın en uzun süresidir.
/// IsVisible: sohbet düğmesi şu an gösterilir (görünme saatleri). VisibilityChangesInSeconds: bunun kaç saniye sonra
/// değişeceği (hep aynı kalacaksa null); ziyaretçinin saati yanlış olabileceğinden tarih yerine süre döner.
/// Shortcuts: balonda ve sohbetin başında gösterilen yönlendirme düğmeleri (sipariş takip, sayfa, hazır soru).
/// IsTeaserShortcutsEnabled: dokunmatik ekranda sohbet düğmesindeki yönlendirmeler karşılama balonunun altında durur.
/// ThemeCode: pencerenin hazır görünümü. Theme: temanın CSS'i ve seçenekleri (dbo.StorefrontWidgetThemes; Tasarım Ayarları); temayı
/// taşımayan eski config'i widget bayat sayar.
/// PrivacyNoticeUrl: KVKK aydınlatma metni; kişisel bilgi istenen formlarda bağlantısı gösterilir (girilmediyse null).
/// IsPrivacyConsentRequired: aynı formlarda metin zorunlu onay kutusuyla istenir (yalnız PrivacyNoticeUrl doluyken true).
/// LauncherStyle: sohbet düğmesinin biçimi (StorefrontCodes.LauncherStyles); çubukta Title yazar, logoda LogoUrl durur.
/// HasProducts: asistan ürün gösterir; değilse (hizmet / yazılım sitesi, ürünleri okunamayan site) widget ürüne özel yazıları ve
/// düğmeleri göstermez.
/// CanOrder: sohbetten sepete ekleme ve sipariş yapılabilir; değilse ürün kartında "Sepete ekle" yerine ürün sayfası açılır.
/// IsSizeFinderEnabled: yalnız önbellekte kalmış eski widget okur; yenisi HasPageTools'a bakar.
/// IsSizeFinderInChat: "Bedenimi Bul" sohbeti açar; değilse beden sayfadaki pencerede söylenir (storefront-chat/size-advice).
/// IsDeliveryEstimateInChat: "Ne Zaman Gelir?" sohbeti açar; değilse il ve tarih sayfadaki penceredir (storefront-chat/delivery-estimate).
/// IsStockAlertInChat / IsCombineInChat / IsTryOnInChat: "Gelince Haber Ver", "Kombinini Gör", "Üzerimde Gör" sohbeti açar; değilse
/// araç sayfadaki penceredir (storefront-chat/stock-alert, combination, try-on), sohbete bir şey yazılmaz.
/// HasPageTools: ürün sayfasına düğmesi konacak en az bir araç açık ("Bedenimi Bul", "Gelince Haber Ver", "Üzerimde Gör"…);
/// üründe hangilerinin çıkacağını storefront-chat/page-tools söyler.
/// AsksAdvertSms: sohbet başındaki telefon kartında kampanya ve hatırlatma SMS'i izni sorulur (sepet hatırlatması açık).
/// PageTeasers: ürün sayfasında ve sepette ziyaretçi bir süre kalınca açılan balonlar (yalnız açık olanlar).
/// LogoUrl: asistanın simgesi yerine görünen logo (yoksa null). Subtitle: başlığın altındaki yazı (yoksa null, widget hazır metni yazar).
/// LauncherDelaySeconds: karşılama balonunun sayfa açıldıktan kaç saniye sonra çıkacağı.
/// IsRatingEnabled: sohbetin sonunda puan istenir ve başlıkta yıldız durur. IsFeedbackEnabled: cevabın altında Yeterli / Yetersiz durur.
/// IsPoweredByEnabled: sohbetin altında "Powered by" bağlantısı durur; PoweredByUrl bağlantının adresidir (mağaza yazmadıysa hazır
/// adres), yazısı adresin alan adıdır.
/// FeaturedProducts: sohbetin açılışında fotoğraf kartı olarak duran ürünler; yalnız bunu gösteren temada
/// (StorefrontWidgetTheme.ShowsFeaturedProducts) ve ürün gösterilen sitede dolar, yoksa boş.
/// IsTestMode: asistan test modunda; sitede yayınlanmaz. Test bayrağı taşımayan isteğe yalnız görünüm dışı kısa cevap döner
/// (IsVisible false); widget o tarayıcıda hiçbir şey çizmez.
/// </summary>
public record StorefrontChatConfigResponse(
    string Title,
    string? WelcomeMessage,
    string Position,
    string? AccentColor,
    string? LauncherText,
    bool CanSendPhoto = false,
    bool IsVisible = true,
    int? VisibilityChangesInSeconds = null,
    IReadOnlyList<StorefrontShortcutResponse>? Shortcuts = null,
    string? ThemeCode = null,
    string? PrivacyNoticeUrl = null,
    bool CanOrder = true,
    bool CanSendVoice = false,
    int MaxVoiceSeconds = 0,
    string? LauncherStyle = null,
    bool IsSizeFinderEnabled = false,
    bool IsSizeFinderInChat = true,
    bool HasPageTools = false,
    bool AsksAdvertSms = false,
    IReadOnlyList<StorefrontPageTeaserResponse>? PageTeasers = null,
    string? LogoUrl = null,
    string? Subtitle = null,
    int LauncherDelaySeconds = 3,
    bool IsRatingEnabled = true,
    bool IsFeedbackEnabled = true,
    bool IsTeaserShortcutsEnabled = true,
    bool IsPoweredByEnabled = true,
    string? PoweredByUrl = null,
    bool IsPrivacyConsentRequired = false,
    bool HasProducts = true,
    IReadOnlyList<StorefrontFeaturedProductResponse>? FeaturedProducts = null,
    bool IsDeliveryEstimateInChat = true,
    bool IsTestMode = false,
    bool IsStockAlertInChat = true,
    bool IsCombineInChat = true,
    bool IsTryOnInChat = true,
    StorefrontChatThemeResponse? Theme = null);

/// <summary>
/// Sohbet penceresinin teması: Css widget'ın temel görünümüne eklenir (kök sınıf .sf-theme), ürün sayfasındaki düğmelere de
/// (.sf-page-tool). SendIcon: gönder simgesi (send / up). HasNewChat: başlıkta "Yeni sohbet" düğmesi. DarkSurface: koyu temanın
/// zemini; vurgu rengi bunun üstünde okunacak kadar açılır (açık temada null).
/// </summary>
public record StorefrontChatThemeResponse(string Code, string Css, string SendIcon, bool HasNewChat, string? DarkSurface);

/// <summary>Açılıştaki ürün kartı: ziyaretçi karta basınca asistana bu ürün sorulur (adıyla).</summary>
public record StorefrontFeaturedProductResponse(string Name, string ImageUrl);

/// <summary>Sohbet oturumu açar; tarayıcıda saklanan token verilirse ve geçerliyse aynı oturum sürdürülür.</summary>
public record StartStorefrontChatSessionRequest(string PublicKey, string? SessionToken);

/// <summary>
/// Oturum: token yalnız bu cevapta açık döner, sunucuda özeti tutulur. IsPhoneRequired: ziyaretçi sohbete yazmadan
/// önce cep telefonunu girmeli (widget ayarı açık ve oturumda telefon yok); widget bunu storefront-chat/phone ile gönderir.
/// Rating: ziyaretçinin bu sohbete daha önce verdiği puan (vermediyse null). IsBlocked: mağaza bu ziyaretçiyi engelledi;
/// widget yazma alanını kapatır. IsPhoneAsked: ziyaretçi bu sohbette yazmış, ad soyad ve telefonu istenir ama zorunlu değildir
/// (ayar: ilk cevaptan sonra); sohbet telefonsuz da sürer.
/// </summary>
public record StorefrontChatSessionResponse(
    string SessionToken,
    DateTime ExpireDate,
    bool IsNew,
    IReadOnlyList<StorefrontChatMessageResponse> Messages,
    bool IsPhoneRequired,
    StorefrontChatRatingResponse? Rating = null,
    bool IsBlocked = false,
    bool IsPhoneAsked = false);

/// <summary>
/// Ziyaretçinin sohbet başında girdiği cep telefonu (05XX XXX XX XX, +90 ile ya da boşluksuz da yazılabilir) ve tek kutudaki
/// ad soyadı. Name sitede önbellekte kalmış eski widget'tan gelmez; gelirse ad ve soyadı birlikte taşımalıdır.
/// AcceptsAdvertSms: ziyaretçi bu numaraya kampanya ve hatırlatma SMS'i gönderilmesine izin verdi.
/// </summary>
public record SetStorefrontChatPhoneRequest(
    string PublicKey, string SessionToken, string? Phone, string? Name = null, bool AcceptsAdvertSms = false);

/// <summary>
/// Sepet hatırlatma SMS'indeki bağlantı açıldı (Code: adresteki bgz_cart). SessionToken tarayıcıda kalan sohbettir: sepet o
/// sohbetinse kaldığı yerden sürer, değilse (başka cihaz) yalnız ürünleri bu sohbetin sepetine eklenir; önceki sohbetin
/// mesajları ve kişisel bilgileri dönmez. Cevap storefront-chat/session ile aynıdır.
/// </summary>
public record ResumeStorefrontCartRequest(string PublicKey, string? SessionToken, string? Code);

/// <summary>
/// Kaydedilen telefon, okunur biçimde ("0532 123 45 67"). IsRecognized: numara sitede kayıtlı bir üyenin; siparişte ad ve
/// e-posta istenmez, kayıtlı adresi sorulur. Üye bu istekte aranmaz (arama arka plandadır, sonucu storefront-chat/history
/// verir); burada yalnız oturum aynı numarayla önceden tanınmışsa true döner. Üyenin bilgisi dönmez (telefon doğrulanmamıştır). IsBlocked: mağaza
/// bu numarayı engelledi; widget yazma alanını kapatır.
/// </summary>
public record StorefrontChatPhoneResponse(string Phone, bool IsRecognized = false, bool IsBlocked = false);

/// <summary>
/// Ziyaretçinin yazdığı mesaj. ProductId: yazarken detayı açık olan ürün (yoksa boş); dizinde bulunmazsa yok sayılır.
/// Photo: ziyaretçinin gönderdiği fotoğraf, base64 (JPEG / PNG / WebP); fotoğraf varsa Text boş olabilir. Voice: sesli mesaj,
/// base64 (WebM / MP4 / OGG), VoiceSeconds süresi; ses varsa mesajın metni kaydın yazıya dökülmüş hâlidir, Text ve Photo
/// kullanılmaz. PagePath: ziyaretçinin sitede bulunduğu sayfanın yolu ("/saten-elbise-17719"; sorgu ve alan adı gelmez),
/// PageTitle: sayfanın başlığı. Ürün sayfasıysa ürün yoldan bulunur, değilse sayfanın kendisi yazılır; ProductId bulunursa ikisi
/// de kullanılmaz. PageTeaser: sohbet sayfaya göre açılan balondan geldiyse balonun sayfası (product / cart); balonun yazısı
/// ayardan bulunup asistanın mesajı olarak bu mesajın önüne yazılır, böylece "evet" gibi cevabın neye verildiği bilinir.
/// Document: ziyaretçinin gönderdiği PDF (base64; Photo ya da Voice varsa kullanılmaz), DocumentName dosyanın adı; belge varsa
/// Text boş olabilir.
/// </summary>
public record SendStorefrontChatMessageRequest(
    string PublicKey, string SessionToken, string? Text, string? ProductId = null, string? Photo = null, string? Voice = null, int? VoiceSeconds = null,
    string? PagePath = null, string? PageTitle = null, string? PageTeaser = null, string? Document = null, string? DocumentName = null);

/// <summary>
/// Ziyaretçi sohbette tarayıcının resim olarak açamadığı bir dosya seçti. Dosyanın kendisi gelmez; Head ilk baytlarıdır (base64)
/// ve türü bundan anlaşılır, FileName yalnız panelde neden olarak yazılır.
/// </summary>
public record ReportStorefrontChatFileRequest(string PublicKey, string SessionToken, string? FileName, string? Head);

/// <summary>IsBlocked: dosya resim ya da PDF değildi, ziyaretçi engellendi; widget yazma alanını kapatır.</summary>
public record StorefrontChatFileResponse(bool IsBlocked);

/// <summary>
/// Ziyaretçinin bir cevaba bıraktığı emoji (StorefrontReactions); Emoji boşsa tepki kalkar.
/// </summary>
public record SetStorefrontChatReactionRequest(string PublicKey, string SessionToken, Guid MessageId, string? Emoji);

/// <summary>Mesajın kayıtlı tepkisi (yoksa null).</summary>
public record StorefrontChatReactionResponse(Guid MessageId, string? Emoji);

/// <summary>Temsilcinin mesajındaki ilk bağlantının önizlemesini ister; adres istekte gelmez, mesajdan okunur.</summary>
public record StorefrontChatLinkPreviewRequest(string PublicKey, string SessionToken, Guid MessageId);

/// <summary>Bağlantının önizlemesi: sayfanın kendi başlığı, açıklaması ve görseli. SiteName sitenin adı ya da alan adıdır.</summary>
public record StorefrontLinkPreviewResponse(string Url, string Title, string? Description, string? ImageUrl, string SiteName);

/// <summary>
/// Oturumun mesaj geçmişini ister. After verilirse yalnız o tarihten sonra yazılan mesajlar döner (widget sohbet
/// açıkken temsilci mesajlarını bununla yoklar). ReadUntil: ziyaretçinin ekranında görünen son cevabın tarihi; panelde
/// o tarihe kadarki cevaplar "Görüldü" olur (sohbet ekranda değilse boş).
/// </summary>
public record StorefrontChatHistoryRequest(string PublicKey, string SessionToken, DateTime? After = null, DateTime? ReadUntil = null);

/// <summary>
/// Ziyaretçinin sohbete verdiği puan (1-5) ve isteğe bağlı yorumu. Sohbet başına tek puan vardır; yeniden gönderilirse
/// öncekinin yerine geçer.
/// </summary>
public record RateStorefrontChatRequest(string PublicKey, string SessionToken, int Score, string? Comment = null);

/// <summary>Sohbetin kayıtlı puanı ve yorumu.</summary>
public record StorefrontChatRatingResponse(int Score, string? Comment);

/// <summary>
/// Ziyaretçinin asistanın bir cevabını değerlendirmesi. IsLiked: true yeterli, false yetersiz, null değerlendirmeyi kaldırır.
/// </summary>
public record SetStorefrontMessageFeedbackRequest(string PublicKey, string SessionToken, Guid MessageId, bool? IsLiked);

/// <summary>Cevabın kayıtlı değerlendirmesi (true yeterli, false yetersiz, null yok).</summary>
public record StorefrontMessageFeedbackResponse(Guid MessageId, bool? IsLiked);

/// <summary>
/// Sohbet mesajı. Role: visitor / assistant / operator (panelden yazan müşteri temsilcisi). Cards: asistanın
/// gösterdiği butonlu kartlar, temsilcinin gönderdiği dosya (yoksa null). IsLiked: ziyaretçinin cevabı değerlendirmesi (true
/// yeterli, false yetersiz). ReplyTo: temsilcinin alıntıladığı mesaj (alıntı yoksa null). VisitorReaction / OperatorReaction:
/// mesaja bırakılan emojiler. EditedDate: temsilci mesajı düzenlediyse tarihi.
/// </summary>
public record StorefrontChatMessageResponse(
    Guid Id,
    string Role,
    string Text,
    JsonElement? Cards,
    DateTime CreatedDate,
    bool? IsLiked = null,
    StorefrontMessageQuote? ReplyTo = null,
    string? VisitorReaction = null,
    string? OperatorReaction = null,
    DateTime? EditedDate = null);

/// <summary>
/// Alıntılanan mesajın kısa hâli. Role: visitor / assistant / operator. Mesaj sonradan silindiyse Role ve Text null'dır.
/// </summary>
public record StorefrontMessageQuote(Guid MessageId, string? Role, string? Text);

/// <summary>Ziyaretçi yazıyor; widget yazdıkça birkaç saniyede bir bildirir. Kaydedilmez.</summary>
public record StorefrontChatTypingRequest(string PublicKey, string SessionToken);

/// <summary>
/// Mesaj gönderiminin sonucu: kaydedilen ziyaretçi mesajı ve (varsa) asistanın cevapları, sırasıyla. Sohbeti temsilci
/// devraldıysa ve mesai dışındaysa cevap yerine mesai dışı bilgisi (role: operator) gelir. Recent yalnız yoklamada
/// (After verilen geçmiş isteği) dolar; IsOperatorTyping (temsilci şu an yazıyor) ve IsBlocked (ziyaretçi engellendi) de öyle.
/// IsRecognized yalnız geçmiş isteğinde dolar: girilen telefon sitede kayıtlı bir üyenin (arama telefon kaydedildikten sonra
/// arka planda yapılır; widget sonucu buradan öğrenir). IsPhoneAsked yalnız mesaj ve kart işleminde dolar: ad soyad ve telefon
/// cevaptan sonra istenir, zorunlu değildir. SiteCart yalnız sepeti değiştiren ya da kapatan kart işleminde dolar: sohbetteki
/// açık sepetin son hâli (sipariş verildiyse boş); widget sitenin sepetini buna göre düzeltir.
/// </summary>
public record SendStorefrontChatMessageResponse(
    IReadOnlyList<StorefrontChatMessageResponse> Messages,
    StorefrontRecentMessages? Recent = null,
    bool IsOperatorTyping = false,
    bool IsBlocked = false,
    bool IsRecognized = false,
    bool IsPhoneAsked = false,
    IReadOnlyList<StorefrontSiteCartLine>? SiteCart = null);

/// <summary>Sohbetteki sepetin satırı; VariantId varyantın sitedeki kimliğidir.</summary>
public record StorefrontSiteCartLine(string VariantId, string ProductName, int Quantity);

/// <summary>
/// Sohbette duran son mesajlar. Panelden silinen mesaj Ids'te olmaz; widget, ekranında olup burada olmayanı kaldırır. Since:
/// listedeki en eski mesajın tarihi; bundan öncekiler bilinmez (null: liste sohbetin tamamıdır). Changes: bunlardan temsilcinin
/// düzenlediği ya da tepki verdiği mesajlar; widget ekrandaki mesajı bununla günceller (listede olmayan mesajda temsilcinin
/// tepkisi yoktur).
/// </summary>
public record StorefrontRecentMessages(IReadOnlyList<Guid> Ids, DateTime? Since, IReadOnlyList<StorefrontMessageChange>? Changes = null);

/// <summary>Sohbette duran mesajın sonradan değişen yanı. Text yalnız mesaj düzenlendiyse (EditedDate dolu) gelir.</summary>
public record StorefrontMessageChange(Guid Id, string? Text, DateTime? EditedDate, string? OperatorReaction);

/// <summary>
/// Kart düğmesinin işlemi. Fiyat istekte gelmez; dış sistemden canlı okunur.
/// Sepet: add_to_cart (ProductId, VariantId, Quantity; adet verilmezse 1), view_cart,
/// update_cart_quantity (LineId, Quantity; 0 satırı çıkarır), remove_from_cart (LineId).
/// Ürün sayfasındaki düğme (IsProductPage): recommend_size, create_stock_alert, create_try_on, estimate_delivery ya da
/// show_combination yalnız ProductId ile gelir ve aracın formunu (kombinde ürünleri) açar; ad soyad ve telefon alınmadan açılmaz.
/// Tahmini teslim: estimate_delivery (ProductId, City; il verilmezse form gelir). Kombin: show_combination (ProductId).
/// Gelince haber ver: create_stock_alert (ProductId, VariantId; haber SMS ile gidecekse ve oturumda telefon yoksa Phone, e-postayla
/// gidecekse Email; mağaza ikisini açtıysa Email verilen istek e-postayla kaydedilir).
/// Fiyatı düşünce haber ver: create_price_alert (ProductId; Phone / Email gelince haber verdeki gibi).
/// Beden önerisi: recommend_size (ProductId, Size). Size verilmezse form gelir.
/// Tahmini görsel: create_try_on (ProductId, TryOn).
/// Talep formu: create_lead (Lead; oturumda telefon yoksa ya da başka numara yazıldıysa Phone).
/// Sipariş durumu: request_order_code (Phone oturumdakinden farklıysa, OrderNumber), resend_order_code (OrderNumber),
/// verify_order_code (Code, OrderNumber); IsCancel / IsReturn: ziyaretçi siparişini iptal etmek / iade etmek için bakıyor.
/// cancel_order (OrderNumber). İade / değişim: start_return (OrderNumber; form gelir), create_return (OrderNumber, Return).
/// Sipariş: start_checkout, save_customer (Customer), verify_phone (Code), resend_code, save_address (Address),
/// use_saved_address (SavedAddressId), new_address, select_payment (PaymentMethodCode), confirm_order (ConfirmationKey, Note), edit_customer, edit_address, edit_payment.
/// </summary>
public record StorefrontChatActionRequest(
    string PublicKey,
    string SessionToken,
    string Action,
    string? ProductId = null,
    string? VariantId = null,
    Guid? LineId = null,
    int? Quantity = null,
    StorefrontCheckoutCustomerInput? Customer = null,
    StorefrontCheckoutAddressInput? Address = null,
    string? PaymentMethodCode = null,
    string? Code = null,
    string? ConfirmationKey = null,
    string? Note = null,
    string? SavedAddressId = null,
    string? Phone = null,
    StorefrontSizeInput? Size = null,
    string? OrderNumber = null,
    bool IsCancel = false,
    bool IsReturn = false,
    StorefrontReturnInput? Return = null,
    StorefrontTryOnInput? TryOn = null,
    StorefrontLeadInput? Lead = null,
    bool IsProductPage = false,
    string? City = null,
    string? Email = null)
{
    /// <summary>Sipariş kartlarının isteğinde ziyaretçinin siparişine neden baktığı.</summary>
    [JsonIgnore]
    public StorefrontOrderIntent Intent => IsReturn ? StorefrontOrderIntent.Return
        : IsCancel ? StorefrontOrderIntent.Cancel
        : StorefrontOrderIntent.View;
}

/// <summary>
/// Talep formu; telefon istekte ayrıdır (Phone). FullName boşsa oturumdaki ad kullanılır. Topic: kartta yazan konu. PreferredTime:
/// aranmak istediği zaman, ziyaretçinin yazdığı metin.
/// </summary>
public record StorefrontLeadInput(
    string? FullName = null,
    string? Email = null,
    string? Message = null,
    string? PreferredTime = null,
    string? Topic = null);

/// <summary>
/// Müşteri bilgisi formu. Telefon cep telefonudur (05XX XXX XX XX); e-posta zorunludur. AcceptsAdvertSms: müşteri bu numaraya
/// kampanya ve hatırlatma SMS'i gönderilmesine izin verdi.
/// </summary>
public record StorefrontCheckoutCustomerInput(
    string? FirstName,
    string? LastName,
    string? Phone,
    string? Email,
    bool AcceptsAdvertSms = false);

/// <summary>
/// Teslimat adresi formu. Alıcı adı / telefonu boşsa müşteri bilgisi kullanılır. İl, ilçe ve mahalle
/// storefront-chat/address-options listesindeki adlarıdır; listede olmayan mahallede Quarter boş kalır. Posta kodu boşsa
/// mahallenin posta kodu yazılır.
/// </summary>
public record StorefrontCheckoutAddressInput(
    string? RecipientFirstName,
    string? RecipientLastName,
    string? Phone,
    string? City,
    string? District,
    string? Address,
    string? ZipCode,
    string? Quarter = null);

/// <summary>Adres formunun listesi: District verilmezse ilin ilçeleri, verilirse ilçenin mahalle ve köyleri.</summary>
public record StorefrontAddressOptionsRequest(string PublicKey, string? City, string? District = null);

/// <summary>Listedeki ilçe ya da mahalle; PostalCode yalnız mahallede dolu.</summary>
public record StorefrontAddressOption(string Name, string? PostalCode);

/// <summary>Seçilebilecek ilçe ya da mahalleler, ada göre sıralı.</summary>
public record StorefrontAddressOptionsResponse(IReadOnlyList<StorefrontAddressOption> Options);
