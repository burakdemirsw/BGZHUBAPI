using System;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// İade talebinin personel tarafından iptal isteği. Belge numarası şirket içinde benzersiz olduğu için
/// sağlayıcı ve sipariş numarası istenmez. Not belgede (<c>Note</c>) saklanır.
/// </summary>
public sealed record WmsReturnClaimCancelRequest(
    Guid CompanyId,
    string ClaimNumber,
    string? Note = null);
