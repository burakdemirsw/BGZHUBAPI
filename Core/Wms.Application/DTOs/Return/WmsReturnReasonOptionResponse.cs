namespace Wms.Application.DTOs.Return;

/// <summary>
/// İade talebi ekranında gösterilen iade sebebi seçeneği (dbo.WmsReturnReasons).
/// </summary>
public sealed record WmsReturnReasonOptionResponse(
    string ReturnCode,
    string ReturnReasonDescription,
    int SortOrder);
