using System;

namespace Storefront.Application.DTOs.Order;

/// <summary>
/// Web Sitesi AI Asistanı'nın telefon bildirimi tipleri (dbo.PushNotificationTypes.Code). Tipler
/// StorefrontPushNotificationTypeProvider'da tanımlıdır; şirket Bildirim Ayarları'ndan aç / kapatır.
/// </summary>
public static class StorefrontPushTypes
{
    /// <summary>Uygulama Tanımları'ndaki uygulama kodu.</summary>
    public const string AppCode = "STOREFRONT_ASSISTANT";

    /// <summary>Ayarlar ekranı; ürün listesi bildirimi burayı açar ve onu görenler alır.</summary>
    public const string SettingsMenuUrl = "/storefront/settings";

    /// <summary>
    /// Sohbetler ekranı; sipariş bildirimleri siparişin verildiği sohbeti açar (<c>?id=</c> sohbet) ve bu menüyü görenler
    /// alır.
    /// </summary>
    public const string ConversationsUrl = "/storefront/conversations";

    /// <summary>Sipariş siteye gönderildi ama sonucu alınamadı; mağaza kontrol etmeli.</summary>
    public const string OrderUncertain = "SF_ORDER_UNCERTAIN";

    /// <summary>Asistan üzerinden verilen sipariş sitede oluştu.</summary>
    public const string NewOrder = "SF_NEW_ORDER";

    /// <summary>Site siparişi kabul etmedi ya da üye / adres yazılamadı.</summary>
    public const string OrderFailed = "SF_ORDER_FAILED";

    /// <summary>Müşteri siparişini sohbetten iptal etti ya da iptal talebi gönderdi.</summary>
    public const string OrderCancelled = "SF_ORDER_CANCELLED";

    /// <summary>Asistan konuyu çözemedi, müşteri yetkiliye bildirilmesini istedi. Kapalıysa asistan bildirmeyi önermez.</summary>
    public const string OperatorRequested = "SF_OPERATOR_REQUESTED";

    /// <summary>Talepler ekranı; yeni talep bildirimi burayı açar ve bu menüyü görenler alır.</summary>
    public const string LeadsUrl = "/storefront/leads";

    /// <summary>Ziyaretçi sohbetten talep bıraktı (teklif, demo, görüşme).</summary>
    public const string NewLead = "SF_NEW_LEAD";

    /// <summary>Ürün listesi siteden okunamıyor (yalnız sorun ilk başladığında).</summary>
    public const string CatalogSyncFailed = "SF_CATALOG_SYNC_FAILED";

    /// <summary>Ziyaretçi sitedeki sohbete mesaj yazdı.</summary>
    public const string NewMessage = "SF_NEW_MESSAGE";
}

/// <summary>Bildirimin konusu olan ziyaretçi mesajı.</summary>
/// <param name="CompanyId">Sohbetin şirketi.</param>
/// <param name="SessionId">Sohbet; bildirime dokununca açılır, aynı sohbetin bildirimleri birbirinin yerine geçer.</param>
/// <param name="VisitorName">Ziyaretçinin adı (verdiyse); yalnız bildirim metninde gösterilir.</param>
/// <param name="Preview">Mesajın tek satırlık hâli (fotoğrafta "Fotoğraf").</param>
/// <param name="IsWaitingOperator">Asistan cevap vermeyecek: sohbeti temsilci devralmış ya da şirketin AI kredisi bitmiş.</param>
public sealed record StorefrontMessagePush(
    Guid CompanyId,
    Guid SessionId,
    string? VisitorName,
    string Preview,
    bool IsWaitingOperator);

/// <summary>Asistanın çözemediği, müşterinin yetkiliye bildirilmesini istediği konu.</summary>
/// <param name="CompanyId">Sohbetin şirketi.</param>
/// <param name="SessionId">Sohbet; bildirime dokununca açılır, hatırlatma ilk bildirimin yerine geçer.</param>
/// <param name="VisitorName">Müşterinin adı (verdiyse); yalnız bildirim metninde gösterilir.</param>
/// <param name="VisitorPhone">Müşterinin telefonu (verdiyse); yalnız bildirim metninde gösterilir.</param>
/// <param name="Reason">Asistanın yazdığı kısa konu.</param>
/// <param name="IsReminder">Müşteri daha önce istemişti, hâlâ cevap bekliyor.</param>
public sealed record StorefrontOperatorRequestPush(
    Guid CompanyId,
    Guid SessionId,
    string? VisitorName,
    string? VisitorPhone,
    string? Reason,
    bool IsReminder);

/// <summary>Müşterinin sohbetten yaptığı sipariş iptali.</summary>
/// <param name="CompanyId">Siparişin şirketi.</param>
/// <param name="SessionId">İptalin yapıldığı sohbet; bildirime dokununca açılır.</param>
/// <param name="OrderNumber">Sitedeki sipariş numarası.</param>
/// <param name="CustomerName">Siparişin alıcısı; yalnız bildirim metninde gösterilir.</param>
/// <param name="CustomerMobile">SMS ile doğrulanan numara; yalnız bildirim metninde gösterilir.</param>
/// <param name="PaymentName">Ödeme yönteminin adı.</param>
/// <param name="IsRequest">Sipariş iptal edilmedi, iptal talebi mağazada bekliyor.</param>
/// <param name="IsPaid">Tutar ödenmişti; iadesini mağaza yapar.</param>
/// <param name="IsExported">Sipariş başka bir programa (ERP) aktarılmıştı.</param>
public sealed record StorefrontOrderCancelPush(
    Guid CompanyId,
    Guid SessionId,
    string OrderNumber,
    string? CustomerName,
    string CustomerMobile,
    string? PaymentName,
    bool IsRequest,
    bool IsPaid,
    bool IsExported);

/// <summary>Bildirimin konusu olan asistan siparişi.</summary>
/// <param name="CompanyId">Siparişin şirketi.</param>
/// <param name="OrderId">Sipariş kaydı (aynı siparişin bildirimleri telefonda birbirinin yerine geçer).</param>
/// <param name="SessionId">Siparişin verildiği sohbet; bildirime dokununca açılır.</param>
/// <param name="OrderNumber">Sitedeki sipariş numarası (gönderildiyse).</param>
/// <param name="GrandTotal">Sipariş tutarı.</param>
/// <param name="CurrencyCode">Para birimi (TRY bildirimde TL yazılır).</param>
/// <param name="PaymentName">Ödeme yönteminin adı.</param>
/// <param name="IsBankTransfer">Ödeme havale / EFT ile yapılacak (ödeme bekleniyor).</param>
/// <param name="CustomerName">Müşterinin adı soyadı.</param>
/// <param name="CustomerMobile">Müşteriye dönülebilsin diye bildirim metninde gösterilir (gönderim kaydına yazılmaz).</param>
/// <param name="ErrorMessage">Sipariş oluşturulamadıysa nedeni.</param>
/// <param name="ChannelCode">Sipariş sosyal medyadan (Sosyal Medya AI Asistanı) verildiyse kanalı; bildirim o konuşmayı açar.</param>
public sealed record StorefrontOrderPush(
    Guid CompanyId,
    Guid OrderId,
    Guid SessionId,
    string? OrderNumber,
    decimal GrandTotal,
    string CurrencyCode,
    string PaymentName,
    bool IsBankTransfer,
    string CustomerName,
    string? CustomerMobile,
    string? ErrorMessage,
    string? ChannelCode = null);
