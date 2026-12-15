using System;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// İade talebinin onay/ret isteği. Not müşteriye gönderilen SMS'te ve belgede (<c>Note</c>) saklanır.
/// <paramref name="IsSendSms"/> false verilirse karar yazılır ama müşteriye SMS gönderilmez
/// (yanıtta <c>IsSmsSent=false</c> döner, hata mesajı olmaz).
/// </summary>
public sealed record WmsReturnClaimDecisionRequest(
    Guid CompanyId,
    string ClaimNumber,
    string? Note = null,
    bool IsSendSms = true);
