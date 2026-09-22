using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// İdefix toplu stok ve fiyat gönderim isteği (POST pim/catalog/{vendorId}/inventory-upload).
/// </summary>
public sealed record IdefixInventoryUploadRequest(List<IdefixInventoryItem>? Items = null);
