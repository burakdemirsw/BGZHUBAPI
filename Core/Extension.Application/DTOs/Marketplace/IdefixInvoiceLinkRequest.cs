namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Satıcının kendi sisteminde kesilen e-Arşiv / e-Fatura linkini İdefix sevkiyatına iletme isteği
/// (POST oms/{vendorId}/{shipmentId}/invoice-link).
/// </summary>
/// <param name="ShipmentId">Faturanın bağlanacağı sevkiyat numarası (sipariş listesindeki id).</param>
/// <param name="InvoiceLink">Fatura linki (http/https).</param>
public sealed record IdefixInvoiceLinkRequest(
    long? ShipmentId = null,
    string? InvoiceLink = null);
