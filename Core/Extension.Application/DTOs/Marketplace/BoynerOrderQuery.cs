using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Boyner sipariş select sorgu parametreleri.
/// </summary>
public sealed record BoynerOrderQuery(
    string? OrderNumber = null,
    string? Status = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int Page = 0,
    int Size = 50);
