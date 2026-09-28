namespace Wms.Application.DTOs.Return;

/// <summary>
/// İade talebi açılmadan önce müşteriye gösterilen madde (dbo.WmsBeforeClaimInstructions).
/// </summary>
public sealed record WmsBeforeClaimInstructionResponse(
    int SortOrder,
    string Content);
