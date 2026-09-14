using System;

namespace Application.DTOs.Marketplace;

/// <summary>
/// Shopify sipariş select sorgu parametreleri.
/// </summary>
public sealed record ShopifyOrderQuery(
    int? OrderNumber = null,
    string? FinancialStatus = null,
    string? OrderStatus = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int Limit = 50);