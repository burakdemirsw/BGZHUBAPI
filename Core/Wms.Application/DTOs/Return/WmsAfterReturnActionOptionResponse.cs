namespace Wms.Application.DTOs.Return;

/// <summary>
/// İade paketi teslim alınınca yapılacak işlem seçeneği (dbo.WmsAfterReturnActions).
/// </summary>
public sealed record WmsAfterReturnActionOptionResponse(
    string ActionCode,
    string ActionDescription,
    int SortOrder);
