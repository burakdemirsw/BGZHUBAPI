using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Okunan Trendyol paketlerinden sipariş tarihi (istenirse bir duruma geçtiği an) verilen aralıkta olanları toplar.
/// Trendyol'un tarih filtresi paketin son hareketine baktığından (bugün teslim edilen eski sipariş de gelir) süzme burada
/// yapılır; sipariş özeti ve sipariş listesi aynı paketlerden kurulduğu için sayıları birbirini tutar.
/// </summary>
internal sealed class TrendyolOrderScan
{
    // Türkiye'de yaz saati uygulaması yok; fark sabittir.
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    // Paket bölününce eski paket bu durumda kalır, yerine yenileri açılır; sayıma ve listeye girmez.
    private const string SplitPackageStatus = "UnPacked";
    private const string UnknownStatus = "Belirtilmemiş";

    private readonly Dictionary<string, TrendyolOrder> _packages = new(StringComparer.Ordinal);
    private readonly HashSet<string> _scannedKeys = new(StringComparer.Ordinal);
    private readonly bool _includesSplitPackages;
    private readonly IReadOnlyCollection<string> _reachedStatuses;

    /// <param name="status">Listelenen durum; bölünmüş paketler yalnız açıkça istenirse tutulur.</param>
    /// <param name="reachedStatuses">
    /// Doluysa aralık sipariş tarihine değil, paketin bu durumlardan birine geçtiği ana uygulanır; paket sonradan başka
    /// duruma geçmiş olabilir (bugün faturalanıp kargoya verilen paket, bugün faturalananlardandır).
    /// </param>
    public TrendyolOrderScan(DateTime startDate, DateTime endDate, string? status = null, IReadOnlyCollection<string>? reachedStatuses = null)
    {
        _reachedStatuses = reachedStatuses ?? [];
        StartDate = ToTurkeyTime(startDate);
        var end = ToTurkeyTime(endDate);

        // Yalnız gün verilen bitiş tarihi o günü de kapsar.
        EndDate = end.TimeOfDay == TimeSpan.Zero ? end.AddDays(1).AddSeconds(-1) : end;
        _includesSplitPackages = SplitPackageStatus.Equals(status?.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Aralığın başlangıcı (Türkiye saati).</summary>
    public DateTime StartDate { get; }

    /// <summary>Aralığın bitişi (Türkiye saati, dahil).</summary>
    public DateTime EndDate { get; }

    public bool IsValidRange => StartDate <= EndDate;

    /// <summary>Aralığın başlangıcı (UTC).</summary>
    public DateTime StartDateUtc => DateTime.SpecifyKind(StartDate - TurkeyOffset, DateTimeKind.Utc);

    public int ScannedPackageCount => _scannedKeys.Count;

    /// <summary>Aralıktaki paketler, en yeni sipariş önce.</summary>
    public IReadOnlyList<TrendyolOrder> Packages => _packages.Values
        .OrderByDescending(package => package.OrderDate)
        .ThenByDescending(package => package.ShipmentPackageId)
        .ToList();

    /// <summary>
    /// Okunan sayfanın paketlerini ekler. Okuma sürerken sayfalar kayabildiğinden aynı paket yeniden gelirse son hâli kalır.
    /// </summary>
    public void Add(IEnumerable<TrendyolOrder> packages)
    {
        foreach (var package in packages)
        {
            var key = package.ShipmentPackageId?.ToString(CultureInfo.InvariantCulture) ?? package.OrderNumber;
            if (string.IsNullOrWhiteSpace(key))
                continue;

            _scannedKeys.Add(key);

            if (IsInRange(package) && (_includesSplitPackages || !IsSplit(package)))
                _packages[key] = package;
            else
                _packages.Remove(key);
        }
    }

    public static string StatusOf(TrendyolOrder package)
    {
        if (!string.IsNullOrWhiteSpace(package.Status))
            return package.Status.Trim();

        return string.IsNullOrWhiteSpace(package.ShipmentPackageStatus) ? UnknownStatus : package.ShipmentPackageStatus.Trim();
    }

    private bool IsInRange(TrendyolOrder package)
    {
        // orderDate UTC değil, Türkiye saatinin milisaniye karşılığıdır; saat farkı eklenmeden okunur.
        if (_reachedStatuses.Count == 0)
            return IsInRange(package.OrderDate, TimeSpan.Zero);

        // Paket geçmişinin tarihleri ise UTC'dir.
        return package.PackageHistories.Any(history =>
            _reachedStatuses.Contains(history.Status ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            && IsInRange(history.CreatedDate, TurkeyOffset));
    }

    private bool IsInRange(long? unixMilliseconds, TimeSpan offset)
    {
        if (unixMilliseconds is not > 0)
            return false;

        var date = DateTimeOffset.FromUnixTimeMilliseconds(unixMilliseconds.Value).UtcDateTime + offset;

        // "23:59:59" ile biten aralık o saniyenin tamamını kapsar.
        var wholeSecond = date.AddTicks(-(date.Ticks % TimeSpan.TicksPerSecond));
        return wholeSecond >= StartDate && wholeSecond <= EndDate;
    }

    private static bool IsSplit(TrendyolOrder package)
        => StatusOf(package).Equals(SplitPackageStatus, StringComparison.OrdinalIgnoreCase);

    private static DateTime ToTurkeyTime(DateTime value)
        => value.Kind == DateTimeKind.Unspecified
            ? value
            : DateTime.SpecifyKind(value.ToUniversalTime() + TurkeyOffset, DateTimeKind.Unspecified);
}
