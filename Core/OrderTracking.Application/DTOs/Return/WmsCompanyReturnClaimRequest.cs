using System;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// Şirketin iade taleplerini tüm detayıyla okuma isteği (eski WMS'e aktarım için).
/// <paramref name="ClaimNumber"/> verilirse yalnızca o belge döner ve tarih aranmaz; verilmezse
/// <paramref name="StartDate"/> - <paramref name="EndDate"/> aralığı zorunludur.
/// </summary>
public sealed record WmsCompanyReturnClaimRequest(
    Guid CompanyId,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    string? ClaimNumber = null);
