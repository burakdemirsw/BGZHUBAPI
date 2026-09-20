using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Ideasoft sipariş select sorgu parametreleri.
/// </summary>
public sealed record IdeasoftOrderQuery(
    string? OrderNumber = null,
    string? Status = null,
    string? PaymentStatus = "success",
    DateTime? StartCreatedAt = null,
    DateTime? EndCreatedAt = null,
    int Page = 1,
    int Limit = 100);