namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// DHL Kargo gönderi durumu sorgu parametreleri.
/// </summary>
public sealed record DhlPackageStatusQuery(string? ShipmentId = null);
