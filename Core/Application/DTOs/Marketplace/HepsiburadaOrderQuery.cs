using System;

namespace Application.DTOs.Marketplace;

/// <summary>
/// Hepsiburada sipariş select sorgu parametreleri.
/// </summary>
public sealed record HepsiburadaOrderQuery(
    string? OrderNumber = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int Offset = 0,
    int Limit = 50);
