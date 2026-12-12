using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Okunan Trendyol paketlerinden, sipariş tarihi verilen aralıkta olan siparişlerin özetini çıkarır. Trendyol'un tarih
/// filtresi paketin son hareketine baktığından (bugün teslim edilen eski sipariş de gelir) süzme burada yapılır.
/// </summary>
internal sealed class TrendyolOrderSummaryBuilder
{
    // Türkiye'de yaz saati uygulaması yok; fark sabittir.
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    // Paket bölününce eski paket bu durumda kalır, yerine yenileri açılır; sayıma girmez.
    private const string SplitPackageStatus = "UnPacked";
    private const string UnknownStatus = "Belirtilmemiş";

    private static readonly HashSet<string> CancelledStatuses = new(StringComparer.OrdinalIgnoreCase) { "Cancelled", "UnSupplied" };

    private static readonly Dictionary<string, string> StatusLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Awaiting"] = "Onay bekliyor",
        ["Created"] = "Yeni",
        ["Picking"] = "Hazırlanıyor",
        ["Invoiced"] = "Faturalandı",
        ["Shipped"] = "Kargoda",
        ["AtCollectionPoint"] = "Teslimat noktasında",
        ["Delivered"] = "Teslim edildi",
        ["UnDelivered"] = "Teslim edilemedi",
        ["Returned"] = "İade",
        ["Cancelled"] = "İptal",
        ["UnSupplied"] = "Tedarik edilemedi"
    };

    private readonly Dictionary<string, TrendyolOrder> _packages = new(StringComparer.Ordinal);
    private readonly DateTime _startDate;
    private readonly DateTime _endDate;

    public TrendyolOrderSummaryBuilder(DateTime startDate, DateTime endDate)
    {
        _startDate = ToTurkeyTime(startDate);
        var end = ToTurkeyTime(endDate);

        // Yalnız gün verilen bitiş tarihi o günü de kapsar.
        _endDate = end.TimeOfDay == TimeSpan.Zero ? end.AddDays(1).AddSeconds(-1) : end;
    }

    public bool IsValidRange => _startDate <= _endDate;

    /// <summary>Aralığın başlangıcı (UTC).</summary>
    public DateTime StartDateUtc => DateTime.SpecifyKind(_startDate - TurkeyOffset, DateTimeKind.Utc);

    /// <summary>
    /// Okunan sayfanın paketlerini ekler. Okuma sürerken sayfalar kayabildiğinden aynı paket yeniden gelirse bir kez sayılır.
    /// </summary>
    public void Add(IEnumerable<TrendyolOrder> packages)
    {
        foreach (var package in packages)
        {
            var key = package.ShipmentPackageId?.ToString(CultureInfo.InvariantCulture) ?? package.OrderNumber;
            if (!string.IsNullOrWhiteSpace(key))
                _packages[key] = package;
        }
    }

    public TrendyolOrderSummary Build(bool isTruncated)
    {
        var packages = _packages.Values.Where(package => IsInRange(package) && !IsSplit(package)).ToList();
        var orders = packages.GroupBy(package => package.OrderNumber ?? string.Empty).ToList();
        var cancelledOrderCount = orders.Count(order => order.All(package => CancelledStatuses.Contains(StatusOf(package))));

        return new TrendyolOrderSummary(
            _startDate,
            _endDate,
            orders.Count,
            cancelledOrderCount,
            orders.Count - cancelledOrderCount,
            packages.Count,
            packages
                .GroupBy(package => StatusLabels.GetValueOrDefault(StatusOf(package), StatusOf(package)))
                .OrderByDescending(group => group.Count())
                .ToDictionary(group => group.Key, group => group.Count()),
            _packages.Count,
            isTruncated);
    }

    private bool IsInRange(TrendyolOrder package)
    {
        if (package.OrderDate is not > 0)
            return false;

        // orderDate UTC değil, Türkiye saatinin milisaniye karşılığıdır; saat farkı eklenmeden okunur.
        var orderDate = DateTimeOffset.FromUnixTimeMilliseconds(package.OrderDate.Value).UtcDateTime;

        // "23:59:59" ile biten aralık o saniyenin tamamını kapsar.
        var wholeSecond = orderDate.AddTicks(-(orderDate.Ticks % TimeSpan.TicksPerSecond));
        return wholeSecond >= _startDate && wholeSecond <= _endDate;
    }

    private static bool IsSplit(TrendyolOrder package)
        => StatusOf(package).Equals(SplitPackageStatus, StringComparison.OrdinalIgnoreCase);

    private static string StatusOf(TrendyolOrder package)
    {
        if (!string.IsNullOrWhiteSpace(package.Status))
            return package.Status.Trim();

        return string.IsNullOrWhiteSpace(package.ShipmentPackageStatus) ? UnknownStatus : package.ShipmentPackageStatus.Trim();
    }

    private static DateTime ToTurkeyTime(DateTime value)
        => value.Kind == DateTimeKind.Unspecified
            ? value
            : DateTime.SpecifyKind(value.ToUniversalTime() + TurkeyOffset, DateTimeKind.Unspecified);
}
