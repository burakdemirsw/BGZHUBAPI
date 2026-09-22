using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Modanisa toplu fiyat güncelleme isteği (POST /updateProductPrice).
/// </summary>
public sealed record ModanisaUpdatePriceRequest(List<ModanisaPriceUpdateItem>? Items = null);
