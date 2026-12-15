namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// İade talebi ekranında gösterilen iade sebebi seçeneği (dbo.WmsReturnClaimReasons).
/// </summary>
public sealed record WmsReturnClaimReasonOptionResponse(
    string ReturnCode,
    string ReturnReasonDescription,
    int SortOrder);
