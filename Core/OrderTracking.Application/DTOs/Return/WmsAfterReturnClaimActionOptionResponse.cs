namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// İade paketi teslim alınınca yapılacak işlem seçeneği (dbo.AfterReturnClaimActions).
/// </summary>
public sealed record WmsAfterReturnClaimActionOptionResponse(
    string ActionCode,
    string ActionDescription,
    int SortOrder);
