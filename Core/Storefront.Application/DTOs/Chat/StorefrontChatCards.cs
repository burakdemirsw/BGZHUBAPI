using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Storefront.Domain.Constants;

namespace Storefront.Application.DTOs.Chat;

/// <summary>
/// Asistan mesajında gösterilen düğmeli kart. JSON'da "type" alanı kartın türünü verir (product, cart_added, cart,
/// customer_form, phone_verification, address_form, payment_options, site_checkout, order_summary, order_result, link, stock_alert, order_lookup, order_code, order_status; ziyaretçi mesajında
/// viewed_product ve photo, temsilci mesajında attachment; ikisinde de voice); widget kartı bu değere göre çizer. Kartlar StorefrontChatMessages.CardsJson'a camelCase yazılır.
/// Fiyatlar KDV dahildir ve dış sistemden canlı okunmuştur; AI fiyat üretmez.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(StorefrontProductCard), StorefrontCodes.CardTypes.Product)]
[JsonDerivedType(typeof(StorefrontCartAddedCard), StorefrontCodes.CardTypes.CartAdded)]
[JsonDerivedType(typeof(StorefrontCartCard), StorefrontCodes.CardTypes.Cart)]
[JsonDerivedType(typeof(StorefrontCustomerFormCard), StorefrontCodes.CardTypes.CustomerForm)]
[JsonDerivedType(typeof(StorefrontPhoneVerificationCard), StorefrontCodes.CardTypes.PhoneVerification)]
[JsonDerivedType(typeof(StorefrontAddressFormCard), StorefrontCodes.CardTypes.AddressForm)]
[JsonDerivedType(typeof(StorefrontPaymentOptionsCard), StorefrontCodes.CardTypes.PaymentOptions)]
[JsonDerivedType(typeof(StorefrontSavedAddressesCard), StorefrontCodes.CardTypes.SavedAddresses)]
[JsonDerivedType(typeof(StorefrontOrderSummaryCard), StorefrontCodes.CardTypes.OrderSummary)]
[JsonDerivedType(typeof(StorefrontOrderResultCard), StorefrontCodes.CardTypes.OrderResult)]
[JsonDerivedType(typeof(StorefrontSiteCheckoutCard), StorefrontCodes.CardTypes.SiteCheckout)]
[JsonDerivedType(typeof(StorefrontCardPaymentCard), StorefrontCodes.CardTypes.CardPayment)]
[JsonDerivedType(typeof(StorefrontLinkCard), StorefrontCodes.CardTypes.Link)]
[JsonDerivedType(typeof(StorefrontSizeFormCard), StorefrontCodes.CardTypes.SizeForm)]
[JsonDerivedType(typeof(StorefrontSizeResultCard), StorefrontCodes.CardTypes.SizeResult)]
[JsonDerivedType(typeof(StorefrontTryOnFormCard), StorefrontCodes.CardTypes.TryOnForm)]
[JsonDerivedType(typeof(StorefrontTryOnImageCard), StorefrontCodes.CardTypes.TryOnImage)]
[JsonDerivedType(typeof(StorefrontDeliveryFormCard), StorefrontCodes.CardTypes.DeliveryForm)]
[JsonDerivedType(typeof(StorefrontDeliveryEstimateCard), StorefrontCodes.CardTypes.DeliveryEstimate)]
[JsonDerivedType(typeof(StorefrontCombinationCard), StorefrontCodes.CardTypes.Combination)]
[JsonDerivedType(typeof(StorefrontStockAlertCard), StorefrontCodes.CardTypes.StockAlert)]
[JsonDerivedType(typeof(StorefrontPriceAlertCard), StorefrontCodes.CardTypes.PriceAlert)]
[JsonDerivedType(typeof(StorefrontOrderLookupCard), StorefrontCodes.CardTypes.OrderLookup)]
[JsonDerivedType(typeof(StorefrontOrderCodeCard), StorefrontCodes.CardTypes.OrderCode)]
[JsonDerivedType(typeof(StorefrontOrderStatusCard), StorefrontCodes.CardTypes.OrderStatus)]
[JsonDerivedType(typeof(StorefrontReturnFormCard), StorefrontCodes.CardTypes.ReturnForm)]
[JsonDerivedType(typeof(StorefrontReturnResultCard), StorefrontCodes.CardTypes.ReturnResult)]
[JsonDerivedType(typeof(StorefrontOperatorRequestCard), StorefrontCodes.CardTypes.OperatorRequest)]
[JsonDerivedType(typeof(StorefrontLeadFormCard), StorefrontCodes.CardTypes.LeadForm)]
[JsonDerivedType(typeof(StorefrontCouponCard), StorefrontCodes.CardTypes.Coupon)]
[JsonDerivedType(typeof(StorefrontViewedProductCard), StorefrontCodes.CardTypes.ViewedProduct)]
[JsonDerivedType(typeof(StorefrontPageCard), StorefrontCodes.CardTypes.Page)]
[JsonDerivedType(typeof(StorefrontPhotoCard), StorefrontCodes.CardTypes.Photo)]
[JsonDerivedType(typeof(StorefrontAttachmentCard), StorefrontCodes.CardTypes.Attachment)]
[JsonDerivedType(typeof(StorefrontVoiceCard), StorefrontCodes.CardTypes.Voice)]
[JsonDerivedType(typeof(StorefrontLocationCard), StorefrontCodes.CardTypes.Location)]
[JsonDerivedType(typeof(StorefrontContactCard), StorefrontCodes.CardTypes.Contact)]
[JsonDerivedType(typeof(StorefrontStickerCard), StorefrontCodes.CardTypes.Sticker)]
public abstract record StorefrontChatCard;

