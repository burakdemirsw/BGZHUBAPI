using System;

namespace Application.DTOs.Marketplace;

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
