#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.CompanyReport;
using Application.Repositories;
using Application.Services;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Persistance.Concretes.Services.Billing;

namespace Persistance.Concretes.Services;

/// <inheritdoc />
/// <remarks>
/// Sayılar uygulamaların kaynaklarından (<see cref="ICompanyReportSource"/>) sırayla okunur: kaynakların çoğu aynı veritabanı
/// bağlamını paylaşır, aynı anda iki sorgu çalıştıramaz.
/// </remarks>
public sealed class CompanyReportService(
    IEnumerable<ICompanyReportSource> sources,
    ICompanyRepository companyRepository,
    ISubscriptionRepository subscriptionRepository,
    IOptions<BillingOptions> billingOptions,
    ILogger<CompanyReportService> logger) : ICompanyReportService
{
    private const string TurkeyTimeZoneId = "Europe/Istanbul";
    private const string DeletedCompanyName = "Silinmiş şirket";

    /// <summary>Dönem verilmezse bugünle birlikte son bu kadar gün.</summary>
    private const int DefaultDays = 30;
    private const int MaxDays = 366;

    private static readonly IReadOnlyDictionary<string, decimal?> NoValues = new Dictionary<string, decimal?>();

    private sealed record SourceFacts(
        ICompanyReportSource Source,
        bool IsFailed,
        IReadOnlyDictionary<Guid, CompanyReportSums> Current,
        IReadOnlyDictionary<Guid, CompanyReportSums> Previous,
        IReadOnlyDictionary<Guid, DateTime> LastActivity);

    /// <inheritdoc />
    public async Task<CompanyReportResponse> GetAsync(CompanyReportRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (start, end) = ResolvePeriod(request);
        var previousEnd = start.AddDays(-1);
        var previousStart = previousEnd.AddDays(start.DayNumber - end.DayNumber);

        var facts = new List<SourceFacts>();
        foreach (var source in sources)
            facts.Add(await ReadAsync(source, ToUtc(start, end), ToUtc(previousStart, previousEnd), cancellationToken));

        var licences = await ReadLicencesAsync(cancellationToken);
        var apps = facts.Select(f => ToApp(f, licences)).ToList();
        var companyIds = apps.SelectMany(a => a.Rows).Select(r => r.CompanyId).Distinct().ToList();
        return new CompanyReportResponse(
            start, end, previousStart, previousEnd, await ReadCompaniesAsync(companyIds, licences, cancellationToken), apps);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CompanyReportCompanyOption>> GetCompaniesAsync(CancellationToken cancellationToken = default)
    {
        var companyIds = (await ReadLicencesAsync(cancellationToken)).Keys.ToHashSet();
        foreach (var source in sources)
        {
            var lastActivity = await TryReadAsync(source, () => source.ReadLastActivityAsync(cancellationToken), cancellationToken);
            companyIds.UnionWith(lastActivity?.Keys ?? []);
        }

        return await companyRepository
            .GetWhere(c => companyIds.Contains(c.Id), tracking: false)
            .OrderBy(c => c.Name)
            .ThenBy(c => c.CreatedDate)
            .Select(c => new CompanyReportCompanyOption(c.Id, c.Name, c.CreatedDate))
            .ToListAsync(cancellationToken);
    }

    /// <summary>Uygulamanın sayıları; biri okunamazsa uygulama hatalı döner, rapor öteki uygulamalarla açılır.</summary>
    private async Task<SourceFacts> ReadAsync(
        ICompanyReportSource source, CompanyReportPeriod current, CompanyReportPeriod previous, CancellationToken cancellationToken)
    {
        var facts = await TryReadAsync(
            source,
            async () => new SourceFacts(
                source,
                IsFailed: false,
                await source.ReadAsync(current, cancellationToken),
                await source.ReadAsync(previous, cancellationToken),
                await source.ReadLastActivityAsync(cancellationToken)),
            cancellationToken);
        return facts ?? new SourceFacts(
            source, IsFailed: true, new Dictionary<Guid, CompanyReportSums>(), new Dictionary<Guid, CompanyReportSums>(), new Dictionary<Guid, DateTime>());
    }

    private async Task<T?> TryReadAsync<T>(ICompanyReportSource source, Func<Task<T>> read, CancellationToken cancellationToken) where T : class
    {
        try
        {
            return await read();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Şirket Raporları: {AppCode} uygulamasının sayıları okunamadı.", source.AppCode);
            return null;
        }
    }

    private static CompanyReportAppResponse ToApp(SourceFacts facts, IReadOnlyDictionary<Guid, List<CompanyReportLicence>> licences)
    {
        var appCode = facts.Source.AppCode;
        var metrics = facts.Source.Metrics;
        var licensed = licences.Where(l => l.Value.Any(x => x.AppCodes.Contains(appCode))).Select(l => l.Key).ToHashSet();

        var rows = facts.IsFailed
            ? []
            : facts.Current.Keys.Union(facts.Previous.Keys).Union(licensed)
                .Select(companyId => new CompanyReportRow(
                    companyId,
                    facts.LastActivity.TryGetValue(companyId, out var lastActivity) ? DateTime.SpecifyKind(lastActivity, DateTimeKind.Utc) : null,
                    licensed.Contains(companyId),
                    ValuesOf(metrics, facts.Current.GetValueOrDefault(companyId) ?? new CompanyReportSums()),
                    ValuesOf(metrics, facts.Previous.GetValueOrDefault(companyId) ?? new CompanyReportSums())))
                .ToList();

        return new CompanyReportAppResponse(
            appCode,
            AppCodes.NameOf(appCode) ?? appCode,
            facts.IsFailed,
            metrics.Select(m => new CompanyReportMetricInfo(m.Key, m.Label, m.Description, m.Format, m.Goal)).ToList(),
            facts.IsFailed ? NoValues : ValuesOf(metrics, Sum(facts.Current.Values)),
            facts.IsFailed ? NoValues : ValuesOf(metrics, Sum(facts.Previous.Values)),
            rows);
    }

    private static CompanyReportSums Sum(IEnumerable<CompanyReportSums> companies)
    {
        var total = new CompanyReportSums();
        foreach (var company in companies)
            total.Add(company);
        return total;
    }

    private static Dictionary<string, decimal?> ValuesOf(IReadOnlyList<CompanyReportMetric> metrics, CompanyReportSums sums)
        => metrics.ToDictionary(m => m.Key, m => m.Value(sums) is { } value ? Math.Round(value, 2) : (decimal?)null);

    /// <summary>Şirketlerin geçerli lisansları (ek süredekiler dahil), bitişi en uzak olan önce.</summary>
    private async Task<Dictionary<Guid, List<CompanyReportLicence>>> ReadLicencesAsync(CancellationToken cancellationToken)
    {
        // Abonelik tarihleri sunucu saatiyle tutulur.
        var rows = await subscriptionRepository
            .GetAll(tracking: false)
            .WhereCurrent(DateTime.Now, billingOptions.Value.GraceDays)
            .Select(s => new
            {
                s.CompanyId,
                PlanName = s.Plan != null ? s.Plan.Name : string.Empty,
                AppCodes = s.Plan != null ? s.Plan.PlanApps.Select(a => a.AppCode).ToList() : new List<string>(),
                s.EndDate,
                s.BillingPeriod
            })
            .ToListAsync(cancellationToken);

        return rows
            .GroupBy(r => r.CompanyId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(r => r.EndDate)
                    .Select(r => new CompanyReportLicence(r.PlanName, r.AppCodes, r.EndDate, r.BillingPeriod == SubscriptionBillingPeriods.Trial))
                    .ToList());
    }

    private async Task<List<CompanyReportCompany>> ReadCompaniesAsync(
        List<Guid> companyIds, IReadOnlyDictionary<Guid, List<CompanyReportLicence>> licences, CancellationToken cancellationToken)
    {
        var companies = await companyRepository
            .GetWhere(c => companyIds.Contains(c.Id), tracking: false)
            .Select(c => new { c.Id, c.Name, c.CreatedDate, c.IsBlocked })
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        return companyIds
            .Select(id =>
            {
                var company = companies.GetValueOrDefault(id);
                return new CompanyReportCompany(
                    id,
                    company?.Name ?? DeletedCompanyName,
                    company?.CreatedDate ?? default,
                    company?.IsBlocked ?? true,
                    licences.GetValueOrDefault(id) ?? []);
            })
            .OrderBy(c => c.Name)
            .ThenBy(c => c.CreatedDate)
            .ToList();
    }

    private static (DateOnly Start, DateOnly End) ResolvePeriod(CompanyReportRequest request)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, TurkeyTimeZoneId));
        var end = request.EndDate ?? today;
        var start = request.StartDate ?? end.AddDays(1 - DefaultDays);
        if (start > end || end.DayNumber - start.DayNumber + 1 > MaxDays)
            throw AppErrors.CompanyReportRangeInvalid(MaxDays);
        return (start, end);
    }

    private static CompanyReportPeriod ToUtc(DateOnly start, DateOnly end) => new(DayStartUtc(start), DayStartUtc(end.AddDays(1)));

    private static DateTime DayStartUtc(DateOnly day)
        => TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), TimeZoneInfo.FindSystemTimeZoneById(TurkeyTimeZoneId));
}
