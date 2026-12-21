using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiRequestLog;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Application.DTOs.ExchangeRate;
using Application.DTOs.RoleUser;
using Application.Repositories;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Persistance.Concretes.Services.Billing;
using AiCreditSetting = Domain.Entities.AiCreditSetting;

namespace Ai.Persistance.Concretes.Services
{
    /// <inheritdoc />
    public class AiAppUsageReportService(
        IAiRequestLogRepository logRepository,
        ICompanyRepository companyRepository,
        ICompanyAccessService companyAccess,
        IRoleUserService roleUserService,
        IAiCreditSettingsService creditSettingsService) : IAiAppUsageReportService
    {
        private const int DefaultPeriodDays = 30;
        private const int MaxPeriodDays = 366;

        /// <summary>Tek kaydın maliyetinde listelenen en fazla istek; toplamlar hepsini kapsar.</summary>
        private const int MaxRecordRequests = 100;

        /// <summary>Veritabanından gelen toplam: şirket + kaynak + gün. Logların gövdeleri okunmaz.</summary>
        private sealed record UsageRow(
            Guid CompanyId,
            string? Source,
            DateTime Day,
            int RequestCount,
            int FailedCount,
            long InputTokens,
            long OutputTokens,
            long TotalTokens,
            decimal CostUsd,
            decimal LocalCost)
        {
            public string AppCode { get; } = AiRequestSources.AppCodeOf(Source);
        }

        /// <inheritdoc />
        public async Task<AiAppUsageReportResponse> GetReportAsync(Guid userId, AiAppUsageReportRequest request, CancellationToken cancellationToken = default)
        {
            var isSystemAdmin = await roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);
            // Sistem Yöneticisi için istenen şirket (boşsa hepsi), diğerleri için her zaman kendi şirketi.
            var companyId = await companyAccess.ResolveCompanyScopeAsync(userId, request.CompanyId, cancellationToken);
            var (startDate, endDate) = ResolvePeriod(request);

            // Şirket dökümü seçimden bağımsızdır: Sistem Yöneticisi'nde bütün şirketler okunur, seçim bellekte uygulanır.
            var rows = await ReadRowsAsync(isSystemAdmin ? null : companyId, startDate, endDate, cancellationToken);
            var selected = companyId is { } id ? rows.Where(r => r.CompanyId == id).ToList() : rows;
            // Krediden isteğin dolar maliyeti düşülür (AiRequestLogService); harcanan kredi aynı orandan çıkar
            var credit = await creditSettingsService.GetAsync(cancellationToken);

            return new AiAppUsageReportResponse(
                startDate,
                endDate,
                isSystemAdmin,
                isSystemAdmin ? companyId : null,
                CurrencyCodes.LocalCurrencyCode,
                Sum(selected, isSystemAdmin, credit),
                ToApps(selected, isSystemAdmin, credit),
                ToDays(selected, credit),
                isSystemAdmin ? await ToCompaniesAsync(rows, credit, cancellationToken) : []);
        }

        /// <inheritdoc />
        public async Task<AiRecordUsageResponse> GetRecordUsageAsync(AiRecordUsageRequest request, CancellationToken cancellationToken = default)
        {
            // AI Sohbet'in logları konuşmaya, diğer uygulamalarınki kaynağın kaydına (soru, sohbet oturumu) bağlıdır.
            var logs = request.AppCode == KnowledgeBaseApps.AiChat
                ? logRepository.GetWhere(x => x.ConversationId == request.RecordId, tracking: false)
                : logRepository.GetWhere(x => x.SourceRecordId == request.RecordId, tracking: false);

            var rows = await logs
                .OrderByDescending(x => x.CreatedDate)
                .Select(x => new { x.CreatedDate, x.Source, x.Model, x.IsSuccess, x.DurationMs, x.TotalTokens, x.CostUsd, x.LocalCost })
                .ToListAsync(cancellationToken);

            var priced = rows.Where(r => r.CostUsd is not null).ToList();
            var costUsd = priced.Count > 0 ? priced.Sum(r => r.CostUsd) : null;
            // Krediden isteğin dolar maliyeti düşülür (AiRequestLogService); kredisi oranla aynı hesaptan çıkar
            var creditSetting = await creditSettingsService.GetAsync(cancellationToken);
            decimal? CreditsOf(decimal? usd) => usd is { } value ? AiCreditCalculator.SpentCredits(value, creditSetting) : null;

            return new AiRecordUsageResponse(
                CurrencyCodes.LocalCurrencyCode,
                rows.Count,
                rows.Count(r => r.IsSuccess && r.CostUsd is null),
                rows.Sum(r => (long)(r.TotalTokens ?? 0)),
                costUsd,
                priced.Count > 0 && priced.All(r => r.LocalCost is not null) ? priced.Sum(r => r.LocalCost) : null,
                rows.Take(MaxRecordRequests)
                    .Select(r => new AiRecordUsageItemResponse(
                        // Log tarihleri sunucu saatiyle yazılır; saat dilimi eklenince tarayıcı doğru okur.
                        DateTime.SpecifyKind(r.CreatedDate, DateTimeKind.Local),
                        r.Source, r.Model, r.IsSuccess, r.DurationMs, r.TotalTokens, r.CostUsd, r.LocalCost, CreditsOf(r.CostUsd)))
                    .ToList(),
                CreditsOf(costUsd));
        }

