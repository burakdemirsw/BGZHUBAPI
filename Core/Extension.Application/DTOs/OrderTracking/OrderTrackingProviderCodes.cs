namespace Extension.Application.DTOs.OrderTracking;

/// <summary>
/// Siparişi okunabilen sağlayıcıların <c>ExtensionDefinitions.Code</c> değerleri. Sipariş takip ekranı
/// ve sipariş bağlantısı yalnızca bu sağlayıcılarla çalışır.
/// </summary>
public static class OrderTrackingProviderCodes
{
    public const string Ticimax = "ticimax";

    /// <summary>Sipariş okuması desteklenen tüm sağlayıcılar.</summary>
    public static readonly string[] Supported = [Ticimax];
}
