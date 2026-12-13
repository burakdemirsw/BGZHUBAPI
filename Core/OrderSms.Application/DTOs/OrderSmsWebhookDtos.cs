using System;

namespace OrderSms.Application.DTOs;

/// <summary>
/// E-ticaret sitesinden gelen sipariş bildirimi. Bildirim eklenti katmanında doğrulanıp kaydedilir
/// (<c>api/integrations/ticimax/webhook/order/{token}</c>) ve E-Ticaret SMS'e bununla verilir.
/// </summary>
/// <param name="EventId">Eklenti katmanındaki bildirim kaydı (dbo.ExtensionWebhookEvents.Id); E-Ticaret SMS kaydı aynı kimlikle açılır.</param>
/// <param name="CompanyId">Bildirimin şirketi.</param>
/// <param name="SourceCompanyExtensionId">Bildirimi gönderen site bağlantısı.</param>
/// <param name="ProviderCode">Site (ticimax).</param>
/// <param name="OrderId">Sitenin sipariş kimliği (Ticimax data.ID).</param>
/// <param name="OrderNumber">Sipariş numarası (data.SiparisNo).</param>
/// <param name="StatusCode">Siparişin yeni durumu (data.SiparisDurumu; WebSiparis.Durum ile aynı kodlar).</param>
/// <param name="IsOrderCreated">Yeni sipariş bildirimi (Ticimax "Sipariş Oluştu"); durum yoksa sipariş siteden okunurken alınır.</param>
/// <param name="Payload">Bildirimin verisi (şifre ve kişisel bilgiler çıkarılmış), kayıt için.</param>
public sealed record OrderSmsWebhookNotice(
    Guid EventId,
    Guid CompanyId,
    Guid SourceCompanyExtensionId,
    string ProviderCode,
    string? OrderId,
    string? OrderNumber,
    string? StatusCode,
    bool IsOrderCreated,
    string? Payload);

/// <summary>Bildirime cevap. <see cref="IsAccepted"/> false ise SMS için işlenmeyecek (ör. uygulama kapalı, site seçili değil).</summary>
public sealed record OrderSmsWebhookAckResponse(
    bool IsAccepted,
    string Message);

/// <summary>
/// Siteden gelen sipariş bildirimlerinin filtreli sayfası. Şirket istekte gelmez, oturumdaki kullanıcıdan okunur.
/// <see cref="SearchTerm"/> sipariş numarasında aranır; tarihler bildirimin geldiği gündür (Türkiye günü, dahil).
/// </summary>
/// <param name="Resource">Bildirim türü: order (durum değişikliği), order-created (yeni sipariş).</param>
/// <param name="StatusCode">1 Bekliyor, 2 SMS kaydı açıldı, 3 SMS gerekmedi, 4 İşlenemedi, 5 Reddedildi.</param>
public sealed record OrderSmsWebhookEventPagedRequest(
    int PageNumber = 1,
    int PageSize = 20,
    string? SearchTerm = null,
    string? Resource = null,
    byte? StatusCode = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <summary>Siteden gelen bildirim ve E-Ticaret SMS'teki sonucu.</summary>
/// <param name="OrderNumber">Bildirimdeki sipariş numarası; okunamadıysa null.</param>
/// <param name="OrderStatusName">Bildirimdeki sipariş durumunun adı; bildirim SMS'e alınmadıysa null.</param>
/// <param name="ResultMessage">Sonucun açıklaması ya da SMS gitmemesinin nedeni.</param>
/// <param name="SmsStatusCode">Bildirimle açılan SMS'in durumu (gönderim kaydı); SMS açılmadıysa null.</param>
/// <param name="Payload">Sitenin gönderdiği veri (şifre ve kişisel bilgiler çıkarılmış).</param>
public sealed record OrderSmsWebhookEventResponse(
    Guid Id,
    string Resource,
    string? OrderNumber,
    string? OrderStatusCode,
    string? OrderStatusName,
    byte StatusCode,
    string? ResultMessage,
    byte? SmsStatusCode,
    int TryCount,
    DateTime? ProcessedDate,
    string? Payload,
    DateTime CreatedDate);
