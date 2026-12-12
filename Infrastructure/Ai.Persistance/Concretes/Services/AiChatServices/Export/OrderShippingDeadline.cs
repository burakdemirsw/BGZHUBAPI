using System;
using System.Collections.Generic;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Export;

/// <summary>
/// Siparişin kargoya verilmesi gereken son an ve gecikmesi. Trendyol, Hepsiburada, n11 ve Boyner bildirir; süreyi
/// bildirmeyen sağlayıcıda boştur.
/// </summary>
internal static class OrderShippingDeadline
{
    internal const string DateHeader = "Kargoya Son Teslim";
    internal const string DelayHeader = "Gecikme (Gün)";

    private const string DeadlinePath = "agreedDeliveryDate";

    private static readonly string[] StatusPaths = ["shipmentPackageStatus", "status"];
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    /// <summary>Kargoya henüz verilmemiş sipariş / paket durumları.</summary>
    private static readonly HashSet<string> WaitingStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Awaiting", "Created", "Open", "Picking", "Invoiced", "Packaged", "ReadyForShipment"
    };

    internal static object? ReadDate(ExportRow row) => row.Date(DeadlinePath);

    /// <summary>
    /// Kargoya verilmemiş siparişte süresinin geçtiği gün (bir saat de gecikse 1), süresi dolmadıysa 0. Kargoya verilen ya
    /// da iptal edilen siparişte boştur.
    /// </summary>
    internal static object? ReadDelay(ExportRow row)
    {
        if (row.Text(StatusPaths) is not { } status || !WaitingStatuses.Contains(status) || row.Date(DeadlinePath) is not { } deadline)
            return null;

        var overdue = DateTime.UtcNow + TurkeyOffset - deadline;
        return overdue > TimeSpan.Zero ? (decimal)Math.Ceiling(overdue.TotalDays) : 0m;
    }
}
