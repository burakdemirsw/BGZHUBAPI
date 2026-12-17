using System;
using System.Collections.Generic;
using System.Linq;
using Storefront.Application.DTOs.Order;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.OrderStatus;

/// <summary>
/// Mağazanın iptaline izin verdiği sipariş durumları (StorefrontWidgets.OrderCancelStatusCodes: virgülle ayrılmış durum kodları,
/// null ise platformun önerdikleri).
/// </summary>
internal static class StorefrontCancelStatusRules
{
    private const char Separator = ',';

    /// <summary>İptalde geçerli durumlar; platformda artık olmayan kod atlanır, hiçbiri kalmazsa önerilenler geçerlidir.</summary>
    public static IReadOnlySet<string> Resolve(string? storedCodes, IReadOnlyList<StorefrontCancelStatus> statuses)
    {
        var selected = (Split(storedCodes) ?? []).Where(code => statuses.Any(s => s.Code == code)).ToHashSet(StringComparer.Ordinal);
        return selected.Count > 0
            ? selected
            : statuses.Where(s => s.IsRecommended).Select(s => s.Code).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Panelden gelen seçimin saklanan hâli, platformun sırasıyla; seçim boşsa null.</summary>
    public static string? Normalize(IReadOnlyCollection<string> codes, IReadOnlyList<StorefrontCancelStatus> statuses)
    {
        var selected = codes.Select(code => code?.Trim() ?? string.Empty).ToHashSet(StringComparer.Ordinal);
        if (selected.Any(code => statuses.All(s => s.Code != code)))
            throw StorefrontErrors.OrderCancelStatusInvalid;

        return selected.Count == 0 ? null : string.Join(Separator, statuses.Select(s => s.Code).Where(selected.Contains));
    }

    /// <summary>Saklanan seçim; mağaza seçmediyse null.</summary>
    public static IReadOnlyList<string>? Split(string? storedCodes)
        => string.IsNullOrWhiteSpace(storedCodes)
            ? null
            : storedCodes.Split(Separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
