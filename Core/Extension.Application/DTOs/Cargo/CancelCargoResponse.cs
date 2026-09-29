namespace Extension.Application.DTOs.Cargo;

/// <summary>
/// Gönderi iptal sonucu (tüm firmalar için ortak).
/// Firma iptali reddederse bu model dönmez; AppErrors.CargoCancelFailed fırlatılır ve CargoShipments'taki satır açık kalır.
/// </summary>
public sealed record CancelCargoResponse(
    string ProviderCode,
    string ReferenceId,
    string? RawResponse);
