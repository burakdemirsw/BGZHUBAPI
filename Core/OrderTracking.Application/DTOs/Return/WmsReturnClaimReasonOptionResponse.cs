namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// İade talebi ekranında gösterilen iade sebebi seçeneği (dbo.ReturnClaimReasons).
/// </summary>
public sealed record WmsReturnClaimReasonOptionResponse(
    string ReturnCode,
    string ReturnReasonDescription,
    int SortOrder);
