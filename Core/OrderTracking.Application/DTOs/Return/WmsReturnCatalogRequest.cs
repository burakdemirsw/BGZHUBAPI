using System;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// Şirket bazlı iade kataloğu istekleri (iade sebepleri, talep öncesi maddeler, kargo şirketleri).
/// </summary>
public sealed record WmsReturnCatalogRequest(Guid CompanyId);
