namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// DHL Kargo gönderi durumu sorgu parametreleri.
/// </summary>
/// <param name="ShipmentId">DHL gönderi (takip) numarası ya da gönderi açılırken verilen referans numarası.</param>
public sealed record DhlPackageStatusQuery(string? ShipmentId = null);
