namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// İade talebinin açık (iptal edilmemiş) kargo gönderisi: hangi firmada, firmaya hangi referans
/// numarasıyla açıldığı. Sipariş takip ekranı gönderi hareketlerini bu referansla firmadan sorgular.
/// </summary>
/// <param name="ClaimNumber">İade talebinin numarası.</param>
/// <param name="CargoExtensionCode">Kargo firmasının <c>ExtensionDefinitions.Code</c> değeri (dhlcargo ...).</param>
/// <param name="CargoCompanyName">Kargo firmasının adı.</param>
/// <param name="ReferenceNumber">Firmaya giden referans numarası (dbo.WmsReturnClaimCargos.ReferenceNumber).</param>
public sealed record WmsReturnClaimCargoReferenceResponse(
    string ClaimNumber,
    string? CargoExtensionCode,
    string? CargoCompanyName,
    string ReferenceNumber);
