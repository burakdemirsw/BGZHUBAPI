using System;
using System.Collections.Generic;
using System.Linq;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Sipariş tarihi verilen aralıkta olan Trendyol paketlerinin (<see cref="TrendyolOrderScan"/>) sipariş özetini çıkarır.
/// </summary>
internal static class TrendyolOrderSummaryBuilder
{
    /// <summary>İptal sayılan durumlar: iptal edilen ve satıcının tedarik edemediği paketler.</summary>
    public static readonly IReadOnlyList<string> CancelledStatuses = ["Cancelled", "UnSupplied"];

    public static TrendyolOrderSummary Build(TrendyolOrderScan scan, bool isTruncated)
    {
        var packages = scan.Packages;
        var orders = packages.GroupBy(package => package.OrderNumber ?? string.Empty).ToList();
        var cancelledOrderCount = orders.Count(order => order.All(IsCancelled));

        return new TrendyolOrderSummary(
            scan.StartDate,
            scan.EndDate,
            orders.Count,
            cancelledOrderCount,
            orders.Count(order => order.Any(IsCancelled)) - cancelledOrderCount,
            orders.Count - cancelledOrderCount,
            packages.Count,
            packages
                .GroupBy(package => MarketplaceStatusLabels.Resolve(TrendyolOrderScan.StatusOf(package)))
                .OrderByDescending(group => group.Count())
                .ToDictionary(group => group.Key, group => group.Count()),
            scan.ScannedPackageCount,
            isTruncated);
    }

    private static bool IsCancelled(TrendyolOrder package)
        => CancelledStatuses.Contains(TrendyolOrderScan.StatusOf(package), StringComparer.OrdinalIgnoreCase);
}
