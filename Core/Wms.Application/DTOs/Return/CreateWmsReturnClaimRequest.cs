using System.Collections.Generic;

namespace Wms.Application.DTOs.Return;

/// <summary>
/// Müşterinin iade talebi. Sipariş ve şirket rotadan gelir; belge numarası servis tarafından üretilir.
/// </summary>
public sealed record CreateWmsReturnClaimRequest(
    List<CreateWmsReturnClaimLineRequest> Items,
    string? ReturnReasonCode = null,
    string? AfterReturnActionCode = null,
    string? DeliveryCompanyCode = null,
    string? CustomerNote = null);
