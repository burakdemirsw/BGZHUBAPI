using System;

namespace Extension.Application.DTOs.OrderTracking;

/// <summary>
/// Doğrulama ekranının marka bilgisi isteği. Marka adı ve logo şirket ayarından çözüldüğü için
/// sağlayıcı istenmez.
/// </summary>
public sealed record OrderTrackingBrandRequest(Guid CompanyId);
