using System;

namespace OrderSms.Application.DTOs;

/// <summary>
/// E-ticaret sitesinden gelen sipariş bildirimi. Bildirim eklenti katmanında doğrulanıp kaydedilir
/// (<c>api/integrations/ticimax/webhook/order/{token}</c>) ve E-Ticaret SMS'e bununla verilir.
/// </summary>
/// <param name="CompanyId">Bildirimin şirketi.</param>
/// <param name="SourceCompanyExtensionId">Bildirimi gönderen site bağlantısı.</param>
/// <param name="ProviderCode">Site (ticimax).</param>
/// <param name="OrderId">Sitenin sipariş kimliği (Ticimax data.ID).</param>
/// <param name="OrderNumber">Sipariş numarası (data.SiparisNo).</param>
/// <param name="StatusCode">Siparişin yeni durumu (data.SiparisDurumu; WebSiparis.Durum ile aynı kodlar).</param>
/// <param name="IsOrderCreated">Yeni sipariş bildirimi (Ticimax "Sipariş Oluştu"); durum yoksa sipariş siteden okunurken alınır.</param>
/// <param name="Payload">Bildirimin verisi (şifre ve kişisel bilgiler çıkarılmış), kayıt için.</param>
public sealed record OrderSmsWebhookNotice(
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
