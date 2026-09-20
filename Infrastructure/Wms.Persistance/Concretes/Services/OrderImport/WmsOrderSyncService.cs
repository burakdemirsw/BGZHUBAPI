using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Wms.Application.DTOs.OrderImport;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.OrderImport
{
    /// <summary>
    /// Şirketin aktif pazaryeri / website mağazalarını (CompanyExtensions) adaptörlerle tarar, gelen siparişleri
    /// <see cref="IWmsOrderImportService"/> ile aktarır ve kaldığı yeri WmsSyncStates'te tutar.
    /// Extension listesi ana sistemin repository'lerinden yalnızca okunur.
    /// </summary>
    public sealed class WmsOrderSyncService : IWmsOrderSyncService
    {
        private readonly WmsDbContext _context;
        private readonly IWmsOrderImportService _importService;
        private readonly IReadOnlyDictionary<string, IWmsOrderSourceAdapter> _adapters;
        private readonly ICompanyExtensionRepository _companyExtensionRepository;
        private readonly IExtensionDefinitionRepository _extensionDefinitionRepository;
        private readonly WmsOrderSyncOptions _options;
        private readonly ILogger<WmsOrderSyncService> _logger;

        public WmsOrderSyncService(
            WmsDbContext context,
            IWmsOrderImportService importService,
            IEnumerable<IWmsOrderSourceAdapter> adapters,
            ICompanyExtensionRepository companyExtensionRepository,
            IExtensionDefinitionRepository extensionDefinitionRepository,
            IOptions<WmsOrderSyncOptions> options,
            ILogger<WmsOrderSyncService> logger)
        {
            _context = context;
            _importService = importService;
            _adapters = adapters.ToDictionary(a => a.ProviderCode, StringComparer.OrdinalIgnoreCase);
            _companyExtensionRepository = companyExtensionRepository;
            _extensionDefinitionRepository = extensionDefinitionRepository;
            _options = options.Value;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<List<WmsOrderSyncResult>> SyncCompanyAsync(WmsOrderSyncRequest request, Guid? userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            if (request.StartDate.HasValue && request.EndDate.HasValue && request.StartDate > request.EndDate)
                throw WmsErrors.OrderImportInvalidRequest("StartDate, EndDate değerinden büyük olamaz.");

            var providerCode = WmsImportText.Trim(request.ProviderCode)?.ToLowerInvariant();
            if (providerCode is not null && !_adapters.ContainsKey(providerCode))
                throw WmsErrors.OrderImportProviderNotSupported(providerCode);

            var targets = await ResolveTargetsAsync(request.CompanyId, providerCode, cancellationToken);
            if (targets.Count == 0)
                throw WmsErrors.OrderImportExtensionNotEnabled(providerCode ?? "pazaryeri/website");

            var results = new List<WmsOrderSyncResult>();
            foreach (var target in targets)
                results.Add(await SyncTargetAsync(target, request.StartDate, request.EndDate, request.MaxOrders, userId, isManual: true, cancellationToken));

            return results;
        }

        /// <inheritdoc />
        public async Task<List<WmsOrderSyncResult>> SyncAllAsync(CancellationToken cancellationToken = default)
        {
            var targets = await ResolveTargetsAsync(null, null, cancellationToken);
            var results = new List<WmsOrderSyncResult>();

            foreach (var target in targets)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    results.Add(await SyncTargetAsync(target, null, null, null, null, isManual: false, cancellationToken));
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // Bir mağazanın hatası diğerlerini durdurmaz; durum WmsSyncStates'e yazılmıştır.
                    _logger.LogError(ex, "WMS sipariş senkronu başarısız. Company={CompanyId}, Provider={Provider}, Extension={ExtensionId}",
                        target.CompanyId, target.ProviderCode, target.CompanyExtensionId);
                }
            }

            return results;
        }

        /// <inheritdoc />
        public async Task<List<WmsOrderImportResult>> ImportByOrderNumberAsync(WmsImportOrderByNumberRequest request, Guid? userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            var providerCode = WmsImportText.Trim(request.ProviderCode)?.ToLowerInvariant()
                ?? throw WmsErrors.OrderImportInvalidRequest("ProviderCode zorunludur.");
            var orderNumber = WmsImportText.Trim(request.OrderNumber)
                ?? throw WmsErrors.OrderImportInvalidRequest("OrderNumber zorunludur.");

            if (!_adapters.TryGetValue(providerCode, out var adapter))
                throw WmsErrors.OrderImportProviderNotSupported(providerCode);

            var target = (await ResolveTargetsAsync(request.CompanyId, providerCode, cancellationToken)).FirstOrDefault()
                ?? throw WmsErrors.OrderImportExtensionNotEnabled(providerCode);

            var orders = await adapter.FetchByOrderNumberAsync(request.CompanyId, orderNumber, cancellationToken);
            if (orders.Count == 0)
                throw WmsErrors.OrderImportOrderNotFound(providerCode, orderNumber);

            var results = new List<WmsOrderImportResult>();
            foreach (var order in orders)
            {
                var prepared = order with { CompanyExtensionId = target.CompanyExtensionId, SyncSource = (byte)WmsSyncSource.Manual };
                results.Add(await _importService.ImportAsync(request.CompanyId, prepared, userId, cancellationToken));
            }

            return results;
        }

        /// <inheritdoc />
        public async Task<List<WmsSyncStateResponse>> GetSyncStatesAsync(Guid companyId)
        {
            var states = await _context.Set<WmsSyncState>().AsNoTracking()
                .Where(s => s.CompanyId == companyId && s.EntityType == (byte)WmsIntegrationEntityType.Order)
                .OrderBy(s => s.SourceProvider)
                .ToListAsync();

            return states.Select(MapToResponse).ToList();
        }

        /// <inheritdoc />
        public async Task SetSyncEnabledAsync(Guid companyId, Guid companyExtensionId, UpdateWmsSyncStateRequest request, Guid? userId)
        {
            ArgumentNullException.ThrowIfNull(request);

            var state = await _context.Set<WmsSyncState>()
                .FirstOrDefaultAsync(s => s.CompanyId == companyId && s.CompanyExtensionId == companyExtensionId && s.EntityType == (byte)WmsIntegrationEntityType.Order);

            if (state is null)
            {
                // Henüz hiç çalışmamış mağaza için satır burada açılır ki senkron kapalı başlatılabilsin.
                var target = (await ResolveTargetsAsync(companyId, null, CancellationToken.None))
                    .FirstOrDefault(t => t.CompanyExtensionId == companyExtensionId)
                    ?? throw WmsErrors.OrderImportSyncStateNotFound;
                state = CreateState(target, userId);
                _context.Add(state);
            }

            state.IsEnabled = request.IsEnabled;
            state.LastUpdatedUserId = userId;
            state.UpdatedDate = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // HEDEF ÇÖZÜMLEME (hangi şirket + hangi mağaza)
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task<List<SyncTarget>> ResolveTargetsAsync(Guid? companyId, string? providerCode, CancellationToken cancellationToken)
        {
            var supportedCodes = _adapters.Keys.ToList();

            var definitions = await _extensionDefinitionRepository
                .GetWhere(d => d.IsActive, tracking: false)
                .Select(d => new { d.Id, d.Code })
                .ToListAsync(cancellationToken);

            var definitionCodes = definitions
                .Where(d => supportedCodes.Contains(d.Code.Trim().ToLowerInvariant()))
                .Where(d => providerCode is null || string.Equals(d.Code.Trim(), providerCode, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(d => d.Id, d => d.Code.Trim().ToLowerInvariant());

            if (definitionCodes.Count == 0)
                return [];

            var definitionIds = definitionCodes.Keys.ToList();
            var query = _companyExtensionRepository.GetWhere(x => x.IsEnabled && definitionIds.Contains(x.ExtensionId), tracking: false);
            if (companyId.HasValue)
                query = query.Where(x => x.CompanyId == companyId.Value);

            var companyExtensions = await query
                .Select(x => new { x.Id, x.CompanyId, x.ExtensionId, x.Priority })
                .ToListAsync(cancellationToken);

            return companyExtensions
                .OrderBy(x => x.CompanyId).ThenBy(x => x.Priority)
                .Select(x => new SyncTarget(x.CompanyId, x.Id, definitionCodes[x.ExtensionId]))
                .ToList();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // TEK MAĞAZA SENKRONU
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task<WmsOrderSyncResult> SyncTargetAsync(SyncTarget target, DateTime? startDate, DateTime? endDate, int? maxOrders, Guid? userId, bool isManual, CancellationToken cancellationToken)
        {
            var adapter = _adapters[target.ProviderCode];
            var state = await GetOrCreateStateAsync(target, userId, cancellationToken);
            var now = DateTime.UtcNow;
            var errors = new List<string>();
            var warnings = new List<string>();

            if (!state.IsEnabled && !isManual)
            {
                return new WmsOrderSyncResult(target.CompanyId, target.ProviderCode, target.CompanyExtensionId, now, now, 0, 0, 0, 0, 0, [], ["Senkron bu mağaza için kapalı."]);
            }

            // Pencere: verilen tarih > kaldığı yer (overlap ile geriye) > ilk çalıştırmada geriye dönük gün sayısı.
            var windowEnd = endDate ?? now;
            var windowStart = startDate
                ?? state.LastSyncedDate?.AddMinutes(-Math.Max(0, _options.OverlapMinutes))
                ?? now.AddDays(-Math.Max(1, _options.InitialLookbackDays));
            if (windowStart > windowEnd)
                windowStart = windowEnd.AddMinutes(-1);

            var limit = maxOrders ?? _options.MaxOrdersPerRun;
            int fetched = 0, created = 0, updated = 0, skipped = 0, failed = 0;
            var fetchFailed = false;

            try
            {
                for (var chunkStart = windowStart; chunkStart < windowEnd; chunkStart = chunkStart.Add(adapter.MaxWindow))
                {
                    var chunkEnd = chunkStart.Add(adapter.MaxWindow);
                    if (chunkEnd > windowEnd)
                        chunkEnd = windowEnd;

                    var cursor = WmsOrderSourceCursor.Start;
                    WmsOrderSourcePage page;
                    do
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        page = await adapter.FetchAsync(target.CompanyId, chunkStart, chunkEnd, cursor, cancellationToken);
                        cursor = page.Next;

                        foreach (var order in page.Orders)
                        {
                            fetched++;
                            var prepared = order with { CompanyExtensionId = target.CompanyExtensionId, SyncSource = (byte)WmsSyncSource.Service };
                            try
                            {
                                var result = await _importService.ImportAsync(target.CompanyId, prepared, userId, cancellationToken);
                                if (result.IsSkipped) skipped++;
                                else if (result.IsCreated) created++;
                                else updated++;

                                foreach (var warning in result.Warnings.Where(w => !warnings.Contains(w)).Take(50))
                                    warnings.Add(warning);
                            }
                            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                            {
                                throw;
                            }
                            catch (Exception ex)
                            {
                                failed++;
                                if (errors.Count < 50)
                                    errors.Add($"{order.SourceOrderKey}: {ex.Message}");
                            }

                            // Sınıra yalnızca gerçekten yazılan siparişler sayılır; hash ile atlananlar sayılmaz ki
                            // aynı pencere tekrar tarandığında ilerleme durmasın.
                            if (limit > 0 && created + updated + failed >= limit)
                                break;
                        }
                    }
                    while (page.HasMore && (limit <= 0 || created + updated + failed < limit));

                    if (limit > 0 && created + updated + failed >= limit)
                    {
                        // Yarım kalan parça bir sonraki taramada baştan alınır (aktarım idempotent olduğu için güvenli).
                        warnings.Add($"Mağaza başına sipariş sınırına ({limit}) ulaşıldı; kalanlar bir sonraki taramada çekilir.");
                        windowEnd = chunkStart;
                        break;
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Sağlayıcı çağrısı patladıysa pencere ilerletilmez; sonraki tarama aynı yerden dener.
                fetchFailed = true;
                errors.Add($"Sağlayıcı sorgusu başarısız: {ex.Message}");
                _logger.LogError(ex, "WMS sipariş çekme hatası. Company={CompanyId}, Provider={Provider}", target.CompanyId, target.ProviderCode);
            }

            state = await _context.Set<WmsSyncState>().FirstAsync(s => s.Id == state.Id, cancellationToken);
            state.LastRunDate = DateTime.UtcNow;
            state.LastRunStatus = (byte)(errors.Count == 0 ? WmsSyncRunStatus.Success : WmsSyncRunStatus.Error);
            state.LastErrorMessage = errors.Count == 0 ? null : string.Join(Environment.NewLine, errors);
            if (!fetchFailed && (startDate is null || windowEnd > (state.LastSyncedDate ?? DateTime.MinValue)))
                state.LastSyncedDate = windowEnd;
            state.LastUpdatedUserId = userId;
            state.UpdatedDate = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("WMS sipariş senkronu tamamlandı. Company={CompanyId}, Provider={Provider}, Fetched={Fetched}, Created={Created}, Updated={Updated}, Skipped={Skipped}, Failed={Failed}",
                target.CompanyId, target.ProviderCode, fetched, created, updated, skipped, failed);

            return new WmsOrderSyncResult(target.CompanyId, target.ProviderCode, target.CompanyExtensionId, windowStart, windowEnd,
                fetched, created, updated, skipped, failed, errors, warnings);
        }

        private async Task<WmsSyncState> GetOrCreateStateAsync(SyncTarget target, Guid? userId, CancellationToken cancellationToken)
        {
            var state = await _context.Set<WmsSyncState>()
                .FirstOrDefaultAsync(s => s.CompanyExtensionId == target.CompanyExtensionId && s.EntityType == (byte)WmsIntegrationEntityType.Order, cancellationToken);
            if (state is not null)
                return state;

            state = CreateState(target, userId);
            _context.Add(state);
            await _context.SaveChangesAsync(cancellationToken);
            return state;
        }

        private static WmsSyncState CreateState(SyncTarget target, Guid? userId)
        {
            var now = DateTime.UtcNow;
            return new WmsSyncState
            {
                Id = Guid.NewGuid(),
                CompanyId = target.CompanyId,
                SourceProvider = target.ProviderCode,
                CompanyExtensionId = target.CompanyExtensionId,
                EntityType = (byte)WmsIntegrationEntityType.Order,
                IsEnabled = true,
                CreatedUserId = userId,
                LastUpdatedUserId = userId,
                CreatedDate = now,
                UpdatedDate = now
            };
        }

        private static WmsSyncStateResponse MapToResponse(WmsSyncState state) => new(
            state.Id,
            state.CompanyId,
            state.SourceProvider,
            state.CompanyExtensionId,
            state.EntityType,
            state.LastSyncedDate,
            state.SyncCursor,
            state.LastRunDate,
            state.LastRunStatus,
            state.LastErrorMessage,
            state.IsEnabled);

        private sealed record SyncTarget(Guid CompanyId, Guid CompanyExtensionId, string ProviderCode);
    }
}
