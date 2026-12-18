using System;

namespace Storefront.Application.DTOs.Widget;

/// <summary>
/// Widget ayarındaki yönlendirme (dbo.StorefrontWidgets.ShortcutsJson). Type: order_tracking (şirketin sipariş takip sayfası;
/// adresi sunucu üretir), link (Url'deki sayfa) ya da message (sohbeti açıp Message'ı sorar). Label düğmenin yazısıdır.
/// Asistan sipariş takip ve link yönlendirmelerini sohbette kart olarak da gösterir. AssistantHint: asistanın bu sayfayı ne zaman göstereceği (yalnız link; boşsa Label'a göre karar verir).
/// IsShownInLauncher: fare sohbet düğmesinin üstüne gelince çevresinde, dokunmatik ekranda balonun altında da görünür.
/// IsPopup: sayfa yeni sekme yerine sitenin üstündeki pencerede (iframe) açılır; message türünde kullanılmaz.
/// IsShownInHeader: sohbetin başlığında da simge olarak durur (WhatsApp bağlantısı WhatsApp simgesiyle).
/// IsShownInChat: yeni sohbetin başında düğme olarak durur; alanı olmayan eski kayıtta açıktır (parametrenin varsayılanı).
/// Kapalıyken de asistan sayfa açanları konusu açılınca gösterir.
/// </summary>
public sealed record StorefrontShortcutSetting(
    string Type,
    string Label,
    string? Url = null,
    string? Message = null,
    string? AssistantHint = null,
    bool IsShownInLauncher = false,
    bool IsPopup = false,
    bool IsShownInHeader = false,
    bool IsShownInChat = true);

/// <summary>Widget'a giden yönlendirme: adresi çözülmüş ve şu an kullanılabilir olanlar (asistan notu dönmez).</summary>
public sealed record StorefrontShortcutResponse(
    string Type,
    string Label,
    string? Url,
    string? Message,
    bool IsShownInLauncher,
    bool IsPopup,
    bool IsShownInHeader,
    bool IsShownInChat);

/// <summary>Şirketin kullandığı eklentinin tanımı (ExtensionDefinitions): müşteriye açık adreslerde Id, sağlayıcı seçiminde Code.</summary>
public sealed record StorefrontExtensionRef(Guid Id, string Code);