/// <summary>
/// Ürün kartı: "Sepete ekle" (action: add_to_cart, productId + variantId) ve "Ürünü İncele" (sohbet penceresinin içinde
/// ürün detayı: ImageUrls galerisi, varyantlar, kategori / marka; oradan "Sitede aç" productUrl'e gider).
/// Birden çok varyant varsa widget seçim kutusu gösterir; stokta olmayan varyant seçilemez. Bu alanlar eklenmeden önce
/// kaydedilen kartlarda category ve imageUrls yoktur.
/// </summary>
public sealed record StorefrontProductCard(
    string ProductId,
    string Name,
    string? Brand,
    string? Category,
    string? ImageUrl,
    IReadOnlyList<string> ImageUrls,
    string? ProductUrl,
    decimal Price,
    decimal? ListPrice,
    string CurrencyCode,
    bool IsInStock,
    IReadOnlyList<StorefrontProductCardVariant> Variants) : StorefrontChatCard;

/// <summary>Ziyaretçiyi bir sayfaya yönlendiren düğme; adres firmanın ayarından ya da sunucudan gelir, AI adres üretmez. IsPopup: sayfa sitenin üstündeki pencerede açılır.</summary>
public sealed record StorefrontLinkCard(string Label, string Url, bool IsPopup = false) : StorefrontChatCard;

/// <summary>
/// "Yetkiliye bildireyim mi?" kartı (action: request_operator). Reason asistanın yazdığı konudur. IsSent: mağazaya bildirildi;
/// kart onay olarak gösterilir. IsPhoneRequired: bildirmeden önce ad soyad ve telefon istenir; kart bunu önceden söyler.
/// </summary>
public sealed record StorefrontOperatorRequestCard(string? Reason, bool IsSent, bool IsPhoneRequired = false) : StorefrontChatCard;

/// <summary>
/// Talep formu (action: create_lead, phone + lead). Topic asistanın yazdığı konudur, istekte geri gelir. FullName / MaskedPhone
/// ("0532 *** ** 67") oturumda bilinenlerdir; telefon biliniyorsa boş bırakılabilir. IsSent: talep kaydedildi; kart onay olarak
/// gösterilir. Ziyaretçinin forma yazdığı e-posta, açıklama ve uygun zaman karta yazılmaz.
/// </summary>
public sealed record StorefrontLeadFormCard(string? Topic, string? FullName, string? MaskedPhone, bool IsSent) : StorefrontChatCard;

