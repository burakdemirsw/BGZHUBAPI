namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Aras Kargo takip sorgu parametreleri.
/// </summary>
public sealed record ArasTrackingQuery(string? TrackingNumber = null, string? IntegrationCode = null);
