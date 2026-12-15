namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// Müşterinin sipariş bağlantısından açtığı iade talebi. Şirket, sağlayıcı ve sipariş numarası
/// <paramref name="Token"/>'dan çözülür; <paramref name="Claim"/> içindeki <c>CompanyId</c> /
/// <c>ExtensionId</c> / <c>OrderNo</c> dikkate alınmaz, böylece bağlantı başka bir siparişe talep açtıramaz.
/// </summary>
public sealed record CreateWmsReturnClaimByLinkRequest(
    string Token,
    CreateWmsReturnClaimRequest Claim);
