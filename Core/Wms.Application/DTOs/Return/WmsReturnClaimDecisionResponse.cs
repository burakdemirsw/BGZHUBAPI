using System;

namespace Wms.Application.DTOs.Return;

/// <summary>
/// İade talebinin onay/ret sonucu. Müşteriye bilgilendirme SMS'i gönderilir; SMS gönderilemese bile
/// karar kaydedilir (<see cref="IsSmsSent"/> false döner ve sebebi <see cref="SmsError"/>'dadır).
/// </summary>
/// <param name="OrderStatusError">Sitedeki siparişin durumu ayardaki gibi değiştirilemediyse sebebi; karar yine geçerlidir.</param>
public sealed record WmsReturnClaimDecisionResponse(
    Guid Id,
    string ClaimNumber,
    string OrderNumber,
    byte StatusCode,
    string? StatusName,
    string? Note,
    DateTime DecisionDate,
    bool IsSmsSent,
    string? MaskedPhone,
    string? SmsError,
    string? OrderStatusError);
