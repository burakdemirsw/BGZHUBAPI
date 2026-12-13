using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Storefront.Domain.Constants;

namespace Storefront.Application.DTOs.Chat;

/// <summary>
/// Asistan mesajında gösterilen düğmeli kart. JSON'da "type" alanı kartın türünü verir (product, cart_added, cart,
/// customer_form, phone_verification, address_form, payment_options, order_summary, card_payment, order_result, link; ziyaretçi mesajında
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
[JsonDerivedType(typeof(StorefrontCardPaymentCard), StorefrontCodes.CardTypes.CardPayment)]
[JsonDerivedType(typeof(StorefrontLinkCard), StorefrontCodes.CardTypes.Link)]
[JsonDerivedType(typeof(StorefrontViewedProductCard), StorefrontCodes.CardTypes.ViewedProduct)]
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
/// Ziyaretçi mesajının kartı: mesajı yazarken detayına baktığı ürün. Asistana (ve temsilciye) "bunun kumaşı" gibi
/// soruların hangi ürün için olduğunu söyler; ürün dizinden bulunur, adı istekten alınmaz.
/// </summary>
public sealed record StorefrontViewedProductCard(
    string ProductId,
    string Name,
    string? ImageUrl,
    string? ProductUrl) : StorefrontChatCard;

/// <summary>
/// Ziyaretçi mesajının kartı: gönderdiği fotoğraf (temizlenmiş JPEG'in adresi). Fotoğraf saklanamadıysa ImageUrl boştur;
/// widget ve panel o durumda yalnız "Fotoğraf" yazar.
/// </summary>
public sealed record StorefrontPhotoCard(string? ImageUrl) : StorefrontChatCard;

/// <summary>
/// Temsilci mesajının kartı: panelden gönderdiği dosya. Kind: image / video / document (StorefrontCodes.AttachmentKinds);
/// Size bayttır. Dosya adı temsilcinin cihazındaki addır.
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

/// <summary>"Sepetinize eklendi" kartı: "Sepete git" (action: view_cart) ve "Alışverişe devam" (widget'ta kapanır).</summary>
public sealed record StorefrontCartAddedCard(
    Guid LineId,
    string ProductName,
    string? VariantLabel,
    string? ImageUrl,
    int Quantity,
    decimal UnitPrice,
    string CurrencyCode,
    int CartItemCount,
    decimal CartTotal) : StorefrontChatCard;

/// <summary>
/// Sepet kartı: satırda adet artır / azalt (update_cart_quantity), çıkar (remove_from_cart) ve sepet boş değilse
/// "Siparişi tamamla" (start_checkout). Changes yalnız "Siparişi tamamla"daki stok kontrolü sepeti değiştirdiyse doludur.
/// </summary>
public sealed record StorefrontCartCard(
    IReadOnlyList<StorefrontCartCardLine> Lines,
    int ItemCount,
    decimal Total,
    string CurrencyCode,
    IReadOnlyList<string>? Changes = null) : StorefrontChatCard;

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

/// <summary>Asistanın bir cevabı: metin ve gösterilecek kartlar.</summary>
public sealed record StorefrontAssistantReply(string Text, IReadOnlyList<StorefrontChatCard> Cards);

/// <summary>Kart düğmesi işleminin sonucu: asistan mesajının metni ve kartı.</summary>
public sealed record StorefrontActionResult(string Text, StorefrontChatCard Card);

/// <summary>
/// Müşteri bilgisi formu (action: save_customer, customer alanıyla). Alanlar yalnız bu oturumda girilen bilgilerle
/// doldurulur; aynı telefonla daha önce açılmış kaydın ya da sitedeki üyenin bilgisi gösterilmez.
/// </summary>
public sealed record StorefrontCustomerFormCard(
    string? FirstName,
    string? LastName,
    string? Phone,
    string? Email) : StorefrontChatCard;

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

/// <summary>Ödeme yöntemi seçimi (action: select_payment, paymentMethodCode).</summary>
public sealed record StorefrontPaymentOptionsCard(
    IReadOnlyList<StorefrontPaymentOption> Options,
    string? SelectedCode) : StorefrontChatCard;

/// <summary>Seçilebilir ödeme yöntemi; Description havale için banka bilgisidir.</summary>
public sealed record StorefrontPaymentOption(string Code, string Name, string? Description);

/// <summary>
/// Sipariş özeti: "Siparişi onayla" (action: confirm_order, confirmationKey + isteğe bağlı note) ve düzenleme
/// düğmeleri (edit_customer, edit_address, edit_payment). ConfirmationKey özetin içeriğinden üretilir; özet onaydan
/// önce değişirse (fiyat, stok, adres) sipariş verilmez, güncel özet döner. StockCheckedDate stoğun siteden okunduğu an
/// (UTC); Changes o kontrolde sepette değişenler (tükenen ürün, düşen adet, yeni fiyat), değişiklik yoksa boştur. Bu
/// alanlar eklenmeden önce kaydedilen kartlarda ikisi de yoktur. Bilgiler sitedeki üyeden geldiyse ve telefon
/// doğrulanmadıysa CustomerName, Email ve ShippingAddress maskelidir.
/// </summary>
public sealed record StorefrontOrderSummaryCard(
    IReadOnlyList<StorefrontCartCardLine> Lines,
    int ItemCount,
    decimal ProductTotal,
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
    string ConfirmationKey) : StorefrontChatCard;

/// <summary>
/// Kartla ödeme: PaymentUrl'deki PayTR formu sohbet penceresinde açılır (ExpireDate'e kadar, UTC); kart bilgisi yalnız o forma
/// girilir. Sipariş ödeme alınınca siteye yazılır, sonucu ayrı mesajla (order_result) gelir. IsTest: para çekilmez.
/// </summary>
public sealed record StorefrontCardPaymentCard(
    string PaymentUrl,
    decimal Amount,
    string CurrencyCode,
    DateTime ExpireDate,
    bool IsTest) : StorefrontChatCard;

/// <summary>
/// Sipariş sonucu. Status: sent (sipariş iletildi, OrderNumber dolu), pending (sonuç kesin değil; mağaza kontrol eder),
/// failed (oluşturulamadı; tekrar onaylanabilir), payment_failed (kartla ödeme tamamlanmadı; sipariş verilmedi, tekrar
/// denenebilir). BankTransferInfo havale seçildiyse doludur.
/// </summary>
public sealed record StorefrontOrderResultCard(
    string Status,
    string? OrderNumber,
    decimal GrandTotal,
    string CurrencyCode,
    string PaymentMethodName,
    string? BankTransferInfo,
    string Message) : StorefrontChatCard;
