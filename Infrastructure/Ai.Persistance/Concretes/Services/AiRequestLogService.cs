using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Ai.Application.DTOs.AiRequestLog;
using Application.DTOs.Common;
using Application.DTOs.ExchangeRate;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Domain.Exceptions;
using IAiCreditService = Application.Services.IAiCreditService;
using IExchangeRateService = Application.Services.IExchangeRateService;

namespace Ai.Persistance.Concretes.Services
{
    /// <summary>
    /// AI istek logları servisi - OpenAI ve diğer AI servislerine yapılan HTTP isteklerini yönetir.
    /// Maliyet USD olarak gelir; yerel para (LocalCurrencyCode = "TRY") karşılığı (LocalCost) log yazılırken en son TCMB
    /// USD kuruyla hesaplanır. Bütün AI istekleri buradan geçtiği için şirketin AI kredisi de burada düşülür.
    /// </summary>
    public class AiRequestLogService : IAiRequestLogService
    {
        /// <summary>
        /// Fiyatı tanımlı olmayan modelin (ya da modeli bulunamayan isteğin) 1M token fiyatı: tanımlı en pahalı modelin (Claude
        /// Fable 5.2) tarifesi. İstek bedava sayılıp krediden düşülmeden kalmasın; fiyat girilince yerine o kullanılır.
        /// </summary>
        private const decimal FallbackInputUsdPerMillion = 8m;
        private const decimal FallbackOutputUsdPerMillion = 40m;

        private readonly IAiRequestLogRepository _repository;
        private readonly IExchangeRateService _exchangeRateService;
        private readonly IAiCreditService _aiCreditService;
        private readonly ILogger<AiRequestLogService> _logger;

        public AiRequestLogService(
            IAiRequestLogRepository repository,
            IExchangeRateService exchangeRateService,
            IAiCreditService aiCreditService,
            ILogger<AiRequestLogService> logger)
        {
            _repository = repository;
            _exchangeRateService = exchangeRateService;
            _aiCreditService = aiCreditService;
            _logger = logger;
        }

