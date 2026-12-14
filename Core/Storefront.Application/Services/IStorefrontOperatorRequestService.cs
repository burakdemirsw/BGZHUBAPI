using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Asistanın çözemediği konuda "Yetkiliye bildireyim mi?" sorusu: ziyaretçi onaylarsa mağazaya telefon bildirimi gider ve
/// sohbet panelde "Cevap Bekleyen"e düşer. İstek, temsilci yazana ya da panelde kapatılana kadar açık kalır; bu sürede
/// asistan cevaplamayı sürdürür.
/// </summary>
public interface IStorefrontOperatorRequestService
{
    /// <summary>Şirket "Müşteri yetkili bekliyor" bildirimini kapattıysa false: haber kimseye gitmeyeceği için önerilmez.</summary>
    Task<bool> IsEnabledAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Onay kartını hazırlar ve konuyu oturuma yazar; oturumu kaydetmez (asistan mesajıyla birlikte kaydedilir). İstek zaten
    /// açıksa yeniden sorulmaz, null döner.
    /// </summary>
    StorefrontOperatorRequestCard? Offer(StorefrontChatSession session, string? reason);

    /// <summary>
    /// İsteği açar ve mağazaya bildirir. İstek zaten açıksa yalnız son bildirimin üzerinden yeterli süre geçtiyse hatırlatır.
    /// Reason boşsa kartta gösterilen konu geçerlidir.
    /// </summary>
    Task<StorefrontOperatorRequestStatus> SendAsync(StorefrontChatSession session, string? reason, CancellationToken cancellationToken = default);

    /// <summary>Karttaki "Evet, bildir" düğmesi.</summary>
    Task<StorefrontActionResult> HandleAsync(StorefrontWidget widget, StorefrontChatSession session, CancellationToken cancellationToken = default);
}

/// <summary>Yetkiliye bildirme isteğinin sonucu.</summary>
public enum StorefrontOperatorRequestStatus
{
    Sent,
    /// <summary>İstek açıktı, mağazaya hatırlatıldı.</summary>
    Reminded,
    /// <summary>İstek açık ve kısa süre önce bildirildi; yeniden bildirim gitmedi.</summary>
    AlreadyNotified,
}
