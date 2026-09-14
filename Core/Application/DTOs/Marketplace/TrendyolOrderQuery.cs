using System;

namespace Application.DTOs.Marketplace;

/// <summary>
/// Trendyol sipariş select sorgu parametreleri.
/// </summary>
public sealed record TrendyolOrderQuery(
    string? OrderNumber = null,
    string? PackageNumber = null,
    string? Status = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int Page = 0,
    int Size = 50);