/// <summary>
/// "Gelince haber ver" kartı (action: create_stock_alert, productId + variantId). Variants stokta olmayan seçeneklerdir.
/// Channel (StorefrontProductAlertChannels): haber nasıl gider; sms → numara (phone), email → e-posta (email) istenir, both →
/// ziyaretçi seçer ve yalnız seçtiğini gönderir. MaskedPhone SMS'in gideceği numaradır ("0532 *** ** 67"); oturumda telefon yoksa ya
/// da SMS yolu kapalıysa boştur ve karttan istenir. IsRegistered: istek kaydedildi; kart onay olarak gösterilir, Variants yalnız
/// beklenen seçeneği taşır ve MaskedPhone ya da MaskedEmail ("a***@ornek.com") haberin gideceği yerdir.
/// </summary>
public sealed record StorefrontStockAlertCard(
    string ProductId,
    string ProductName,
    string? ImageUrl,
    string? ProductUrl,
    IReadOnlyList<StorefrontStockAlertCardVariant> Variants,
    string? MaskedPhone,
    bool IsRegistered,
    string Channel = StorefrontProductAlertChannels.Sms,
    string? MaskedEmail = null) : StorefrontChatCard;

/// <summary>Beklenebilecek seçenek; seçeneği olmayan üründe Label boştur.</summary>
public sealed record StorefrontStockAlertCardVariant(string VariantId, string Label);

/// <summary>
/// "Fiyatı düşünce haber ver" kartı (action: create_price_alert, productId). Price kart oluşturulurken ürünün en düşük satış
/// fiyatıdır. Channel, MaskedPhone, MaskedEmail ve IsRegistered <see cref="StorefrontStockAlertCard"/>'taki gibidir.
/// </summary>
public sealed record StorefrontPriceAlertCard(
    string ProductId,
    string ProductName,
    string? ImageUrl,
    string? ProductUrl,
    decimal Price,
    string CurrencyCode,
    string? MaskedPhone,
    bool IsRegistered,
    string Channel = StorefrontProductAlertChannels.Sms,
    string? MaskedEmail = null) : StorefrontChatCard;

/// <summary>
/// Sipariş durumu için telefon kartı (action: request_order_code, phone + orderNumber). MaskedPhone oturumdaki numaradır
/// ("0532 *** ** 67"; yoksa karttan istenir, varsa ziyaretçi başka numara da yazabilir). IsVerified: numara doğrulanmıştır, kod
/// gönderilmeden sipariş aranır. IsOrderNumberRequired: platformda telefonla arama yoktur (ikas), sipariş numarası zorunludur.
/// IsCancel / IsReturn: ziyaretçi siparişini iptal / iade etmek istiyor; düğmenin isteğinde geri gelir (isCancel, isReturn).
/// VerifyMethod (Domain.Enums.OrderVerifyMethods): sms → kod gönderilir (request_order_code); phone → sipariş numarası + siparişteki
/// telefon yazılır (verify_order_phone, SMS gönderilmez); both → ziyaretçi ikisinden birini seçer. IsPhoneFirst: ziyaretçi son
/// denemesini telefonla yaptı (ya da telefonla yeniden doğrulaması gerekiyor); kart telefon formuyla açılır.
/// </summary>
public sealed record StorefrontOrderLookupCard(
    string? MaskedPhone,
    bool IsVerified,
    string? OrderNumber,
    bool IsOrderNumberRequired,
    bool IsCancel = false,
    bool IsReturn = false,
    string VerifyMethod = global::Domain.Enums.OrderVerifyMethods.Sms,
    bool IsPhoneFirst = false) : StorefrontChatCard;

/// <summary>Sipariş durumu için gönderilen kodun kartı (action: verify_order_code, code + orderNumber; resend_order_code).</summary>
public sealed record StorefrontOrderCodeCard(
    string MaskedPhone,
    int ExpireSeconds,
    bool CanResend,
    string? OrderNumber,
    bool IsCancel = false,
    bool IsReturn = false) : StorefrontChatCard;

/// <summary>Doğrulanan telefona ait siparişlerin durumu, en yeni önce. Ad, adres ve telefon taşımaz.</summary>
public sealed record StorefrontOrderStatusCard(IReadOnlyList<StorefrontOrderStatusItem> Orders) : StorefrontChatCard;

