using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.Services;
using Application.Services.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Wms.Application.DTOs.Common;
using Wms.Application.DTOs.OperationLog;
using Wms.Application.DTOs.OrderImport;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Concretes.Services.Transfers;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.OrderImport
{
    /// <summary>
    /// Şirketin aktif pazaryeri / website mağazalarını (CompanyExtensions) adaptörlerle tarar, gelen siparişleri
    /// <see cref="IWmsOrderImportService"/> ile aktarır ve kaldığı yeri WmsSyncStates'te tutar.
    /// Arka plan taraması yalnız şirketin RAFTAKİP → Ayarlar'da sipariş aktarımını açtığı mağazalara bakar (satırı olmayan mağaza
    /// kapalıdır); mağaza listesi ana veritabanından yalnızca okunur (<see cref="WmsSourceStoreReader"/>). Yöntemi Webhook ya da Manuel
    /// olan mağaza yalnız aktarım istendiyse (<c>RunRequestedDate</c>: "Şimdi aktar", webhook'ta ilk aktarım) taranır.
    /// </summary>
    public sealed class WmsOrderSyncService : IWmsOrderSyncService
    {
        private readonly WmsDbContext _context;
        private readonly IWmsOrderImportService _importService;
        private readonly IWmsSystemUserProvider _systemUserProvider;
        private readonly IReadOnlyDictionary<string, IWmsOrderSourceAdapter> _adapters;
        private readonly WmsSourceStoreReader _storeReader;
        private readonly IWmsOrderImportSettingService _settingService;
        private readonly IWmsOperationLogService _logService;
        private readonly ISubscriptionServiceGate _serviceGate;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ICompanyDatabaseDirectory _companyDatabases;
        private readonly WmsTransferWebhookGate _webhookGate;
        private readonly ILogger<WmsOrderSyncService> _logger;

        public WmsOrderSyncService(
            WmsDbContext context,
            IWmsOrderImportService importService,
            IWmsSystemUserProvider systemUserProvider,
            IEnumerable<IWmsOrderSourceAdapter> adapters,
            WmsSourceStoreReader storeReader,
            IWmsOrderImportSettingService settingService,
            IWmsOperationLogService logService,
            ISubscriptionServiceGate serviceGate,
            IServiceScopeFactory scopeFactory,
            ICompanyDatabaseDirectory companyDatabases,
            WmsTransferWebhookGate webhookGate,
            ILogger<WmsOrderSyncService> logger)
        {
            _context = context;
            _importService = importService;
            _systemUserProvider = systemUserProvider;
            _adapters = adapters.ToDictionary(a => WmsImportText.NormalizeProvider(a.ProviderCode));
            _storeReader = storeReader;
            _settingService = settingService;
            _logService = logService;
            _serviceGate = serviceGate;
            _scopeFactory = scopeFactory;
            _companyDatabases = companyDatabases;
            _webhookGate = webhookGate;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<List<WmsOrderSyncResult>> SyncCompanyAsync(WmsOrderSyncRequest request, Guid? userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            // Audit kolonları zorunlu: arka plan taramasında oturum kullanıcısı olmadığı için sistem kullanıcısı yazılır.
            var ownerId = await _systemUserProvider.ResolveAsync(userId, cancellationToken);

            if (request.StartDate.HasValue && request.EndDate.HasValue && request.StartDate > request.EndDate)
                throw WmsErrors.OrderImportInvalidRequest("StartDate, EndDate değerinden büyük olamaz.");

            var providerCode = request.ProviderCode is null ? null : WmsImportText.NormalizeProvider(request.ProviderCode);
            if (providerCode is { Length: > 0 } && !_adapters.ContainsKey(providerCode))
                throw WmsErrors.OrderImportProviderNotSupported(providerCode);

            var targets = await ResolveTargetsAsync(request.CompanyId, providerCode, cancellationToken);
            if (targets.Count == 0)
                throw WmsErrors.OrderImportExtensionNotEnabled(providerCode ?? "pazaryeri/website");

            var results = new List<WmsOrderSyncResult>();
            foreach (var target in targets)
                results.Add(await SyncTargetAsync(target, request.StartDate, request.EndDate, request.MaxOrders, ownerId, isManual: true, cancellationToken));

            return results;
        }

        /// <inheritdoc />
        public async Task<List<WmsOrderSyncResult>> SyncAllAsync(CancellationToken cancellationToken = default)
        {
            // Arka plan taraması: oturum kullanıcısı yoktur, kayıtların sahibi sistem kullanıcısıdır.
            var ownerId = await _systemUserProvider.ResolveAsync(null, cancellationToken);
            var targets = await ResolveTargetsAsync(null, null, cancellationToken);
            var stoppedCompanyIds = await _serviceGate.GetStoppedCompanyIdsAsync(null, cancellationToken);
            var results = new List<WmsOrderSyncResult>();

            // Her şirket kendi scope'unda taranır: bir scope tek veritabanına bağlanır, şirketin kayıtları kendi firma
            // veritabanına yazılır. Mağaza listesi (yukarıda) ana veritabanından okunur.
            foreach (var companyTargets in targets.Where(t => t.IsReady && !stoppedCompanyIds.Contains(t.CompanyId)).GroupBy(t => t.CompanyId))
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    // WMS'i kurulmamış (firma veritabanı olmayan) şirket taranmaz
                    if (!_companyDatabases.HasDatabase(companyTargets.Key))
                        continue;

                    using var scope = _scopeFactory.CreateScope();
                    scope.ServiceProvider.GetRequiredService<IWmsTenantScope>().Use(companyTargets.Key);
                    var companySync = (WmsOrderSyncService)scope.ServiceProvider.GetRequiredService<IWmsOrderSyncService>();
                    results.AddRange(await companySync.SyncTargetsAsync(companyTargets.ToList(), ownerId, cancellationToken));
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // Veritabanı bakımda olan ya da açılamayan şirket ötekileri durdurmaz.
                    _logger.LogError(ex, "WMS sipariş senkronu şirket için başlatılamadı. Company={CompanyId}", companyTargets.Key);
                }
            }

            return results;
        }

        /// <summary>Bir şirketin mağazalarını bu scope'un veritabanında tarar.</summary>
        private async Task<List<WmsOrderSyncResult>> SyncTargetsAsync(IReadOnlyList<SyncTarget> targets, Guid ownerId, CancellationToken cancellationToken)
        {
            var results = new List<WmsOrderSyncResult>();
            foreach (var target in targets)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    results.Add(await SyncTargetAsync(target, null, null, null, ownerId, isManual: false, cancellationToken));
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
            var ownerId = await _systemUserProvider.ResolveAsync(userId, cancellationToken);
            ArgumentNullException.ThrowIfNull(request);

            var providerCode = WmsImportText.Trim(request.ProviderCode) is { } rawProviderCode
                ? WmsImportText.NormalizeProvider(rawProviderCode)
                : throw WmsErrors.OrderImportInvalidRequest("ProviderCode zorunludur.");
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
                results.Add(await _importService.ImportAsync(request.CompanyId, prepared, ownerId, cancellationToken));
            }

            return results;
        }

        /// <inheritdoc />
        public async Task<PagedResult<WmsSyncStateResponse>> GetSyncStatesPagedAsync(PaginationRequest request, CancellationToken cancellationToken = default)
        {
            var pageNumber = WmsPagination.NormalizePageNumber(request.PageNumber);
            var pageSize = WmsPagination.NormalizePageSize(request.PageSize);

            var query = _context.Set<WmsSyncState>().AsNoTracking()
                .Where(s => s.CompanyId == request.CompanyId && s.EntityType == (byte)WmsIntegrationEntityType.Order);

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(s => s.SourceProvider.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync(cancellationToken);

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "lastsynceddate" => request.SortDescending ? query.OrderByDescending(s => s.LastSyncedDate) : query.OrderBy(s => s.LastSyncedDate),
                "lastrundate" => request.SortDescending ? query.OrderByDescending(s => s.LastRunDate) : query.OrderBy(s => s.LastRunDate),
                _ => request.SortDescending ? query.OrderByDescending(s => s.SourceProvider) : query.OrderBy(s => s.SourceProvider)
            };

            var states = await query
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            return PagedResult<WmsSyncStateResponse>.Create(
                states.Select(MapToResponse).ToList(), pageNumber, pageSize, totalCount);
        }

        /// <inheritdoc />
        public async Task SetSyncEnabledAsync(Guid companyId, Guid companyExtensionId, UpdateWmsSyncStateRequest request, Guid? userId)
        {
            ArgumentNullException.ThrowIfNull(request);

            var ownerId = await _systemUserProvider.ResolveAsync(userId, CancellationToken.None);

            var state = await _context.Set<WmsSyncState>()
                .FirstOrDefaultAsync(s => s.CompanyId == companyId && s.CompanyExtensionId == companyExtensionId && s.EntityType == (byte)WmsIntegrationEntityType.Order);

            if (state is null)
            {
                // Daha önce hiç açılmamış mağazanın satırı burada oluşur.
                var target = (await ResolveTargetsAsync(companyId, null, CancellationToken.None))
                    .FirstOrDefault(t => t.CompanyExtensionId == companyExtensionId)
                    ?? throw WmsErrors.OrderImportSyncStateNotFound;
                state = CreateState(target, ownerId);
                _context.Add(state);
            }

            state.IsEnabled = request.IsEnabled;
            state.LastUpdatedUserId = ownerId;
            state.UpdatedDate = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // WEBHOOK (sitenin sipariş bildirimi)
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<List<WmsOrderImportResult>> ImportFromWebhookAsync(WmsWebhookOrderRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            var providerCode = WmsImportText.Trim(request.ProviderCode) is { } rawProviderCode
                ? WmsImportText.NormalizeProvider(rawProviderCode)
                : throw WmsErrors.OrderImportInvalidRequest("ProviderCode zorunludur.");
            var orderKey = WmsImportText.Trim(request.OrderKey)
                ?? throw WmsErrors.OrderImportInvalidRequest("OrderKey zorunludur.");
            if (!_adapters.TryGetValue(providerCode, out var adapter))
                throw WmsErrors.OrderImportProviderNotSupported(providerCode);

            // Bildirim sıradayken ayar kapatılmış ya da şirketin işleri durdurulmuş olabilir.
            if (await _webhookGate.GetClosedReasonAsync(request.CompanyId, request.CompanyExtensionId, WmsIntegrationEntityType.Order, cancellationToken) is not null
                || await _serviceGate.IsStoppedAsync(request.CompanyId, null, cancellationToken))
                return [];

            var ownerId = await _systemUserProvider.ResolveAsync(null, cancellationToken);
            IReadOnlyList<WmsOrderImportRequest> orders;
            try
            {
                orders = await adapter.FetchByOrderNumberAsync(request.CompanyId, orderKey, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                await WriteWebhookLogAsync(request, ownerId, WmsLogSeverityCode.Error, $"Bildirimi gelen sipariş siteden okunamadı: {ex.Message}",
                    ex.ToString(), cancellationToken);
                throw;
            }

            if (orders.Count == 0)
            {
                await WriteWebhookLogAsync(request, ownerId, WmsLogSeverityCode.Warning, $"Bildirimi gelen sipariş sitede bulunamadı ({orderKey}).",
                    null, cancellationToken);
                return [];
            }

            var results = new List<WmsOrderImportResult>();
            foreach (var order in orders)
            {
                // Aktarım hatası aktarımın kendisinde işlem günlüğüne yazılır.
                var prepared = order with { CompanyExtensionId = request.CompanyExtensionId, SyncSource = (byte)WmsSyncSource.Webhook };
                results.Add(await _importService.ImportAsync(request.CompanyId, prepared, ownerId, cancellationToken));
            }

            return results;
        }

        private Task WriteWebhookLogAsync(WmsWebhookOrderRequest request, Guid ownerId, WmsLogSeverityCode severity, string message, string? detail,
            CancellationToken cancellationToken)
            => _logService.WriteAsync(new WmsOperationLogEntry(
                CompanyId: request.CompanyId,
                ModuleCode: WmsLogModules.OrderSync,
                SeverityCode: (byte)severity,
                Message: message,
                Phase: WmsLogPhases.Fetch,
                Code: WmsLogCodes.FetchFailed,
                Detail: detail,
                CompanyExtensionId: request.CompanyExtensionId,
                ExternalReference: request.OrderKey), ownerId, cancellationToken);

        // ══════════════════════════════════════════════════════════════════════════════
        // HEDEF ÇÖZÜMLEME (hangi şirket + hangi mağaza)
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task<List<SyncTarget>> ResolveTargetsAsync(Guid? companyId, string? providerCode, CancellationToken cancellationToken)
        {
            IReadOnlyCollection<string> providerCodes = providerCode is null
                ? _adapters.Keys.ToList()
                : _adapters.Keys.Where(code => code == providerCode).ToList();
            var stores = await _storeReader.GetAsync(providerCodes, companyId, cancellationToken);

            return stores.Select(s => new SyncTarget(s.CompanyId, s.CompanyExtensionId, s.ProviderCode, s.IsReady)).ToList();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // TEK MAĞAZA SENKRONU
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task<WmsOrderSyncResult> SyncTargetAsync(SyncTarget target, DateTime? startDate, DateTime? endDate, int? maxOrders, Guid userId, bool isManual, CancellationToken cancellationToken)
        {
            var adapter = _adapters[target.ProviderCode];
            var now = DateTime.UtcNow;
            var errors = new List<string>();
            var warnings = new List<string>();

            // Şirketin açmadığı mağaza için arka plan taraması satır da oluşturmaz.
            var state = isManual
                ? await GetOrCreateStateAsync(target, userId, cancellationToken)
                : await FindStateAsync(target, cancellationToken);
            if (state is null || (!state.IsEnabled && !isManual))
            {
                return new WmsOrderSyncResult(target.CompanyId, target.ProviderCode, target.CompanyExtensionId, now, now, 0, 0, 0, 0, 0, [], ["Senkron bu mağaza için kapalı."]);
            }

            // Webhook / Manuel seçili mağazaya arka plan taraması yalnız aktarım istendiyse bakar; yöntemler birbirini dışlar.
            var isRequested = state.RunRequestedDate is not null;
            if (!isManual && !isRequested && state.TransferModeCode != (byte)WmsSyncSource.Service)
            {
                return new WmsOrderSyncResult(target.CompanyId, target.ProviderCode, target.CompanyExtensionId, now, now, 0, 0, 0, 0, 0, [],
                    ["Mağazanın aktarım yöntemi arka plan servisi değil; bu turda atlandı."]);
            }

            // Pencere ve sınırlar mağaza ayarından gelir (WmsOrderImportSettings); satır yoksa appsettings.
            var settings = await _settingService.ResolveAsync(target.CompanyId, target.ProviderCode, cancellationToken);

            // Mağaza bazlı tarama sıklığı: arka plan turu erken geldiyse bu mağaza atlanır.
            if (!isManual && !isRequested && state.LastRunDate is { } lastRunDate && settings.SyncIntervalMinutes > 0
                && lastRunDate.AddMinutes(settings.SyncIntervalMinutes) > now)
            {
                return new WmsOrderSyncResult(target.CompanyId, target.ProviderCode, target.CompanyExtensionId, now, now, 0, 0, 0, 0, 0, [],
                    [$"Tarama sıklığı dolmadı ({settings.SyncIntervalMinutes} dk); bu turda atlandı."]);
            }

            // Pencere: verilen tarih > kaldığı yer (overlap ile geriye) > ilk çalıştırmada geriye dönük gün sayısı.
            var windowEnd = endDate ?? now;
            var windowStart = startDate
                ?? state.LastSyncedDate?.AddMinutes(-Math.Max(0, settings.OverlapMinutes))
                ?? now.AddDays(-Math.Max(1, settings.InitialLookbackDays));
            if (windowStart > windowEnd)
                windowStart = windowEnd.AddMinutes(-1);

            var limit = maxOrders ?? settings.MaxOrdersPerRun;
            int fetched = 0, created = 0, updated = 0, skipped = 0, failed = 0;
            var fetchFailed = false;
            var limitReached = false;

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
                        limitReached = true;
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
                await _logService.WriteAsync(new WmsOperationLogEntry(
                    CompanyId: target.CompanyId,
                    ModuleCode: WmsLogModules.OrderSync,
                    SeverityCode: (byte)WmsLogSeverityCode.Error,
                    Message: $"Sağlayıcı sorgusu başarısız: {ex.Message}",
                    Phase: WmsLogPhases.Fetch,
                    Code: WmsLogCodes.FetchFailed,
                    Detail: ex.ToString(),
                    CompanyExtensionId: target.CompanyExtensionId), userId, cancellationToken);
            }

            state = await _context.Set<WmsSyncState>().FirstAsync(s => s.Id == state.Id, cancellationToken);
            state.LastRunDate = DateTime.UtcNow;
            state.LastRunStatus = (byte)(errors.Count == 0 ? WmsSyncRunStatus.Success : WmsSyncRunStatus.Error);
            state.LastErrorMessage = errors.Count == 0 ? null : string.Join(Environment.NewLine, errors);
            if (!fetchFailed && (startDate is null || windowEnd > (state.LastSyncedDate ?? DateTime.MinValue)))
                state.LastSyncedDate = windowEnd;
            // İstenen aktarım bitti (sınıra takıldıysa kalanı sonraki turda sürer); hata verdiyse yeniden istenene kadar denenmez.
            if (!isManual && isRequested && !limitReached)
                state.RunRequestedDate = null;
            state.LastUpdatedUserId = userId;
            state.UpdatedDate = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("WMS sipariş senkronu tamamlandı. Company={CompanyId}, Provider={Provider}, Fetched={Fetched}, Created={Created}, Updated={Updated}, Skipped={Skipped}, Failed={Failed}",
                target.CompanyId, target.ProviderCode, fetched, created, updated, skipped, failed);

            return new WmsOrderSyncResult(target.CompanyId, target.ProviderCode, target.CompanyExtensionId, windowStart, windowEnd,
                fetched, created, updated, skipped, failed, errors, warnings);
        }

        private Task<WmsSyncState?> FindStateAsync(SyncTarget target, CancellationToken cancellationToken)
            => _context.Set<WmsSyncState>()
                .FirstOrDefaultAsync(s => s.CompanyExtensionId == target.CompanyExtensionId && s.EntityType == (byte)WmsIntegrationEntityType.Order, cancellationToken);

        private async Task<WmsSyncState> GetOrCreateStateAsync(SyncTarget target, Guid userId, CancellationToken cancellationToken)
        {
            if (await FindStateAsync(target, cancellationToken) is { } existing)
                return existing;

            var state = CreateState(target, userId);
            _context.Add(state);
            await _context.SaveChangesAsync(cancellationToken);
            return state;
        }

        /// <summary>Yeni satır kapalı başlar: elle yapılan tek seferlik çekim, düzenli aktarımı açmaz.</summary>
        private static WmsSyncState CreateState(SyncTarget target, Guid userId)
        {
            var now = DateTime.UtcNow;
            return new WmsSyncState
            {
                Id = Guid.NewGuid(),
                CompanyId = target.CompanyId,
                SourceProvider = target.ProviderCode,
                CompanyExtensionId = target.CompanyExtensionId,
                EntityType = (byte)WmsIntegrationEntityType.Order,
                IsEnabled = false,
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

        private sealed record SyncTarget(Guid CompanyId, Guid CompanyExtensionId, string ProviderCode, bool IsReady);
    }
}
