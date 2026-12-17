using System;

namespace Storefront.Application.DTOs.Attribution;

/// <summary>
/// Widget: sohbet eden ziyaretçi sitede sipariş verdi; sipariş numarası sitenin sipariş sonu sayfasındaki satın alma
/// bilgisinden (dataLayer <c>purchase</c>) okunur. Amount ve CurrencyCode tarayıcının bildirdiğidir; sitenin sipariş
/// bildirimi gelince onunkiyle değişir. Cevap beklenmez, eşleşmeyen bildirim sessizce atlanır. Sohbet SessionToken ile ya
/// da sohbetteki bağlantıdan gelen ChatCode ile (token'ın SHA-256 özeti, oturumun TokenHash'i; 64 küçük harf hex) bulunur.
/// </summary>
public sealed record StorefrontSiteOrderRequest(
    string PublicKey,
    string? SessionToken,
    string? OrderNumber,
    decimal? Amount = null,
    string? CurrencyCode = null,
    string? ChatCode = null);

/// <summary>
/// Sitenin sipariş bildirimi (Ticimax, ikas). ExternalOrderId sitenin iç numarası (<c>ID</c>), MemberId üye numarası
/// (<c>UyeID</c>; misafirde boş). Amount KDV dahil genel toplam; bildirimde yoksa (Ticimax) null kalır, sipariş siteden okunur.
/// IsCreated: yeni sipariş bildirimi; sohbetlerle yalnız o karşılaştırılır.
/// </summary>
public sealed record StorefrontOrderNotice(
    Guid CompanyId,
    Guid CompanyExtensionId,
    string OrderNumber,
    string? ExternalOrderId,
    string? MemberId,
    decimal? Amount,
    int? StatusCode,
    bool IsCreated);

/// <summary>Bildirimin sonucu; IsHandled false ise sipariş sohbetle ilgili değil.</summary>
public sealed record StorefrontOrderNoticeResult(bool IsHandled, string Message);
