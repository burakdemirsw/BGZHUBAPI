#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.CompanyReport;

namespace Application.Services;

/// <summary>
/// Uygulamanın Şirket Raporları'ndaki sayıları. Her uygulama kendi katmanında bir kaynak kaydeder; yeni uygulama ekrana
/// yalnız bununla eklenir.
/// </summary>
public interface ICompanyReportSource
{
    /// <summary>AppCodes</summary>
    string AppCode { get; }

    /// <summary>Ekrandaki sırasıyla sayılar; ilki uygulamanın ana sayısıdır (bütün uygulamalar tablosunda o gösterilir).</summary>
    IReadOnlyList<CompanyReportMetric> Metrics { get; }

    /// <summary>Dönemde kaydı olan şirketlerin toplanabilir sayıları.</summary>
    Task<IReadOnlyDictionary<Guid, CompanyReportSums>> ReadAsync(CompanyReportPeriod period, CancellationToken cancellationToken = default);

    /// <summary>Şirketlerin uygulamadaki son hareketi (UTC); hareketi hiç olmayan şirket dönmez.</summary>
    Task<IReadOnlyDictionary<Guid, DateTime>> ReadLastActivityAsync(CancellationToken cancellationToken = default);
}

/// <summary>Türkiye günlerinin UTC aralığı: <paramref name="FromUtc"/> dahil, <paramref name="ToUtc"/> hariç.</summary>
public sealed record CompanyReportPeriod(DateTime FromUtc, DateTime ToUtc);

/// <summary>
/// Bir sayının tanımı. Değer toplanabilir sayılardan hesaplanır; şirket satırı da bütün şirketlerin toplamı da aynı formülden
/// çıkar (oran ve ortalamanın toplamı böylece doğru olur).
/// </summary>
/// <param name="Goal">CompanyReportGoals; null ise önceki dönemle karşılaştırılmaz.</param>
public sealed record CompanyReportMetric(
    string Key,
    string Label,
    string Description,
    string Format,
    string? Goal,
    Func<CompanyReportSums, decimal?> Value);

/// <summary>Şirketlerin ve dönemlerin toplanabilir sayıları (adet, toplam süre, tutar); yazılmamış anahtar 0'dır.</summary>
public sealed class CompanyReportSums
{
    private readonly Dictionary<string, decimal> _values;

    public CompanyReportSums(IReadOnlyDictionary<string, decimal>? values = null)
    {
        _values = values is null ? [] : new Dictionary<string, decimal>(values);
    }

    public decimal this[string key]
    {
        get => _values.GetValueOrDefault(key);
        init => _values[key] = value;
    }

    /// <summary>Yüzde; payda 0 ise null (ekranda "—").</summary>
    public decimal? Percent(string part, string total) => Average(part, total) is { } ratio ? Math.Round(ratio * 100, 1) : null;

    /// <summary>Kayıt başına düşen değer; kayıt yoksa null.</summary>
    public decimal? Average(string sum, string count) => this[count] == 0 ? null : this[sum] / this[count];

    public void Add(CompanyReportSums other)
    {
        foreach (var (key, value) in other._values)
            _values[key] = this[key] + value;
    }
}
