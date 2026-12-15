using System;

namespace OrderTracking.Application.DTOs;

/// <summary>
/// Sipariş için doğrulama kodu oluşturulduğunda dönen bilgi. Kodun kendisi <b>dönmez</b>;
/// müşteriye SMS ile gider.
/// </summary>
public sealed record OrderTrackingVerificationResponse(
    string OrderNumber,
    string? MaskedPhone,
    DateTime ExpireDate,
    int RemainingSeconds);
