namespace Extension.Application.DTOs.Cargo;

/// <summary>
/// İade gönderisi oluşturma sonucu. Firma gönderiyi reddederse bu model dönmez;
/// AppErrors.CargoCreateFailed fırlatılır ve CargoShipments'a satır açılmaz.
/// </summary>
public sealed record CreateReturnCargoResponse(
    string ProviderCode,
    string OrderNumber,
    string ReferenceId,

    /// <summary>DHL fatura (gönderi) numarası.</summary>
    string? OrderInvoiceId,

    /// <summary>DHL fatura detay numarası.</summary>
    string? OrderInvoiceDetailId,

    /// <summary>Gönderinin açıldığı şube kodu.</summary>
    string? ShipperBranchCode,

    /// <summary>Müşteriye gönderilecek iade etiketi adresi (DHL returnOrderLabelURL).</summary>
    string? ReturnLabelUrl,

    string? RawResponse);
