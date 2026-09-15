using System;

namespace Application.DTOs.Marketplace;

/// <summary>
/// Hepsiburada sipariş select sorgu parametreleri.
/// </summary>
public sealed record HepsiburadaOrderQuery(
    string? OrderNumber = null,
    string? PackageNumber = null);
