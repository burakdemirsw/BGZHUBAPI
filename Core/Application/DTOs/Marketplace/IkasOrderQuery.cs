using System;

namespace Application.DTOs.Marketplace;

/// <summary>
/// İkas sipariş select sorgu parametreleri.
/// </summary>
public sealed record IkasOrderQuery(
    string? OrderNumber = null,
    string? CustomerEmail = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int Page = 1,
    int Limit = 50);
