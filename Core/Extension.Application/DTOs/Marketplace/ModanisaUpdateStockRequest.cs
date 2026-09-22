using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Modanisa toplu stok güncelleme isteği (POST /updateProductStock).
/// </summary>
public sealed record ModanisaUpdateStockRequest(List<ModanisaStockUpdateItem>? Items = null);
