using System;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// Personel ekranı: iade talebinin iade kargosu hareketleri isteği. Talep numarası şirket içinde tekil
/// olduğu için sağlayıcı ve sipariş numarası istenmez.
/// </summary>
public sealed record WmsReturnClaimCargoTrackingRequest(
    Guid CompanyId,
    string ClaimNumber);
