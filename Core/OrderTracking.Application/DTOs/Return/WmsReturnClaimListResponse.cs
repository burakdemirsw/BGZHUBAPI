using System;
using System.Collections.Generic;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// Siparişe ait iade kaydı (müşteri ekranı listesi).
/// </summary>
public sealed record WmsReturnClaimListResponse(
    Guid Id,
    string ReturnCode,
    DateTime ClaimDate,
    byte StatusCode,
    string? ReturnReasonCode,
    string? AfterReturnActionCode,
    string? CargoReferenceId,
    string? CargoTrackingNumber,
    List<WmsReturnClaimLineListResponse> Items);
