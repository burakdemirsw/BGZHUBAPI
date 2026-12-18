using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// İkas sipariş select sorgu parametreleri.
/// </summary>
public sealed record IkasOrderQuery(
    string? OrderNumber = null,
    string? CustomerEmail = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int Page = 1,
    int Limit = 50,
    IReadOnlyList<string>? OrderPackageStatuses = null,
    IReadOnlyList<string>? OrderPaymentStatuses = null,
    IReadOnlyList<string>? OrderStatuses = null,
    string? OrderId = null,
    IReadOnlyList<string>? PaymentMethodTypes = null,
    IReadOnlyList<string>? ShippingMethods = null,
    string? Search = null);

/// <summary>
/// İkas tekil sipariş sorgusu (sipariş numarası bazlı).
/// </summary>
public sealed record IkasOrderNumberQuery(string? OrderNumber = null);
