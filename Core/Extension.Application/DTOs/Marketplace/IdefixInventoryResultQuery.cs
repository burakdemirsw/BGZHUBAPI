namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// İdefix stok ve fiyat gönderiminin sonucunu sorgulama parametresi (GET pim/catalog/{vendorId}/inventory-result/{batchRequestId}).
/// </summary>
/// <param name="BatchRequestId">Stok ve fiyat gönderiminin yanıtında dönen batchRequestId.</param>
public sealed record IdefixInventoryResultQuery(string? BatchRequestId = null);
