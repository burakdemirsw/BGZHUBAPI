namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// İdefix ürün havuzu listeleme parametreleri (GET pim/pool/{vendorId}/list).
/// </summary>
/// <param name="Barcode">Barkod filtresi.</param>
/// <param name="State">Ürün durumu filtresi (ör. not_matched).</param>
/// <param name="Page">1 tabanlı sayfa numarası.</param>
/// <param name="Limit">Sayfa boyutu.</param>
public sealed record IdefixProductQuery(
    string? Barcode = null,
    string? State = null,
    int Page = 1,
    int Limit = 50);
