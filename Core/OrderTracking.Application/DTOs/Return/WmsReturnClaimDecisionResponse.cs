using System;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// İade talebinin onay/ret sonucu. Müşteriye bilgilendirme SMS'i gönderilir; SMS gönderilemese bile
/// karar kaydedilir (<see cref="IsSmsSent"/> false döner ve sebebi <see cref="SmsError"/>'dadır).
/// </summary>
/// <param name="IsSmsDisabled">Şirket bu SMS'i Ayarlar'dan kapattı; istekte gönderilsin dense de gitmedi (hata değildir).</param>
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
    string? OrderStatusError,
    bool IsSmsDisabled = false);
