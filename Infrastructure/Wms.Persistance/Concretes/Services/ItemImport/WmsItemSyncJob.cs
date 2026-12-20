using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services;
using Application.Services.BackgroundJobs;
using Application.Services.Tenancy;
using Extension.Application.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Wms.Application.DTOs.ItemImport;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Persistance.Concretes.Services.OrderImport;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.ItemImport
{
    /// <summary>
    /// WMS ürün senkronunun zamanlanmış işi (dbo.BackgroundJobs: WMS_ITEM_SYNC, varsayılanı kapalı). Şirketlerin açık e-ticaret
    /// sitelerinden (Ticimax, ikas, Shopify) son değişen ürün kartlarını çekip WMS kataloğuna aktarır; mağaza başına kaldığı yer
    /// WmsSyncStates'tedir (EntityType = Product). Pazaryerlerindeki kart sitedekiyle aynı üründür, katalog siteden gelir.
    /// </summary>
    /// <remarks>
    /// Bir taramada sınıra ulaşılırsa (<c>HasMore</c>) son tarih ilerletilmez, pencere yarıya bölünüp kalan yarısı sonraki
    /// taramaya bırakılır (pencerenin sonu <c>SyncCursor</c>'da durur): çok ürün değişse de tarama ilerler, ürün atlanmaz.
    /// </remarks>
    public sealed class WmsItemSyncJob : IScheduledJob
    {
        /// <summary>Ürün kartının kaynağı olan siteler (adaptör kodu).</summary>
        private static readonly string[] SiteProviders = ["ticimax", "ikas", "shopify"];

        private const int MaxErrorLength = 1000;

        private readonly WmsItemSyncOptions _defaults;
        private readonly IBackgroundJobService _backgroundJobService;
        private readonly IWmsSystemUserProvider _systemUserProvider;
        private readonly ICompanyExtensionRepository _companyExtensionRepository;
        private readonly IExtensionDefinitionRepository _extensionDefinitionRepository;
        private readonly ISubscriptionServiceGate _serviceGate;
        private readonly ICompanyDatabaseDirectory _companyDatabases;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<WmsItemSyncJob> _logger;

        public WmsItemSyncJob(
            IOptions<WmsItemSyncOptions> options,
            IBackgroundJobService backgroundJobService,
            IWmsSystemUserProvider systemUserProvider,
            ICompanyExtensionRepository companyExtensionRepository,
            IExtensionDefinitionRepository extensionDefinitionRepository,
            ISubscriptionServiceGate serviceGate,
            ICompanyDatabaseDirectory companyDatabases,
            IServiceScopeFactory scopeFactory,
            ILogger<WmsItemSyncJob> logger)
        {
            _defaults = options.Value;
            _backgroundJobService = backgroundJobService;
            _systemUserProvider = systemUserProvider;
            _companyExtensionRepository = companyExtensionRepository;
            _extensionDefinitionRepository = extensionDefinitionRepository;
            _serviceGate = serviceGate;
            _companyDatabases = companyDatabases;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        public BackgroundJobDefinition Definition => new(
            BackgroundJobCodes.WmsItemSync,
            "WMS ürün senkronu",
            "E-ticaret sitesinde (Ticimax, ikas, Shopify) değişen ürün kartlarını WMS kataloğuna aktarır (takip: WmsSyncStates).",
            _defaults.Enabled,
            Math.Max(_defaults.IntervalMinutes, 1) * 60,
            null,
            // Büyük kataloglarda ilk tarama uzun sürebilir; kilit bir saat tutulur.
            3600,
            [
                BackgroundJobSettingSeed.Int(nameof(WmsItemSyncOptions.IntervalMinutes), "Mağaza tarama aralığı (dk)", "Mağaza başına iki ürün taraması arasındaki en kısa süre.", _defaults.IntervalMinutes, 1, 1440),
                BackgroundJobSettingSeed.Int(nameof(WmsItemSyncOptions.InitialLookbackDays), "Geriye bakma (gün)", "Hiç taranmamış mağazada geriye dönük taranan gün.", _defaults.InitialLookbackDays, 1, 3650),
                BackgroundJobSettingSeed.Int(nameof(WmsItemSyncOptions.OverlapMinutes), "Örtüşme (dk)", "Son tarama tarihinden geriye tekrar bakılan süre.", _defaults.OverlapMinutes, 0, 10080),
                BackgroundJobSettingSeed.Int(nameof(WmsItemSyncOptions.MaxItemsPerRun), "Tarama başına ürün", "Bir taramada mağaza başına aktarılan en fazla ürün kartı.", _defaults.MaxItemsPerRun, 1, 5000)
            ]);

        public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
        {
            var settings = await _backgroundJobService.BindSettingsAsync(BackgroundJobCodes.WmsItemSync, CopyDefaults(_defaults), cancellationToken);
            var ownerId = await _systemUserProvider.ResolveAsync(null, cancellationToken);
            var stoppedCompanyIds = await _serviceGate.GetStoppedCompanyIdsAsync(null, cancellationToken);
            var targets = await ResolveTargetsAsync(cancellationToken);
            var total = 0;

            // Her şirket kendi scope'unda taranır: bir scope tek firma veritabanına bağlanır.
            foreach (var companyTargets in targets.Where(t => !stoppedCompanyIds.Contains(t.CompanyId)).GroupBy(t => t.CompanyId))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!_companyDatabases.HasDatabase(companyTargets.Key))
                    continue;

                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    scope.ServiceProvider.GetRequiredService<IWmsTenantScope>().Use(companyTargets.Key);
                    var context = scope.ServiceProvider.GetRequiredService<WmsDbContext>();
                    var syncService = scope.ServiceProvider.GetRequiredService<IWmsItemSyncService>();

                    // Ürün aktarımı sağlayıcı koduyla çalışır: aynı sitenin ikinci mağazası ayrıca taranmaz.
                    foreach (var target in companyTargets.GroupBy(t => t.ProviderCode).Select(g => g.First()))
                        total += await SyncTargetAsync(context, syncService, target, settings, ownerId, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // Veritabanı açılamayan şirket ötekileri durdurmaz.
                    _logger.LogError(ex, "WMS ürün senkronu şirket için başlatılamadı. Company={CompanyId}", companyTargets.Key);
                }
            }

            return total;
        }

        private async Task<int> SyncTargetAsync(WmsDbContext context, IWmsItemSyncService syncService, SyncTarget target,
            WmsItemSyncOptions settings, Guid ownerId, CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            var state = await context.Set<WmsSyncState>()
                .FirstOrDefaultAsync(s => s.CompanyExtensionId == target.CompanyExtensionId && s.EntityType == (byte)WmsIntegrationEntityType.Product, cancellationToken);
            if (state is null)
            {
                state = new WmsSyncState
                {
                    Id = Guid.NewGuid(),
                    CompanyId = target.CompanyId,
                    SourceProvider = target.ProviderCode,
                    CompanyExtensionId = target.CompanyExtensionId,
                    EntityType = (byte)WmsIntegrationEntityType.Product,
                    IsEnabled = true,
                    CreatedUserId = ownerId,
                    LastUpdatedUserId = ownerId,
                    CreatedDate = now,
                    UpdatedDate = now
                };
                context.Add(state);
            }
            else if (!state.IsEnabled || state.LastRunDate > now.AddMinutes(-Math.Max(settings.IntervalMinutes, 1)))
            {
                return 0;
            }

            var start = state.LastSyncedDate?.AddMinutes(-Math.Max(settings.OverlapMinutes, 0))
                        ?? now.AddDays(-Math.Max(settings.InitialLookbackDays, 1));
            var end = DateTime.TryParse(state.SyncCursor, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var cursor) && cursor > start && cursor < now
                ? cursor
                : now;

            var fetched = 0;
            try
            {
                var result = await syncService.ImportByDateRangeAsync(
                    new WmsImportItemsByDateRangeRequest(target.CompanyId, target.ProviderCode, start, end, WmsItemSourceDateField.Modified,
                        Math.Clamp(settings.MaxItemsPerRun, 1, 5000)),
                    ownerId, cancellationToken);
                fetched = result.FetchedCount;

                if (result.HasMore && end - start > TimeSpan.FromMinutes(1))
                {
                    // Pencere sığmadı: yarısı sonraki taramaya kalır, son tarih ilerlemez.
                    state.SyncCursor = (start + (end - start) / 2).ToString("O", CultureInfo.InvariantCulture);
                }
                else
                {
                    state.LastSyncedDate = end;
                    state.SyncCursor = null;
                }

                state.LastRunStatus = (byte)(result.FailedCount == 0 ? WmsSyncRunStatus.Success : WmsSyncRunStatus.Error);
                state.LastErrorMessage = result.FailedCount == 0
                    ? null
                    : Truncate(string.Join(Environment.NewLine, result.Items.Where(i => i.IsFailed).Select(i => i.ErrorMessage).Distinct().Take(10)));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "WMS ürün senkronu başarısız. Company={CompanyId}, Provider={Provider}", target.CompanyId, target.ProviderCode);
                state.LastRunStatus = (byte)WmsSyncRunStatus.Error;
                state.LastErrorMessage = Truncate(ex.Message);
            }

            state.LastRunDate = now;
            state.LastUpdatedUserId = ownerId;
            state.UpdatedDate = DateTime.UtcNow;
            await context.SaveChangesAsync(cancellationToken);
            return fetched;
        }

        /// <summary>Ürün kartı çekilebilen sitelerin şirketlerde açık eklentileri (ana veritabanından okunur).</summary>
        private async Task<List<SyncTarget>> ResolveTargetsAsync(CancellationToken cancellationToken)
        {
            var definitions = await _extensionDefinitionRepository
                .GetWhere(d => d.IsActive, tracking: false)
                .Select(d => new { d.Id, d.Code })
                .ToListAsync(cancellationToken);

            var definitionCodes = definitions
                .Select(d => new { d.Id, Code = WmsImportText.NormalizeProvider(d.Code) })
                .Where(d => SiteProviders.Contains(d.Code))
                .ToDictionary(d => d.Id, d => d.Code);
            if (definitionCodes.Count == 0)
                return [];

            var definitionIds = definitionCodes.Keys.ToList();
            var companyExtensions = await _companyExtensionRepository
                .GetWhere(x => x.IsEnabled && definitionIds.Contains(x.ExtensionId), tracking: false)
                .Select(x => new { x.Id, x.CompanyId, x.ExtensionId, x.Priority })
                .ToListAsync(cancellationToken);

            return companyExtensions
                .OrderBy(x => x.CompanyId).ThenBy(x => x.Priority)
                .Select(x => new SyncTarget(x.CompanyId, x.Id, definitionCodes[x.ExtensionId]))
                .ToList();
        }

        private static WmsItemSyncOptions CopyDefaults(WmsItemSyncOptions source) => new()
        {
            Enabled = source.Enabled,
            IntervalMinutes = source.IntervalMinutes,
            InitialLookbackDays = source.InitialLookbackDays,
            OverlapMinutes = source.OverlapMinutes,
            MaxItemsPerRun = source.MaxItemsPerRun
        };

        private static string? Truncate(string? message)
            => string.IsNullOrEmpty(message) ? null : message.Length <= MaxErrorLength ? message : message[..MaxErrorLength];

        private sealed record SyncTarget(Guid CompanyId, Guid CompanyExtensionId, string ProviderCode);
    }
}
