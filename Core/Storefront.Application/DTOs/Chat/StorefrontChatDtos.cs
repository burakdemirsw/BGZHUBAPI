using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Storefront.Application.DTOs.Chat;

/// <summary>İsteğin geldiği yer: Origin başlığı, istemci IP'si ve tarayıcı bilgisi (controller doldurur).</summary>
public record StorefrontClientContext(string? Origin, string? Ip, string? UserAgent);

/// <summary>Widget'ın görünüm ayarlarını ister; anahtar script'teki data-key değeridir.</summary>
public record StorefrontChatConfigRequest(string PublicKey);

/// <summary>Widget'ın görünümü (müşteriye açık; iç ayar dönmez).</summary>
public record StorefrontChatConfigResponse(
    string Title,
    string? WelcomeMessage,
    string Position,
    string? AccentColor);

/// <summary>Sohbet oturumu açar; tarayıcıda saklanan token verilirse ve geçerliyse aynı oturum sürdürülür.</summary>
public record StartStorefrontChatSessionRequest(string PublicKey, string? SessionToken);

/// <summary>Oturum: token yalnız bu cevapta açık döner, sunucuda özeti tutulur.</summary>
public record StorefrontChatSessionResponse(
    string SessionToken,
    DateTime ExpireDate,
    bool IsNew,
    IReadOnlyList<StorefrontChatMessageResponse> Messages);

/// <summary>Ziyaretçinin yazdığı mesaj.</summary>
public record SendStorefrontChatMessageRequest(string PublicKey, string SessionToken, string Text);

/// <summary>
/// Oturumun mesaj geçmişini ister. After verilirse yalnız o tarihten sonra yazılan mesajlar döner (widget sohbet
/// açıkken temsilci mesajlarını bununla yoklar).
/// </summary>
public record StorefrontChatHistoryRequest(string PublicKey, string SessionToken, DateTime? After = null);

/// <summary>
/// Sohbet mesajı. Role: visitor / assistant / operator (panelden yazan müşteri temsilcisi). Cards: asistanın
/// gösterdiği butonlu kartlar (yoksa null).
/// </summary>
public record StorefrontChatMessageResponse(
    Guid Id,
    string Role,
    string Text,
    JsonElement? Cards,
    DateTime CreatedDate);

/// <summary>Mesaj gönderiminin sonucu: kaydedilen ziyaretçi mesajı ve (varsa) asistanın cevapları, sırasıyla.</summary>
public record SendStorefrontChatMessageResponse(IReadOnlyList<StorefrontChatMessageResponse> Messages);

/// <summary>
/// Kart düğmesinin işlemi. Fiyat istekte gelmez; dış sistemden canlı okunur.
/// Sepet: add_to_cart (ProductId, VariantId, Quantity; adet verilmezse 1), view_cart,
/// update_cart_quantity (LineId, Quantity; 0 satırı çıkarır), remove_from_cart (LineId).
/// Sipariş: start_checkout, save_customer (Customer), verify_phone (Code), resend_code, save_address (Address),
/// select_payment (PaymentMethodCode), confirm_order (ConfirmationKey, Note), edit_customer, edit_address, edit_payment.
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
    string? Note = null);

/// <summary>Müşteri bilgisi formu. Telefon cep telefonudur (05XX XXX XX XX); e-posta zorunludur.</summary>
public record StorefrontCheckoutCustomerInput(
    string? FirstName,
    string? LastName,
    string? Phone,
    string? Email);

/// <summary>Teslimat adresi formu. Alıcı adı / telefonu boşsa müşteri bilgisi kullanılır.</summary>
public record StorefrontCheckoutAddressInput(
    string? RecipientFirstName,
    string? RecipientLastName,
    string? Phone,
    string? City,
    string? District,
    string? Address,
    string? ZipCode);