/// <summary>
/// Siparişin durumu. State: StorefrontCodes.OrderStates; StatusName mağazadaki durum adı. Lines ilk ürünlerdir, siparişteki
/// satır sayısı LineCount'tur. CancelMode: sipariş sohbetten iptal edilebiliyorsa düğmenin yapacağı iş
/// (StorefrontCodes.OrderCancelModes; action: cancel_order, orderNumber), edilemiyorsa null. CanReturn: iade / değişim düğmesi
/// görünür (action: start_return, orderNumber); kuralların tamamına düğmeye basılınca bakılır. ReturnLabel: düğmenin yazısı,
/// mağazanın açtığına göre ("İade talebi", "Değişim talebi", "İade / değişim talebi"); eski kartlarda yoktur. CargoTrack: kargo
/// firmasından okunan hareketler (takip numarası var, sitedeki kargo Kargo Eşleme'de hareket sorgusu olan kargoya eşli); yoksa null.
/// </summary>
public sealed record StorefrontOrderStatusItem(
    string OrderNumber,
    DateOnly? OrderDate,
    string State,
    string StatusName,
    string? CargoCompanyName,
    string? CargoTrackingNumber,
    string? CargoTrackingUrl,
    IReadOnlyList<StorefrontOrderStatusLine> Lines,
    int LineCount,
    string? CancelMode = null,
    bool CanReturn = false,
    string? ReturnLabel = null,
    StorefrontOrderCargoTrack? CargoTrack = null);

public sealed record StorefrontOrderStatusLine(string ProductName, string? Options, double Quantity, string? ImageUrl);

/// <summary>
/// Siparişin kargo hareketleri; Movements en yeni önce. IsQueryFailed: kargo firmasından şu an okunamadı (liste boş). Liste boş
/// ve sorgu başarılıysa gönderi kargo firmasında henüz hareket görmedi. Teslim alan kişi ve firmanın açıklaması karta girmez.
/// </summary>
public sealed record StorefrontOrderCargoTrack(bool IsQueryFailed, IReadOnlyList<StorefrontOrderCargoMovement> Movements);

/// <summary>Tek hareket. Date firmanın yazdığı Türkiye saatidir (saat dilimsiz). IsDelivered: teslim hareketi.</summary>
public sealed record StorefrontOrderCargoMovement(string Status, DateTime? Date, string? Location, bool IsDelivered);

/// <summary>
/// Sipariş durumu aramasının sonucu (StorefrontCodes.OrderLookupStatuses) ve ziyaretçiye gösterilecek kart. ReturnBlockReasons:
/// iade isteyen ziyaretçinin bulunan siparişine neden talep açılamadığı; diğer durumlarda null.
/// </summary>
public sealed record StorefrontOrderStatusLookup(string Status, StorefrontChatCard Card, IReadOnlyList<string>? ReturnBlockReasons = null);

/// <summary>
/// İade / değişim formu (action: create_return, orderNumber + return). Lines iade edilebilecek ürünlerdir. Reasons boşsa neden
/// sorulmaz; CargoCompanies birden çoksa ziyaretçi seçer. IsPhotoEnabled: ürünün fotoğrafı istenebilir (Reasons.IsPhotoAsked; neden
/// listesi boşsa her üründe), IsPhotoRequired: istenen yerde zorunludur. Actions yalnız mağazanın sohbette açtığı türdendir (iade,
/// değişim ya da ikisi); Title kartın başlığıdır ("İade talebi", "Değişim talebi", "İade / değişim talebi").
/// </summary>
public sealed record StorefrontReturnFormCard(
    string OrderNumber,
    IReadOnlyList<StorefrontReturnFormLine> Lines,
    IReadOnlyList<StorefrontReturnFormReason> Reasons,
    IReadOnlyList<StorefrontReturnFormAction> Actions,
    IReadOnlyList<StorefrontReturnFormCargo> CargoCompanies,
    IReadOnlyList<string> Instructions,
    bool IsPhotoEnabled,
    bool IsPhotoRequired,
    int MaxPhotosPerLine,
    string? Title = null) : StorefrontChatCard;

