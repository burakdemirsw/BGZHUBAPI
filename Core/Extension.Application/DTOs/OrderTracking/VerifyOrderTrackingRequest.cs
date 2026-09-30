using System;

namespace Extension.Application.DTOs.OrderTracking;

/// <summary>
/// Müşterinin sipariş takip ekranında girdiği 6 haneli doğrulama kodu, doğrulanacak siparişle birlikte.
/// </summary>
public sealed record VerifyOrderTrackingRequest(
    Guid CompanyId,
    Guid ExtensionId,
    string OrderNo,
    string Key);
