using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Trendyol sipariş select sorgu parametreleri.
/// </summary>
/// <param name="DateType">
/// Sohbet aracında tarihlerin neye uygulanacağı: <see cref="StatusDateType"/> ise paketin <paramref name="Status"/>
/// durumuna geçtiği an, <see cref="LastMovementDateType"/> ise son hareketi, boş ya da başka değerde sipariş tarihi.
/// </param>
public sealed record TrendyolOrderQuery(
    string? OrderNumber = null,
    string? PackageNumber = null,
    string? Status = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int Page = 0,
    int Size = 50,
    string? DateType = null)
{
    public const string OrderDateType = "orderDate";
    public const string StatusDateType = "statusDate";
    public const string LastMovementDateType = "lastMovement";

    public bool IsByStatusDate => StatusDateType.Equals(DateType?.Trim(), StringComparison.OrdinalIgnoreCase);

    public bool IsByLastMovement => LastMovementDateType.Equals(DateType?.Trim(), StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Trendyol tekil sipariş sorgusu (sipariş numarası bazlı).
/// </summary>
public sealed record TrendyolOrderNumberQuery(string? OrderNumber = null);

/// <summary>
/// Trendyol tekil paket sorgusu (paket numarası bazlı).
/// </summary>
public sealed record TrendyolPackageNumberQuery(string? PackageNumber = null);