public sealed record StorefrontReturnFormLine(string LineId, string ProductName, string? Options, int MaxQuantity, string? ImageUrl);

public sealed record StorefrontReturnFormReason(string Code, string Name, bool IsPhotoAsked);

/// <summary>
/// İade edilen ürün için istenebilecek işlem. NeedsIban: tutar hesaba aktarılır, IBAN ve hesap sahibi istenir. NeedsVariant: her
/// ürünün yerine istenen beden / renk seçilir (POST storefront-chat/return-variants).
/// </summary>
public sealed record StorefrontReturnFormAction(string Code, string Name, bool NeedsIban, bool NeedsVariant, string? Note);

public sealed record StorefrontReturnFormCargo(Guid Id, string Name);

/// <summary>
/// Açılan iade / değişim talebi. IsApproved: mağazanın otomatik onay kuralına uydu. CargoReference: kargo firmasında açılan
/// gönderinin numarası; yoksa paket CargoCustomerNo (mağazanın firmadaki müşteri numarası) ile verilir. ValidUntil: paketin kargoya
/// verilmesi gereken son gün. IBAN ve kişisel bilgi taşımaz.
/// </summary>
public sealed record StorefrontReturnResultCard(
    string OrderNumber,
    string ClaimNumber,
    bool IsApproved,
    string? ActionName,
    IReadOnlyList<StorefrontReturnResultLine> Lines,
    string? CargoCompanyName,
    string? CargoCustomerNo,
    string? CargoAccountTitle,
    string? CargoReference,
    DateOnly ValidUntil) : StorefrontChatCard;

public sealed record StorefrontReturnResultLine(string ProductName, string? Options, int Quantity);

/// <summary>
/// Ziyaretçi mesajının kartı: mesajı yazarken detayına baktığı ürün. Asistana (ve temsilciye) "bunun kumaşı" gibi
/// soruların hangi ürün için olduğunu söyler; ürün dizinden bulunur, adı istekten alınmaz. IsPage: ürün sohbette açılmadı,
/// ziyaretçi sitede o ürünün sayfasındaydı (widget kendi sayfasını ziyaretçiye göstermez, panel gösterir).
/// </summary>
public sealed record StorefrontViewedProductCard(
    string ProductId,
    string Name,
    string? ImageUrl,
    string? ProductUrl,
    bool IsPage = false) : StorefrontChatCard;

/// <summary>
/// Ziyaretçi mesajının kartı: mesajı yazarken sitede bulunduğu, ürün sayfası olmayan sayfa (ana sayfa, kategori, kampanya).
/// Ürün sayfasında bunun yerine <see cref="StorefrontViewedProductCard"/> yazılır. Widget ziyaretçiye göstermez.
/// </summary>
public sealed record StorefrontPageCard(string Title, string? Url) : StorefrontChatCard;

/// <summary>
/// Ziyaretçi mesajının kartı: gönderdiği fotoğraf (temizlenmiş JPEG'in adresi). Fotoğraf saklanamadıysa ImageUrl boştur;
/// widget ve panel o durumda yalnız "Fotoğraf" yazar.
/// </summary>
public sealed record StorefrontPhotoCard(string? ImageUrl) : StorefrontChatCard;

/// <summary>
/// Temsilcinin panelden gönderdiği dosya ya da ziyaretçinin gönderdiği PDF. Kind: image / video / document
/// (StorefrontCodes.AttachmentKinds); Size bayttır. Dosya adı gönderenin cihazındaki addır.
/// </summary>
public sealed record StorefrontAttachmentCard(string Kind, string Url, string FileName, long Size) : StorefrontChatCard;

/// <summary>
/// Sesli mesaj. Kaydın yazıya dökülmüş hâli kartta değil mesajın metnindedir (arama, liste özeti ve asistan oradan okur);
/// dökülemediyse metin boştur. Kayıt saklanamadıysa Url boştur.
/// </summary>
public sealed record StorefrontVoiceCard(string? Url, int DurationSeconds) : StorefrontChatCard;

