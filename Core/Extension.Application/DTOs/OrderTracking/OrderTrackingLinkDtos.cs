using System;

namespace Extension.Application.DTOs.OrderTracking;

// ══════════════════════════════════════════════════════════════════════════════
// Personel uçları (yetki ister)
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Siparişe müşteri bağlantısı açma isteği. Sipariş sağlayıcıda doğrulanır; <paramref name="IsSendSms"/>
/// true ise bağlantı siparişin teslimat telefonuna SMS ile de gönderilir.
/// </summary>
public sealed record CreateOrderTrackingLinkRequest(
    Guid CompanyId,
    Guid ExtensionId,
    string OrderNo,
    bool IsSendSms = false);

/// <summary>Bağlantıyı kapatır ya da yeniden açar (liste satırındaki switch).</summary>
public sealed record OrderTrackingLinkStatusRequest(
    Guid CompanyId,
    Guid Id,
    bool IsActive);

/// <summary>Var olan bağlantıyı siparişin telefonuna SMS ile (yeniden) gönderir.</summary>
public sealed record OrderTrackingLinkSmsRequest(
    Guid CompanyId,
    Guid Id);

/// <summary>Şirketin bağlantı açabileceği sağlayıcıların listesi isteği.</summary>
public sealed record OrderTrackingLinkProviderRequest(Guid CompanyId);

/// <summary>
/// Personel listesindeki bağlantı. <paramref name="Url"/> müşteriye gönderilecek tam adrestir
/// (istemci uygulamanın adresi <c>ClientApp</c> ayarından okunur, kayıtta tutulmaz).
/// </summary>
public sealed record OrderTrackingLinkResponse(
    Guid Id,
    Guid ExtensionId,
    string? ExtensionName,
    string OrderNumber,
    string Url,
    DateTime ExpireDate,
    bool IsActive,
    bool IsExpired,
    int AccessCount,
    DateTime? LastAccessDate,
    DateTime? SmsSentDate,
    DateTime CreatedDate);

/// <summary>
/// Bağlantı oluşturma / SMS gönderme sonucu. SMS gönderilemese bile bağlantı geçerlidir;
/// <paramref name="IsSmsSent"/> false döner ve sebebi <paramref name="SmsError"/>'dadır.
/// </summary>
public sealed record OrderTrackingLinkResultResponse(
    OrderTrackingLinkResponse Link,
    bool IsSmsSent,
    string? MaskedPhone,
    string? SmsError);

/// <summary>Şirkette etkin ve sipariş okuması desteklenen sağlayıcı.</summary>
public sealed record OrderTrackingLinkProviderResponse(
    Guid ExtensionId,
    string Code,
    string Name);

// ══════════════════════════════════════════════════════════════════════════════
// Müşteri uçları (AllowAnonymous) — sipariş yalnızca bağlantıdan çözülür
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>Müşterinin açtığı bağlantının anahtarı.</summary>
public sealed record OrderTrackingLinkTokenRequest(string Token);

/// <summary>Bağlantının işaret ettiği sipariş: müşteri uçları şirket, sağlayıcı ve sipariş numarasını buradan alır.</summary>
public sealed record OrderTrackingLinkContextResponse(
    Guid CompanyId,
    Guid ExtensionId,
    string OrderNumber,
    DateTime ExpireDate);

/// <summary>
/// Müşterinin bağlantıyı açınca gördüğü sipariş. Şirket ve sağlayıcı kimliği, iade sebepleri ve
/// marka gibi şirket bazlı uçları çağırabilmek için döner.
/// </summary>
public sealed record OrderTrackingLinkOrderResponse(
    Guid CompanyId,
    Guid ExtensionId,
    string OrderNumber,
    DateTime ExpireDate,
    OrderTrackingDetailResponse Order);
