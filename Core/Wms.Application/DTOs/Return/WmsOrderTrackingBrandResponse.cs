using System;

namespace Wms.Application.DTOs.Return;

/// <summary>
/// Sipariş takip / iade ekranının şirket bazlı görünüm ve gönderim ayarları.
/// Marka adı ayarda boşsa şirketin adı döner.
/// </summary>
public sealed record WmsOrderTrackingBrandResponse(
    Guid CompanyId,
    string BrandName,
    string? LogoUrl,
    string? SmsExtensionCode);