/// <summary>Konum: haritada açılır. Name ve Address gönderen yazdıysa doludur.</summary>
public sealed record StorefrontLocationCard(double Latitude, double Longitude, string? Name, string? Address) : StorefrontChatCard;

/// <summary>Kişi kartı.</summary>
public sealed record StorefrontContactCard(string Name, string? Phone, string? Email) : StorefrontChatCard;

/// <summary>Çıkartma görseli.</summary>
public sealed record StorefrontStickerCard(string? ImageUrl) : StorefrontChatCard;

/// <summary>Ziyaretçinin gönderdiği fotoğraf: temizlenmiş JPEG ve (saklandıysa) adresi.</summary>
public sealed record StorefrontVisitorPhoto(byte[] Jpeg, string? Url);

/// <summary>Ürün kartındaki seçilebilir varyant (örn. "Siyah / M").</summary>
public sealed record StorefrontProductCardVariant(
    string VariantId,
    string Label,
    decimal Price,
    decimal? ListPrice,
    bool IsInStock);

/// <summary>
/// "Sepetinize eklendi" kartı: "Sepete git" (action: view_cart) ve "Alışverişe devam" (widget'ta kapanır). Suggestions: ürünün
/// yanında önerilenler (add_to_cart); ayar kapalıysa ya da öneri yoksa null. IsCombination: öneriler mağazanın sitesinde
/// tanımladığı kombindendir; değilse sitenin siparişlerinde bu ürünle birlikte alınanlardır.
/// </summary>
public sealed record StorefrontCartAddedCard(
    Guid LineId,
    string ProductName,
    string? VariantLabel,
    string? ImageUrl,
    int Quantity,
    decimal UnitPrice,
    string CurrencyCode,
    int CartItemCount,
    decimal CartTotal,
    IReadOnlyList<StorefrontProductCard>? Suggestions = null,
    bool IsCombination = false) : StorefrontChatCard;

/// <summary>
/// Sepet kartı: satırda adet artır / azalt (update_cart_quantity), çıkar (remove_from_cart) ve sepet boş değilse
/// "Siparişi tamamla" (start_checkout). Changes yalnız "Siparişi tamamla"daki stok kontrolü sepeti değiştirdiyse doludur.
/// CanStopReminders: sepet hatırlatma SMS'iyle açıldı; altında "Hatırlatma SMS'i istemiyorum" (stop_cart_reminders) durur.
/// </summary>
public sealed record StorefrontCartCard(
    IReadOnlyList<StorefrontCartCardLine> Lines,
    int ItemCount,
    decimal Total,
    string CurrencyCode,
    IReadOnlyList<string>? Changes = null,
    bool CanStopReminders = false) : StorefrontChatCard;

/// <summary>Sepet kartının satırı.</summary>
public sealed record StorefrontCartCardLine(
    Guid LineId,
    string ProductId,
    string ProductName,
    string? VariantLabel,
    string? ImageUrl,
    string? ProductUrl,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);

/// <summary>
/// Asistanın bir cevabı: metin ve gösterilecek kartlar. IsAnswered false ise metin modelin değildir (hata, harcama sınırı, boş cevap).
/// </summary>
public sealed record StorefrontAssistantReply(string Text, IReadOnlyList<StorefrontChatCard> Cards, bool IsAnswered = true);

/// <summary>
/// Kart düğmesi işleminin sonucu: asistan mesajının metni ve kartı. VisitorMessage: işlem ziyaretçi adına sohbete bir mesaj
/// yazdıysa (tahmini görsel formundan seçilen fotoğraf, "Bedenimi Bul" isteği, yazılan ölçüler); yanıtta asistanın mesajından önce döner.
/// </summary>
public sealed record StorefrontActionResult(string Text, StorefrontChatCard Card, Storefront.Domain.Entities.StorefrontChatMessage? VisitorMessage = null);

