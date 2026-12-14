using System;
using System.Collections.Generic;
using Storefront.Application.DTOs.Catalog;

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
    bool IsSizeFinderEnabled,
    bool IsOperatorRequestEnabled,
    bool IsOrderCancelEnabled,
    string OrderCancelMode,
    string OrderCancelLimit,
    string? OrderSourceName,
    bool IsCartReminderEnabled,
    int CartReminderHours,
    bool IsProductPairingEnabled,
    DateTime? ProductPairsDate,
    int ProductPairsOrderCount,
    IReadOnlyList<StorefrontPageTeaserSetting> PageTeasers);

/// <summary>
/// Widget'ın bağlanabileceği e-ticaret eklentisi. CanOrder: sohbetten sipariş alınabiliyor; değilse asistan ürün danışmanıdır
/// (ürün bulur, soru yanıtlar, ürün sayfasına götürür) ve panel ödeme / kargo ayarlarını göstermez. DefaultOrderSource: firma
/// seçmediyse siparişin siteye yazılan kaynağı; sipariş alınamayan sitede null.
/// </summary>
public record StorefrontSourceOptionResponse(
    Guid CompanyExtensionId,
    string Code,
    string Name,
    bool IsEnabled,
    bool CanOrder = false,
    string? DefaultOrderSource = null);

/// <summary>
/// Ayar ekranının ilk yüklemesi: kayıtlı widget (yoksa null), seçilebilecek eklentiler, ürün dizininin durumu (widget
/// yoksa null), müşteriye açık sipariş takip sayfası (site Sipariş Takip &amp; İade'de kullanılmıyorsa null).
/// SmsTerminals: asistanın haber (stok, fiyat, havale, sepet) ve sipariş durumu SMS'lerinin gidebileceği eklentiler (NetGSM, Telsam).
/// </summary>
public record StorefrontWidgetPageResponse(
    StorefrontWidgetResponse? Widget,
    IReadOnlyList<StorefrontSourceOptionResponse> Sources,
    StorefrontCatalogStatusResponse? Catalog,
    string? OrderTrackingUrl,
    IReadOnlyList<StorefrontSmsTerminalResponse> SmsTerminals);

/// <summary>Şirketin SMS gönderebilen eklentisi.</summary>
public record StorefrontSmsTerminalResponse(Guid CompanyExtensionId, string Name, bool IsEnabled);

