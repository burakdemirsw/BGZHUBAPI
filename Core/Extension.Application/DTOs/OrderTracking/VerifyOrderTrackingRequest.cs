namespace Extension.Application.DTOs.OrderTracking;

/// <summary>
/// Müşterinin sipariş takip ekranında girdiği 6 haneli doğrulama kodu.
/// </summary>
public sealed record VerifyOrderTrackingRequest(string Key);
