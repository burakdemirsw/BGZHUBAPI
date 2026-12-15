using System;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// İade talebinin iptal sonucu. Talebin açık kargo gönderisi firmada da iptal edilir; firma iptali
/// başaramazsa talep yine iptal edilir, gönderi açık kalır (<see cref="HasOpenCargo"/> true) ve sebebi
/// <see cref="CargoError"/>'dadır. İptal yeniden çağrılarak gönderi iptali tekrar denenebilir.
/// </summary>
public sealed record WmsReturnClaimCancelResponse(
    Guid Id,
    string ClaimNumber,
    string OrderNumber,
    byte StatusCode,
    string? StatusName,
    string? Note,
    DateTime CancelledDate,
    bool HasOpenCargo,
    string? CargoError);