/// <summary>
/// Widget ayarını kaydeder (yoksa açar, varsa günceller). Şirket istekte gelmez, oturumdaki kullanıcıdan okunur.
/// AllowedDomains: "www.ornek.com", "https://ornek.com/" gibi yazımlar alan adına çevrilir.
/// IsPhoneRequiredBeforeChat verilmezse kayıtlı değer korunur (yeni widget'ta açık). LauncherText: sohbet düğmesinin
/// yanında çıkan balonun yazısı (en fazla 80 karakter; boşsa balon çıkmaz). IsLauncherTextEnabled: balon sayfa açılınca
/// kendiliğinden çıksın; verilmezse kayıtlı değer korunur (yeni widget'ta açık).
/// WorkingHours (müşteri temsilcisi mesai saatleri) verilmezse kayıtlı değer korunur.
/// MaxAiCostPerChat: bir sohbette yapay zekâya harcanabilecek en fazla tutar (TL); boşsa sınır yoktur.
/// VisibilityMode: sohbet sitede her zaman (always), yalnız mesai saatlerinde (within) ya da yalnız mesai dışında (outside)
/// görünür; saatler WorkingHours günleridir. Verilmezse kayıtlı değer korunur.
/// Shortcuts (yönlendirmeler) verilmezse kayıtlı değer korunur; boş liste bütün yönlendirmeleri kaldırır.
/// CriticalStock: sohbette satılabilir stok bulunurken sitedeki stoktan her varyant için düşülen adet (0: düşülmez).
/// Verilmezse kayıtlı değer korunur.
/// ThemeCode: sohbet penceresinin hazır görünümü (classic, boutique, soft, dark). Verilmezse kayıtlı değer korunur.
/// PrivacyNoticeUrl: mağazanın KVKK aydınlatma metninin adresi (yalnız https, en fazla 500 karakter). Verilmezse kayıtlı
/// değer korunur; boş metin bağlantıyı kaldırır.
/// LauncherStyle: sitedeki sohbet düğmesinin biçimi; round (yuvarlak simge) ya da bar (başlıklı çubuk). Verilmezse kayıtlı
/// değer korunur.
/// IsStockAlertEnabled: asistan stokta olmayan ürün için "gelince haber ver" isteği alır. IsPriceAlertEnabled: ürünün fiyatı
/// düşünce haber isteği alır. IsTransferFollowUpEnabled: sohbetten havaleyle verilen siparişin ödemesi onaylanınca müşteriye
/// yazılır, TransferReminderHours (1-168) saat içinde gelmezse bir kez hatırlatılır; IsTransferSmsEnabled: bu mesajlar SMS ile
/// de gider. Verilmeyen ayar korunur. SMS gönderen bir özellik istekte açılıyorsa StockAlertSmsCompanyExtensionId (ortak SMS
/// terminali) zorunludur.
/// IsOrderStatusEnabled: asistan, telefonunu SMS koduyla doğrulayan ziyaretçiye siparişlerinin durumunu gösterir; açıkken
/// OrderStatusSmsCompanyExtensionId (kodu gönderen SMS terminali) zorunludur. Verilmezse ikisi de korunur.
/// IsSizeFinderEnabled: sitenin ürün sayfasında "Bedenimi Bul" düğmesi görünür. Verilmezse kayıtlı değer korunur (yeni widget'ta açık).
/// IsOperatorRequestEnabled: asistan çözemediği konuda "Yetkiliye bildireyim mi?" diye sorar. Verilmezse kayıtlı değer korunur
/// (yeni widget'ta açık).
/// IsOrderCancelEnabled: telefonunu doğrulayan ziyaretçi siparişini sohbetten iptal edebilir; yalnız sipariş durumu açıkken
/// çalışır. OrderCancelMode: cancel (sipariş sitede hemen iptal edilir) ya da request (iptal talebi olur, mağaza sonuçlandırır).
/// OrderCancelLimit: preparation (hazırlanmaya başlayana kadar) ya da shipping (kargoya verilene kadar). Verilmeyen korunur.
/// OrderSourceName: sohbetten verilen siparişin sitedeki kaynağı (en fazla 50 karakter). Verilmezse kayıtlı değer korunur; boş
/// metin sitenin varsayılan kaynağına (DefaultOrderSource) döner.
/// IsCartReminderEnabled: siparişe dönmeyen sepet için, kampanya SMS'ine izin veren ziyaretçiye son hareketinden
/// CartReminderHours (1-72) saat sonra bir kez SMS gider; izin formlarda sorulur. Ortak SMS terminalini kullanır. Verilmeyen korunur.
/// IsProductPairingEnabled: sepete eklenen ürünün yanında birlikte alınan ürünler önerilir. Verilmezse kayıtlı değer korunur.
/// PageTeasers: ürün sayfasında ve sepette kendiliğinden açılan balonlar; verilmeyen sayfanın kaydı korunur.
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
    bool? IsSizeFinderEnabled = null,
    bool? IsOperatorRequestEnabled = null,
    bool? IsOrderCancelEnabled = null,
    string? OrderCancelMode = null,
    string? OrderCancelLimit = null,
    string? OrderSourceName = null,
    bool? IsCartReminderEnabled = null,
    int? CartReminderHours = null,
    bool? IsProductPairingEnabled = null,
    IReadOnlyList<StorefrontPageTeaserSetting>? PageTeasers = null);
