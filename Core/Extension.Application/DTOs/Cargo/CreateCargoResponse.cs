using System.Collections.Generic;

namespace Extension.Application.DTOs.Cargo;

/// <summary>
/// Kargo oluşturma sonucu (tüm firmalar için ortak).
/// Firma gönderiyi reddederse bu model dönmez; AppErrors.CargoCreateFailed fırlatılır ve CargoShipments'a satır açılmaz.
/// </summary>
public sealed record CreateCargoResponse(
    string ProviderCode,
    string OrderNumber,
    string ReferenceId,
    string? TrackingNumber,
    string? TrackingUrl,
    IReadOnlyList<string> ZplBarcodes,
    string? RawResponse);
