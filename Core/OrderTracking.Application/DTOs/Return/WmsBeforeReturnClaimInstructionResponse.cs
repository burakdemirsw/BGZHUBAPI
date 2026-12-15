namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// İade talebi açılmadan önce müşteriye gösterilen madde (dbo.WmsBeforeReturnClaimInstructions).
/// </summary>
public sealed record WmsBeforeReturnClaimInstructionResponse(
    int SortOrder,
    string Content);
