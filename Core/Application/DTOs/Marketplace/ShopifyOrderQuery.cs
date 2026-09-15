using System;

namespace Application.DTOs.Marketplace;

/// <summary>
/// Shopify sipariş select sorgu parametreleri.
/// </summary>
public sealed record ShopifyOrderQuery(
    string? OrderId = null,
    int Limit = 1);
