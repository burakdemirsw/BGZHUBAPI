namespace Extension.Application.DTOs.Cargo;

/// <summary>
/// Kargo hareketleri sorulacak gönderi (<c>IOrderCargoTrackingService</c>): siteden okunan siparişin numarası, kargo takip
/// numarası ve sitedeki kargo firmasının kodu.
/// </summary>
/// <param name="OrderNumber">Sipariş numarası; yalnız loglarda kullanılır.</param>
/// <param name="TrackingNumber">Kargo takip numarası; boşsa hareket sorulmaz.</param>
/// <param name="SiteCargoCode">Sitedeki kargo firmasının kodu; Kargo Eşleme ile uygulama kargosuna çevrilir, boşsa hareket
/// sorulmaz.</param>
public sealed record OrderCargoShipment(string OrderNumber, string? TrackingNumber, string? SiteCargoCode);
