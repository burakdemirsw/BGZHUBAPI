namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Yurtiçi Kargo takip sorgu parametreleri.
/// </summary>
public sealed record YurticiTrackingQuery(string? CargoBarcode = null);