        public async Task<PagedResult<AiRequestLogSummaryResponse>> GetPagedAsync(PaginationRequest request, Guid? companyId = null)
        {
            var query = _repository.GetAll(tracking: false);

            if (companyId.HasValue)
                query = query.Where(x => x.CompanyId == companyId.Value);

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(x =>
                    (x.ErrorMessage != null && x.ErrorMessage.ToLower().Contains(searchTerm)));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "issuccess" => request.SortDescending ? query.OrderByDescending(x => x.IsSuccess) : query.OrderBy(x => x.IsSuccess),
                "statuscode" => request.SortDescending ? query.OrderByDescending(x => x.StatusCode) : query.OrderBy(x => x.StatusCode),
                _ => query.OrderByDescending(x => x.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToSummaryResponse(x))
                .ToListAsync();

            return PagedResult<AiRequestLogSummaryResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<AiRequestLogResponse> GetByIdAsync(Guid id, Guid? companyId = null)
        {
            // Başka şirketin logu "bulunamadı" döner: kaydın varlığı da sızdırılmaz
            var entity = await _repository
                .GetWhere(x => x.Id == id && (!companyId.HasValue || x.CompanyId == companyId.Value), tracking: false)
                .FirstOrDefaultAsync();

            if (entity is null)
                throw AppErrors.AiRequestLogNotFound;

            return MapToResponse(entity);
        }

        public async Task<List<AiRequestLogSummaryResponse>> GetByCompanyIdAsync(Guid companyId, int limit = 100)
        {
            var items = await _repository
                .GetWhere(x => x.CompanyId == companyId, tracking: false)
                .OrderByDescending(x => x.CreatedDate)
                .Take(limit)
                .Select(x => MapToSummaryResponse(x))
                .ToListAsync();

            return items;
        }

        public async Task<List<AiRequestLogSummaryResponse>> GetByConversationIdAsync(Guid conversationId, Guid? companyId = null)
        {
            var items = await _repository
                .GetWhere(x => x.ConversationId == conversationId && (!companyId.HasValue || x.CompanyId == companyId.Value), tracking: false)
                .OrderByDescending(x => x.CreatedDate)
                .Select(x => MapToSummaryResponse(x))
                .ToListAsync();

            return items;
        }

        public async Task<List<AiRequestLogSummaryResponse>> GetFailedLogsAsync(Guid companyId, int limit = 100)
        {
            var items = await _repository
                .GetWhere(x => x.CompanyId == companyId && !x.IsSuccess, tracking: false)
                .OrderByDescending(x => x.CreatedDate)
                .Take(limit)
                .Select(x => MapToSummaryResponse(x))
                .ToListAsync();

            return items;
        }

        public async Task<AiRequestLogResponse> CreateAsync(CreateAiRequestLogRequest request)
        {
            var costUsd = request.CostUsd ?? FallbackCostUsd(request);
            var exchangeRate = costUsd.HasValue ? await TryGetLatestUsdRateAsync() : null;

            var entity = new AiRequestLog
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                UserId = request.UserId,
                ConversationId = request.ConversationId,
                AssistantId = request.AssistantId,
                Source = request.Source,
                SourceRecordId = request.SourceRecordId,
                Endpoint = request.Endpoint,
                Model = request.Model,
                RequestBody = request.RequestBody,
                ResponseBody = request.ResponseBody,
                StatusCode = request.StatusCode,
                IsSuccess = request.IsSuccess,
                ErrorMessage = request.ErrorMessage,
                InputTokens = request.InputTokens,
                OutputTokens = request.OutputTokens,
                TotalTokens = request.TotalTokens,
                CostUsd = costUsd,
                LocalCurrencyCode = exchangeRate.HasValue ? CurrencyCodes.LocalCurrencyCode : null,
                ExchangeRate = exchangeRate,
                LocalCost = ToLocal(costUsd, exchangeRate),
                DurationMs = request.DurationMs,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();
            await ChargeCreditAsync(entity);

            return MapToResponse(entity);
        }

        /// <summary>
        /// Token'ı bilinen başarılı istekte maliyet gelmediyse (model fiyatsız ya da bulunamadı) yedek tarifeyle hesaplanır ve
        /// uyarı yazılır; token'ı bilinmeyen istek (ör. hata) maliyetsiz kalır.
        /// </summary>
        private decimal? FallbackCostUsd(CreateAiRequestLogRequest request)
        {
            if (!request.IsSuccess || (request.InputTokens ?? 0) + (request.OutputTokens ?? 0) <= 0)
                return null;

            _logger.LogWarning(
                "AI isteğinin maliyeti hesaplanamadı (modelin fiyatı tanımlı değil); en pahalı tarifeyle kaydedildi. Model={Model}, Source={Source}",
                request.Model, request.Source);
            return Math.Round(
                ((request.InputTokens ?? 0) * FallbackInputUsdPerMillion + (request.OutputTokens ?? 0) * FallbackOutputUsdPerMillion) / 1_000_000m, 8);
        }

        /// <summary>
        /// Maliyeti şirketin AI kredisinden düşer; düşülemezse cevap yine verilir, hata loglanır (log kaydı durur, tutar elle
        /// düşülebilir). Yeniden denenmez: anlık bağlantı hatasını veritabanı katmanı zaten yeniden dener, elle deneme tutarı iki
        /// kez düşebilir.
        /// </summary>
        private async Task ChargeCreditAsync(AiRequestLog log)
        {
            if (log.CostUsd is not { } costUsd)
                return;

            try
            {
                await _aiCreditService.ChargeAsync(log.CompanyId, costUsd);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AI kredisi düşülemedi. LogId={LogId}, CompanyId={CompanyId}, CostUsd={CostUsd}", log.Id, log.CompanyId, costUsd);
            }
        }

        /// <summary>
        /// En son USD kuru, yerel para (LocalCurrencyCode) karşılığı (önbellekten). Kur okunamazsa log yine yazılır:
        /// yerel para karşılığını EXCHANGE_RATE_SYNC işi sonradan doldurur.
        /// </summary>
        private async Task<decimal?> TryGetLatestUsdRateAsync()
        {
            try
            {
                var rate = await _exchangeRateService.GetLatestAsync(CurrencyCodes.Usd);
                return rate?.ForexSelling;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "AI logu için USD kuru okunamadı; yerel para maliyeti sonradan doldurulacak.");
                return null;
            }
        }

        private static decimal? ToLocal(decimal? costUsd, decimal? exchangeRate) =>
            costUsd.HasValue && exchangeRate.HasValue ? Math.Round(costUsd.Value * exchangeRate.Value, 8) : null;

