using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Order;

/// <summary>
/// Sepetin stok / fiyat kontrolünün sonucu. Notes ziyaretçiye gösterilen değişikliklerdir (tükenen ürün, düşen adet, yeni
/// fiyat); VatRates sepet satırının KDV oranı; CheckedDate sitenin okunduğu an (UTC).
/// </summary>
public sealed record StorefrontStockCheck(
    bool Changed,
    IReadOnlyList<string> Notes,
    IReadOnlyDictionary<Guid, decimal> VatRates,
    DateTime CheckedDate);