/// <summary>
/// Müşteri bilgisi formu (action: save_customer, customer alanıyla). Alanlar yalnız bu oturumda girilen bilgilerle
/// doldurulur (telefon SMS ile doğrulandıysa kayıtlı bilgiyle). AsksAdvertSms: formda kampanya ve hatırlatma SMS'i izni de
/// sorulur (customer.acceptsAdvertSms); izin verilmişse yeniden sorulmaz. Saved: ziyaretçi sitede kayıtlıysa önerilen
/// bilgileri; onlarla devam edilir (action: use_saved_customer) ya da form doldurulur.
/// </summary>
public sealed record StorefrontCustomerFormCard(
    string? FirstName,
    string? LastName,
    string? Phone,
    string? Email,
    bool AsksAdvertSms = false,
    StorefrontSavedCustomer? Saved = null) : StorefrontChatCard;

/// <summary>
/// Sitede kayıtlı ziyaretçinin siparişte önerilen iletişim bilgileri. Telefon doğrulanmadıysa Name ve Email maskelidir
/// ("A*** Y***"); e-postası kayıtlı değilse Email null'dır.
/// </summary>
public sealed record StorefrontSavedCustomer(string Name, string Phone, string? Email);

/// <summary>
/// Telefon doğrulama kartı (widget ayarı açıksa): verify_phone (code), resend_code, edit_customer.
/// MaskedPhone: "0532 *** ** 67".
/// </summary>
public sealed record StorefrontPhoneVerificationCard(
    string MaskedPhone,
    int ExpireSeconds,
    bool CanResend) : StorefrontChatCard;

/// <summary>Teslimat adresi formu (action: save_address, address alanıyla). Fatura adresi teslimatla aynı kabul edilir.</summary>
public sealed record StorefrontAddressFormCard(
    string? RecipientFirstName,
    string? RecipientLastName,
    string? Phone,
    string? City,
    string? District,
    string? Address,
    string? ZipCode,
    string? Quarter = null) : StorefrontChatCard;

/// <summary>
/// Ziyaretçi sitede kayıtlıysa "kayıtlı adresinize gönderelim mi?" sorusu: adres seçilir (action: use_saved_address,
/// savedAddressId) ya da yeni adres girilir (action: new_address). SelectedId sepetteki adrestir (düzenlemede).
/// </summary>
public sealed record StorefrontSavedAddressesCard(
    IReadOnlyList<StorefrontSavedAddressOption> Options,
    string? SelectedId) : StorefrontChatCard;

/// <summary>
/// Kayıtlı adres. Title ilçe / il'dir (telefon doğrulandıysa adresin adıyla); Description açık adrestir ve telefon
/// doğrulanmadıysa maskelidir ("Ca*** Ma***").
/// </summary>
public sealed record StorefrontSavedAddressOption(string Id, string Title, string Description);

/// <summary>
/// Ödeme yöntemi seçimi (action: select_payment, paymentMethodCode). Notice: sepet tutarı üst limiti aştığı için sunulmayan
/// kapıda ödemenin açıklaması.
/// </summary>
public sealed record StorefrontPaymentOptionsCard(
    IReadOnlyList<StorefrontPaymentOption> Options,
    string? SelectedCode,
    string? Notice = null) : StorefrontChatCard;

/// <summary>
/// Seçilebilir ödeme yöntemi; Description havale için banka bilgisi, kapıda ödeme için eklenecek ücret, kartla ödeme için ödemenin
/// nerede yapılacağıdır.
/// </summary>
public sealed record StorefrontPaymentOption(string Code, string Name, string? Description);

/// <summary>
/// Kartla ödeme: widget Lines'taki ürünleri ziyaretçinin sitedeki sepetine ekler ve sitenin ödeme sayfasını açar. Sipariş orada
/// verilir; sohbete sonuç yazılmaz. Changes son stok kontrolünde sepette değişenlerdir; doluysa sayfa kendiliğinden açılmaz,
/// ziyaretçi düğmeye basar. CouponCode sohbette verilen kupondur; ödeme sayfasında ziyaretçi girer.
/// </summary>
public sealed record StorefrontSiteCheckoutCard(
    IReadOnlyList<StorefrontSiteCheckoutLine> Lines,
    int ItemCount,
    decimal Total,
    string CurrencyCode,
    IReadOnlyList<string> Changes,
    string? CouponCode) : StorefrontChatCard;