        /// <inheritdoc />
        public async Task<decimal> GetRecordLocalCostAsync(Guid companyId, Guid sourceRecordId, CancellationToken cancellationToken = default)
        {
            var total = await _repository
                .GetWhere(x => x.SourceRecordId == sourceRecordId && x.CompanyId == companyId && x.CostUsd != null, tracking: false)
                .GroupBy(x => 1)
                .Select(g => new
                {
                    Local = g.Sum(x => x.LocalCost ?? 0m),
                    UnconvertedUsd = g.Sum(x => x.LocalCost == null ? x.CostUsd ?? 0m : 0m)
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (total is null)
                return 0m;
            if (total.UnconvertedUsd == 0m)
                return total.Local;

            return total.Local + (ToLocal(total.UnconvertedUsd, await TryGetLatestUsdRateAsync()) ?? 0m);
        }

        public async Task<int> FillMissingLocalCostsAsync(int maxRows, int maxFetches, CancellationToken cancellationToken = default)
        {
            var logs = await _repository
                .GetWhere(x => x.CostUsd != null && x.LocalCost == null)
                .OrderByDescending(x => x.CreatedDate)
                .Take(Math.Max(1, maxRows))
                .ToListAsync(cancellationToken);

            if (logs.Count == 0)
                return 0;

            var dates = logs.Select(x => DateOnly.FromDateTime(x.CreatedDate)).Distinct().ToList();
            var rates = await _exchangeRateService.GetSellingRatesForDatesAsync(
                CurrencyCodes.Usd, dates, fetchMissing: true, maxFetches, cancellationToken);

            var filled = 0;
            foreach (var log in logs)
            {
                if (!rates.TryGetValue(DateOnly.FromDateTime(log.CreatedDate), out var rate))
                    continue;

                log.LocalCurrencyCode = CurrencyCodes.LocalCurrencyCode;
                log.ExchangeRate = rate;
                log.LocalCost = ToLocal(log.CostUsd, rate);
                filled++;
            }

            if (filled > 0)
                await _repository.SaveChangesAsync();

            return filled;
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.AiRequestLogNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static AiRequestLogResponse MapToResponse(AiRequestLog entity) =>
            new(
                entity.Id,
                entity.CompanyId,
                entity.UserId,
                entity.ConversationId,
                entity.AssistantId,
                entity.Endpoint,
                entity.Model,
                entity.RequestBody,
                entity.ResponseBody,
                entity.StatusCode,
                entity.IsSuccess,
                entity.ErrorMessage,
                entity.InputTokens,
                entity.OutputTokens,
                entity.TotalTokens,
                entity.CostUsd,
                entity.DurationMs,
                entity.CreatedDate,
                entity.UpdatedDate,
                entity.Source,
                entity.SourceRecordId,
                entity.LocalCurrencyCode,
                entity.ExchangeRate,
                entity.LocalCost);

        private static AiRequestLogSummaryResponse MapToSummaryResponse(AiRequestLog entity) =>
            new(
                entity.Id,
                entity.CompanyId,
                entity.UserId,
                entity.ConversationId,
                entity.AssistantId,
                entity.Model,
                entity.StatusCode,
                entity.IsSuccess,
                entity.ErrorMessage,
                entity.TotalTokens,
                entity.CostUsd,
                entity.DurationMs,
                entity.CreatedDate,
                entity.Source,
                entity.SourceRecordId,
                entity.LocalCurrencyCode,
                entity.LocalCost);

        // ══════════════════════════════════════════════════════════════════════════════
        // RAPOR METODLARI
        // ══════════════════════════════════════════════════════════════════════════════

        public async Task<AiUsageReportResponse> GetUsageReportAsync(AiReportFilterRequest filter)
        {
            var query = BuildFilteredQuery(filter);

            var logs = await query.ToListAsync();

            var totalRequests = logs.Count;
            var successfulRequests = logs.Count(x => x.IsSuccess);
            var failedRequests = totalRequests - successfulRequests;
            var successRate = totalRequests > 0 ? Math.Round((decimal)successfulRequests / totalRequests * 100, 2) : 0;

            var totalInputTokens = logs.Sum(x => x.InputTokens ?? 0);
            var totalOutputTokens = logs.Sum(x => x.OutputTokens ?? 0);
            var totalTokens = logs.Sum(x => x.TotalTokens ?? 0);
            var totalCostUsd = logs.Sum(x => x.CostUsd ?? 0);
            var averageDurationMs = totalRequests > 0 ? Math.Round((decimal)logs.Average(x => x.DurationMs ?? 0), 2) : 0;

            var usageByModel = logs
                .Where(x => !string.IsNullOrEmpty(x.Model))
                .GroupBy(x => x.Model!)
                .Select(g => new AiUsageByModelResponse(
                    g.Key,
                    g.Count(),
                    g.Sum(x => x.TotalTokens ?? 0),
                    g.Sum(x => x.CostUsd ?? 0),
                    g.Sum(x => x.LocalCost ?? 0)))
                .OrderByDescending(x => x.RequestCount)
                .ToList();

            var usageByDay = logs
                .GroupBy(x => DateOnly.FromDateTime(x.CreatedDate))
                .Select(g => new AiUsageByDayResponse(
                    g.Key,
                    g.Count(),
                    g.Sum(x => x.TotalTokens ?? 0),
                    g.Sum(x => x.CostUsd ?? 0),
                    g.Sum(x => x.LocalCost ?? 0)))
                .OrderBy(x => x.Date)
                .ToList();

            return new AiUsageReportResponse(
                totalRequests,
                successfulRequests,
                failedRequests,
                successRate,
                totalInputTokens,
                totalOutputTokens,
                totalTokens,
                totalCostUsd,
                averageDurationMs,
                usageByModel,
                usageByDay,
                CurrencyCodes.LocalCurrencyCode,
                logs.Sum(x => x.LocalCost ?? 0));
        }

        public async Task<AiErrorReportResponse> GetErrorReportAsync(AiReportFilterRequest filter)
        {
            var query = BuildFilteredQuery(filter).Where(x => !x.IsSuccess);

            var errorLogs = await query.ToListAsync();

            var totalErrors = errorLogs.Count;

            var errorsByStatusCode = errorLogs
                .GroupBy(x => x.StatusCode)
                .Select(g => new AiErrorByStatusCodeResponse(
                    g.Key,
                    g.Count(),
                    g.FirstOrDefault()?.ErrorMessage))
                .OrderByDescending(x => x.Count)
                .ToList();

            var recentErrors = errorLogs
                .OrderByDescending(x => x.CreatedDate)
                .Take(50)
                .Select(x => new AiErrorDetailResponse(
                    x.Id,
                    x.ConversationId,
                    x.Model,
                    x.StatusCode,
                    x.ErrorMessage,
                    x.CreatedDate))
                .ToList();

            return new AiErrorReportResponse(totalErrors, errorsByStatusCode, recentErrors);
        }

        public async Task<AiCostReportResponse> GetCostReportAsync(AiReportFilterRequest filter)
        {
            var query = BuildFilteredQuery(filter);

            var logs = await query.ToListAsync();

            var totalCostUsd = logs.Sum(x => x.CostUsd ?? 0);
            var totalRequests = logs.Count;
            var totalTokens = logs.Sum(x => x.TotalTokens ?? 0);

            var averageCostPerRequest = totalRequests > 0 ? Math.Round(totalCostUsd / totalRequests, 6) : 0;
            var averageCostPerThousandTokens = totalTokens > 0 ? Math.Round(totalCostUsd / totalTokens * 1000, 6) : 0;

            var costByModel = logs
                .Where(x => !string.IsNullOrEmpty(x.Model))
                .GroupBy(x => x.Model!)
                .Select(g =>
                {
                    var modelTokens = g.Sum(x => x.TotalTokens ?? 0);
                    var modelCost = g.Sum(x => x.CostUsd ?? 0);
                    return new AiCostByModelResponse(
                        g.Key,
                        g.Count(),
                        modelTokens,
                        modelCost,
                        modelTokens > 0 ? Math.Round(modelCost / modelTokens * 1000, 6) : 0,
                        g.Sum(x => x.LocalCost ?? 0));
                })
                .OrderByDescending(x => x.TotalCostUsd)
                .ToList();

            var costByDay = logs
                .GroupBy(x => DateOnly.FromDateTime(x.CreatedDate))
                .Select(g => new AiCostByDayResponse(
                    g.Key,
                    g.Count(),
                    g.Sum(x => x.TotalTokens ?? 0),
                    g.Sum(x => x.CostUsd ?? 0),
                    g.Sum(x => x.LocalCost ?? 0)))
                .OrderBy(x => x.Date)
                .ToList();

            return new AiCostReportResponse(
                totalCostUsd,
                averageCostPerRequest,
                averageCostPerThousandTokens,
                costByModel,
                costByDay,
                CurrencyCodes.LocalCurrencyCode,
                logs.Sum(x => x.LocalCost ?? 0));
        }

        private IQueryable<AiRequestLog> BuildFilteredQuery(AiReportFilterRequest filter)
        {
            var query = _repository.GetAll(tracking: false);

            if (filter.CompanyId.HasValue)
                query = query.Where(x => x.CompanyId == filter.CompanyId.Value);

            if (filter.StartDate.HasValue)
                query = query.Where(x => x.CreatedDate >= filter.StartDate.Value);

            if (filter.EndDate.HasValue)
                query = query.Where(x => x.CreatedDate <= filter.EndDate.Value);

            if (!string.IsNullOrWhiteSpace(filter.Model))
                query = query.Where(x => x.Model == filter.Model);

            if (!string.IsNullOrWhiteSpace(filter.Source))
                query = query.Where(x => x.Source == filter.Source);

            return query;
        }
    }
}
