using System;

namespace OrderTracking.Application.DTOs;

/// <summary>
/// Doğrulama ekranının marka bilgisi isteği. Marka adı ve logo şirket ayarından çözüldüğü için
/// sağlayıcı istenmez.
/// </summary>
public sealed record OrderTrackingBrandRequest(Guid CompanyId);
