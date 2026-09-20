using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Beymen sipariş select sorgu parametreleri.
/// </summary>
public sealed record BeymenOrderQuery(
    string? OrderNumber = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    string? ShipmentStatus = null,
    int Page = 0,
    int Size = 100);
