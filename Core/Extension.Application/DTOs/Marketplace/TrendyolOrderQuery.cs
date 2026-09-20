using System;

namespace Extension.Application.DTOs.Marketplace;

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

/// <summary>
/// Trendyol tekil sipariş sorgusu (sipariş numarası bazlı).
/// </summary>
public sealed record TrendyolOrderNumberQuery(string? OrderNumber = null);

/// <summary>
/// Trendyol tekil paket sorgusu (paket numarası bazlı).
/// </summary>
public sealed record TrendyolPackageNumberQuery(string? PackageNumber = null);
