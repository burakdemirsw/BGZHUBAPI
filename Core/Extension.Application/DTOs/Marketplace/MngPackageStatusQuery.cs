namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// MNG Kargo gönderi durumu sorgu parametreleri.
/// </summary>
public sealed record MngPackageStatusQuery(string? ShipmentId = null);
