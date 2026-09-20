using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Ticimax sipariş select sorgu parametreleri.
/// </summary>
public sealed record TicimaxOrderQuery(
    int? OrderId = null,
    string? OrderNumber = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int Page = 1,
    int PageSize = 25);

/// <summary>
/// Ticimax tekil sipariş sorgusu (sipariş ID bazlı).
/// </summary>
public sealed record TicimaxOrderIdQuery(int OrderId = 0);

/// <summary>
/// Ticimax tekil sipariş sorgusu (sipariş numarası bazlı).
/// </summary>
public sealed record TicimaxOrderNumberQuery(string? OrderNumber = null);
