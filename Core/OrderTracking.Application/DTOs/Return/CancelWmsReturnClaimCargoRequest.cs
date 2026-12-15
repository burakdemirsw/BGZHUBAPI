using System;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// İade talebinin açık kargo gönderisini iptal etme isteği.
/// </summary>
public sealed record CancelWmsReturnClaimCargoRequest(
    Guid CompanyId,
    Guid ExtensionId,
    string OrderNo,
    string ClaimNumber);
