namespace Wms.Application.DTOs.Return;

/// <summary>
/// İade talebinin onay/ret isteği. Not müşteriye gönderilen SMS'te ve belgede (<c>Note</c>) saklanır.
/// </summary>
public sealed record WmsReturnClaimDecisionRequest(string? Note = null);