/// <summary>Sitenin sepetine eklenecek satır; VariantId varyantın sitedeki kimliğidir.</summary>
public sealed record StorefrontSiteCheckoutLine(
    string VariantId,
    string ProductName,
    string? VariantLabel,
    int Quantity,
    decimal LineTotal);

/// <summary>
/// Sipariş özeti: "Siparişi onayla" (action: confirm_order, confirmationKey + isteğe bağlı note) ve düzenleme
/// düğmeleri (edit_customer, edit_address, edit_payment). ConfirmationKey özetin içeriğinden üretilir; özet onaydan
/// önce değişirse (fiyat, stok, adres) sipariş verilmez, güncel özet döner. StockCheckedDate stoğun siteden okunduğu an
/// (UTC); Changes o kontrolde sepette değişenler (tükenen ürün, düşen adet, yeni fiyat), değişiklik yoksa boştur. Bu
/// alanlar eklenmeden önce kaydedilen kartlarda ikisi de yoktur. PaymentFee kapıda ödeme ücretidir (GrandTotal'e dahil, ücret
/// yoksa null). DiscountTotal sohbette verilen kuponun (CouponCode) indirimidir, GrandTotal'den düşülmüştür; indirim
/// uygulanamadıysa null'dır ve CouponNote nedenini söyler. ShippingFee kargo ücretidir (GrandTotal'e dahil; mağaza ücret girmediyse
/// null, ücretsiz kargo sınırı aşıldıysa 0). Bilgiler sitedeki üyeden geldiyse ve telefon
/// doğrulanmadıysa CustomerName, Email ve ShippingAddress maskelidir.
/// </summary>
public sealed record StorefrontOrderSummaryCard(
    IReadOnlyList<StorefrontCartCardLine> Lines,
    int ItemCount,
    decimal ProductTotal,
    decimal? PaymentFee,
    decimal GrandTotal,
    string CurrencyCode,
    string CustomerName,
    string Phone,
    string? Email,
    string ShippingAddress,
    string PaymentMethodCode,
    string PaymentMethodName,
    string? Notice,
    DateTime? StockCheckedDate,
    IReadOnlyList<string>? Changes,
    string ConfirmationKey,
    decimal? DiscountTotal = null,
    string? CouponCode = null,
    string? CouponNote = null,
    decimal? ShippingFee = null) : StorefrontChatCard;

/// <summary>
/// Kurala bağlı kupon: kod kopyalanır. Sohbetten verilen siparişte indirim sipariş özetinde kendiliğinden düşülür, siteden
/// alışverişte kod ödeme adımında girilir. DiscountText: "%10 indirim". MinOrderAmount: kuponun geçerli olduğu en düşük sepet
/// (TL), EndDate: son günü; yoksa null.
/// </summary>
public sealed record StorefrontCouponCard(
    string Code,
    string DiscountText,
    decimal? MinOrderAmount,
    DateTime? EndDate) : StorefrontChatCard;

/// <summary>
/// Sohbette kart ödemesi alındığı dönemin kartı. Yenisi yazılmaz; eski mesajlar okunabilsin diye durur (kartla ödeme artık
/// <see cref="StorefrontSiteCheckoutCard"/>).
/// </summary>
public sealed record StorefrontCardPaymentCard(
    string PaymentUrl,
    decimal Amount,
    string CurrencyCode,
    DateTime ExpireDate,
    bool IsTest) : StorefrontChatCard;

/// <summary>
/// Sipariş sonucu. Status: sent (sipariş iletildi, OrderNumber dolu), pending (sonuç kesin değil; mağaza kontrol eder),
/// failed (oluşturulamadı; tekrar onaylanabilir), payment_failed (yalnız eski mesajlarda: kartla ödeme tamamlanmadı).
/// BankTransferInfo havale seçildiyse doludur.
/// </summary>
public sealed record StorefrontOrderResultCard(
    string Status,
    string? OrderNumber,
    decimal GrandTotal,
    string CurrencyCode,
    string PaymentMethodName,
    string? BankTransferInfo,
    string Message) : StorefrontChatCard;