        private static (DateOnly Start, DateOnly End) ResolvePeriod(AiAppUsageReportRequest request)
        {
            var today = DateOnly.FromDateTime(DateTime.Now);
            var end = request.EndDate ?? today;
            var start = request.StartDate ?? end.AddDays(1 - DefaultPeriodDays);
            if (start > end)
                (start, end) = (end, start);
            var earliest = end.AddDays(1 - MaxPeriodDays);
            return (start < earliest ? earliest : start, end);
        }

        private async Task<List<UsageRow>> ReadRowsAsync(Guid? companyId, DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
        {
            // Log tarihleri sunucu saatiyle yazılır (AiRequestLogService.CreateAsync).
            var from = startDate.ToDateTime(TimeOnly.MinValue);
            var to = endDate.AddDays(1).ToDateTime(TimeOnly.MinValue);

            var groups = await logRepository
                .GetWhere(x => x.CreatedDate >= from && x.CreatedDate < to && (companyId == null || x.CompanyId == companyId), tracking: false)
                .GroupBy(x => new { x.CompanyId, x.Source, Day = x.CreatedDate.Date })
                .Select(g => new
                {
                    g.Key.CompanyId,
                    g.Key.Source,
                    g.Key.Day,
                    RequestCount = g.Count(),
                    FailedCount = g.Sum(x => x.IsSuccess ? 0 : 1),
                    InputTokens = g.Sum(x => (long?)x.InputTokens) ?? 0,
                    OutputTokens = g.Sum(x => (long?)x.OutputTokens) ?? 0,
                    TotalTokens = g.Sum(x => (long?)x.TotalTokens) ?? 0,
                    CostUsd = g.Sum(x => x.CostUsd) ?? 0,
                    LocalCost = g.Sum(x => x.LocalCost) ?? 0,
                })
                .ToListAsync(cancellationToken);

            return groups
                .Select(g => new UsageRow(
                    g.CompanyId, g.Source, g.Day, g.RequestCount, g.FailedCount, g.InputTokens, g.OutputTokens, g.TotalTokens, g.CostUsd, g.LocalCost))
                .ToList();
        }

        /// <summary>Harcanan kredi: dolar maliyeti önce toplanır, sonra krediye çevrilir (satır satır yuvarlama birikmesin).</summary>
        private static decimal CreditsOf(IEnumerable<UsageRow> rows, AiCreditSetting credit) =>
            AiCreditCalculator.SpentCredits(rows.Sum(r => r.CostUsd), credit);

        private static AiAppUsageTotals Sum(IReadOnlyCollection<UsageRow> rows, bool includeCost, AiCreditSetting credit) => new(
            rows.Sum(r => r.RequestCount),
            rows.Sum(r => r.FailedCount),
            rows.Sum(r => r.InputTokens),
            rows.Sum(r => r.OutputTokens),
            rows.Sum(r => r.TotalTokens),
            includeCost ? rows.Sum(r => r.CostUsd) : null,
            includeCost ? rows.Sum(r => r.LocalCost) : null,
            CreditsOf(rows, credit));

        private static List<AiAppUsageAppResponse> ToApps(IReadOnlyCollection<UsageRow> rows, bool includeCost, AiCreditSetting credit) => rows
            .GroupBy(r => r.AppCode)
            .Select(app => new AiAppUsageAppResponse(
                app.Key,
                Sum(app.ToList(), includeCost, credit),
                app.GroupBy(r => r.Source ?? string.Empty)
                    .Select(source => new AiAppUsageSourceResponse(source.Key, Sum(source.ToList(), includeCost, credit)))
                    .OrderByDescending(s => s.Totals.TotalTokens)
                    .ToList()))
            .OrderByDescending(a => a.Totals.TotalTokens)
            .ToList();

        private static List<AiAppUsageDayResponse> ToDays(IReadOnlyCollection<UsageRow> rows, AiCreditSetting credit) => rows
            .GroupBy(r => r.Day)
            .OrderBy(day => day.Key)
            .Select(day => new AiAppUsageDayResponse(DateOnly.FromDateTime(day.Key), ToAppCounts(day, credit)))
            .ToList();

        private async Task<List<AiAppUsageCompanyResponse>> ToCompaniesAsync(
            IReadOnlyCollection<UsageRow> rows, AiCreditSetting credit, CancellationToken cancellationToken)
        {
            var companyIds = rows.Select(r => r.CompanyId).Distinct().ToList();
            if (companyIds.Count == 0)
                return [];

            var names = await companyRepository
                .GetWhere(c => companyIds.Contains(c.Id), tracking: false)
                .Select(c => new { c.Id, c.Name })
                .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

            return rows
                .GroupBy(r => r.CompanyId)
                .Select(company => new AiAppUsageCompanyResponse(
                    company.Key,
                    names.GetValueOrDefault(company.Key, "Silinmiş şirket"),
                    Sum(company.ToList(), includeCost: true, credit),
                    DateOnly.FromDateTime(company.Max(r => r.Day)),
                    ToAppCounts(company, credit)))
                .OrderByDescending(c => c.Totals.TotalTokens)
                .ToList();
        }

        private static List<AiAppUsageDayAppResponse> ToAppCounts(IEnumerable<UsageRow> rows, AiCreditSetting credit) => rows
            .GroupBy(r => r.AppCode)
            .Select(app => new AiAppUsageDayAppResponse(app.Key, app.Sum(r => r.RequestCount), app.Sum(r => r.TotalTokens), CreditsOf(app, credit)))
            .OrderByDescending(a => a.TotalTokens)
            .ToList();
    }
}
