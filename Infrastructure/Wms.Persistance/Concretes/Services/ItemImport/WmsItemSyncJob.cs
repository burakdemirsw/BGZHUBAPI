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
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Wms.Application.DTOs.ItemImport;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Persistance.Concretes.Services.Transfers;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.ItemImport
{
    /// <summary>
    /// WMS ürün senkronunun zamanlanmış işi (dbo.BackgroundJobs: WMS_ITEM_SYNC). Şirketin RAFTAKİP → Ayarlar'da ürün aktarımını
    /// açtığı e-ticaret sitelerinden (Ticimax, ikas, Shopify) ürün kartlarını WMS kataloğuna aktarır; açık / kapalı ve kaldığı yer
    /// mağaza başına WmsSyncStates'tedir (EntityType = Product, satırı olmayan mağaza kapalıdır). Pazaryerlerindeki kart sitedekiyle
    /// aynı üründür, katalog siteden gelir.
    /// </summary>
    /// <remarks>
    /// <para>Açılan mağazanın önce bütün kartları parça parça okunur (<see cref="WmsItemCatalogCursor"/>; her parçadan sonra yeri
    /// yazılır, yarıda kalırsa kaldığı sayfadan sürer), bitince yalnız yeni ve değişen kartlara bakılır.</para>
    /// <para>Değişen kartlar bir taramaya sığmazsa (<c>HasMore</c>) son tarih ilerletilmez, pencere yarıya bölünüp kalan yarısı
    /// sonraki taramaya bırakılır (pencerenin sonu <c>SyncCursor</c>'da durur): tarama ilerler, ürün atlanmaz.</para>
    /// <para>Durum satırı izlenen nesneyle değil doğrudan yazılır: kart aktarımı bağlamın izlediği kayıtları temizler, tarama sürerken
    /// şirket mağazayı kapatmış da olabilir.</para>
    /// </remarks>
    public sealed class WmsItemSyncJob : IScheduledJob
    {
        /// <summary>Ürün kartının kaynağı olan siteler (adaptör kodu).</summary>
        public static readonly IReadOnlyCollection<string> SiteProviders = ["ticimax", "ikas", "shopify"];

        private const int MaxErrorLength = 1000;

        /// <summary>İlk aktarımda yerin yazıldığı parça; yarıda kesilirse en çok bu kadar kart yeniden okunur.</summary>
        private const int CatalogStepItems = 500;

        /// <summary>Bir mağazanın ilk aktarımının bir çalışmada alabileceği süre; kalanı sonraki çalışmada sürer.</summary>
        private static readonly TimeSpan StoreBudget = TimeSpan.FromMinutes(20);

        /// <summary>Çalışmanın toplam süresi; iş kilidinden (bir saat) önce biter ki iş ikinci kez başlamasın.</summary>
        private static readonly TimeSpan RunBudget = TimeSpan.FromMinutes(40);

        private readonly WmsItemSyncOptions _defaults;
        private readonly IBackgroundJobService _backgroundJobService;
        private readonly IWmsSystemUserProvider _systemUserProvider;
        private readonly WmsSourceStoreReader _storeReader;
        private readonly ISubscriptionServiceGate _serviceGate;
        private readonly ICompanyDatabaseDirectory _companyDatabases;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<WmsItemSyncJob> _logger;

        public WmsItemSyncJob(
            IOptions<WmsItemSyncOptions> options,
            IBackgroundJobService backgroundJobService,
            IWmsSystemUserProvider systemUserProvider,
            WmsSourceStoreReader storeReader,
            ISubscriptionServiceGate serviceGate,
            ICompanyDatabaseDirectory companyDatabases,
            IServiceScopeFactory scopeFactory,
            ILogger<WmsItemSyncJob> logger)
        {
            _defaults = options.Value;
            _backgroundJobService = backgroundJobService;
            _systemUserProvider = systemUserProvider;
            _storeReader = storeReader;
            _serviceGate = serviceGate;
            _companyDatabases = companyDatabases;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        public BackgroundJobDefinition Definition => new(
            BackgroundJobCodes.WmsItemSync,
            "WMS ürün senkronu",
            "Şirketin RAFTAKİP → Ayarlar'da açtığı e-ticaret sitelerinden (Ticimax, ikas, Shopify) ürün kartlarını WMS kataloğuna aktarır (takip: WmsSyncStates).",
            _defaults.Enabled,
            Math.Max(_defaults.IntervalMinutes, 1) * 60,
            null,
            // Büyük kataloglarda ilk aktarım uzun sürebilir; kilit bir saat tutulur.
            3600,
            [
                BackgroundJobSettingSeed.Int(nameof(WmsItemSyncOptions.IntervalMinutes), "Mağaza tarama aralığı (dk)", "Mağaza başına iki ürün taraması arasındaki en kısa süre.", _defaults.IntervalMinutes, 1, 1440),
                BackgroundJobSettingSeed.Int(nameof(WmsItemSyncOptions.OverlapMinutes), "Örtüşme (dk)", "Son tarama tarihinden geriye tekrar bakılan süre.", _defaults.OverlapMinutes, 0, 10080),
                BackgroundJobSettingSeed.Int(nameof(WmsItemSyncOptions.MaxItemsPerRun), "Tarama başına ürün", "Değişen ürünlere bakılırken bir taramada mağaza başına aktarılan en fazla ürün kartı.", _defaults.MaxItemsPerRun, 1, 5000)
            ]);

        public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
        {
            var settings = await _backgroundJobService.BindSettingsAsync(BackgroundJobCodes.WmsItemSync, CopyDefaults(_defaults), cancellationToken);
            var ownerId = await _systemUserProvider.ResolveAsync(null, cancellationToken);
            var stoppedCompanyIds = await _serviceGate.GetStoppedCompanyIdsAsync(null, cancellationToken);
            var stores = await _storeReader.GetAsync(SiteProviders, companyId: null, cancellationToken);
            var runEnd = DateTime.UtcNow + RunBudget;
            var total = 0;

            // Şirketlerin sırası her çalışmada değişir: süre dolarsa hep aynı şirketler sona kalmaz.
            var companies = stores
                .Where(s => s.IsReady && !stoppedCompanyIds.Contains(s.CompanyId) && _companyDatabases.HasDatabase(s.CompanyId))
                .GroupBy(s => s.CompanyId)
                .OrderBy(_ => Random.Shared.Next())
                .ToList();

            // Her şirket kendi scope'unda taranır: bir scope tek firma veritabanına bağlanır.
            foreach (var companyStores in companies)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (DateTime.UtcNow >= runEnd)
                    break;

                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    scope.ServiceProvider.GetRequiredService<IWmsTenantScope>().Use(companyStores.Key);
                    var run = new SyncRun(
                        scope.ServiceProvider.GetRequiredService<WmsDbContext>(),
                        scope.ServiceProvider.GetRequiredService<IWmsItemSyncService>(),
                        settings, ownerId, runEnd);

                    foreach (var store in companyStores)
                        total += await SyncStoreAsync(run, store, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // Veritabanı açılamayan şirket ötekileri durdurmaz.
                    _logger.LogError(ex, "WMS ürün senkronu şirket için başlatılamadı. Company={CompanyId}", companyStores.Key);
                }
            }

            return total;
        }

        private async Task<int> SyncStoreAsync(SyncRun run, WmsSourceStore store, CancellationToken cancellationToken)
        {
            var state = await run.Context.Set<WmsSyncState>().AsNoTracking()
                .FirstOrDefaultAsync(s => s.CompanyExtensionId == store.CompanyExtensionId && s.EntityType == (byte)WmsIntegrationEntityType.Product, cancellationToken);
            if (state is not { IsEnabled: true })
                return 0;

            try
            {
                return state.LastSyncedDate is { } lastSyncedDate
                    ? await ImportChangedAsync(run, store, state, lastSyncedDate, cancellationToken)
                    : await ImportCatalogAsync(run, store, state, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Kalınan yer değişmez; sonraki çalışma aynı yerden dener.
                _logger.LogError(ex, "WMS ürün senkronu başarısız. Company={CompanyId}, Provider={Provider}", store.CompanyId, store.ProviderCode);
                var message = Truncate(ex.Message);
                var now = DateTime.UtcNow;
                await run.Context.Set<WmsSyncState>().Where(s => s.Id == state.Id)
                    .ExecuteUpdateAsync(set => set
                        .SetProperty(s => s.LastRunDate, now)
                        .SetProperty(s => s.LastRunStatus, (byte?)WmsSyncRunStatus.Error)
                        .SetProperty(s => s.LastErrorMessage, message)
                        .SetProperty(s => s.LastUpdatedUserId, run.OwnerId)
                        .SetProperty(s => s.UpdatedDate, now), cancellationToken);
                return 0;
            }
        }

        /// <summary>İlk aktarım: mağazanın bütün ürün kartları, süre yettiği kadar.</summary>
        private async Task<int> ImportCatalogAsync(SyncRun run, WmsSourceStore store, WmsSyncState state, CancellationToken cancellationToken)
        {
            var storeEnd = Min(DateTime.UtcNow + StoreBudget, run.End);
            var cursor = WmsItemCatalogCursor.Parse(state.SyncCursor);
            if (cursor is null)
            {
                cursor = new WmsItemCatalogCursor(DateTime.UtcNow, Page: 1, ProcessedCount: 0);
                await SaveProgressAsync(run, state.Id, lastSyncedDate: null, cursor.ToString(), errors: [], cancellationToken);
            }

            var errors = new List<string>();
            var fetched = 0;
            while (true)
            {
                var result = await run.SyncService.ImportCatalogAsync(
                    new WmsImportItemCatalogRequest(store.CompanyId, store.ProviderCode, cursor.Until, cursor.Page, CatalogStepItems),
                    run.OwnerId, cancellationToken);

                fetched += result.Batch.FetchedCount;
                CollectErrors(errors, result.Batch);

                if (result.NextPage is not { } nextPage)
                {
                    await SaveProgressAsync(run, state.Id, cursor.Until, syncCursor: null, errors, cancellationToken);
                    return fetched;
                }

                cursor = cursor with { Page = nextPage, ProcessedCount = cursor.ProcessedCount + result.Batch.FetchedCount };
                await SaveProgressAsync(run, state.Id, lastSyncedDate: null, cursor.ToString(), errors, cancellationToken);

                if (DateTime.UtcNow >= storeEnd || !await IsStillEnabledAsync(run, state.Id, cancellationToken))
                    return fetched;
            }
        }

        /// <summary>İlk aktarımı bitmiş mağazada son taramadan beri eklenen ve değişen kartlar.</summary>
        private static async Task<int> ImportChangedAsync(SyncRun run, WmsSourceStore store, WmsSyncState state, DateTime lastSyncedDate, CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            if (state.LastRunDate > now.AddMinutes(-Math.Max(run.Settings.IntervalMinutes, 1)))
                return 0;

            var start = lastSyncedDate.AddMinutes(-Math.Max(run.Settings.OverlapMinutes, 0));
            var end = DateTime.TryParse(state.SyncCursor, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var cursor) && cursor > start && cursor < now
                ? cursor
                : now;

            var result = await run.SyncService.ImportChangedAsync(
                new WmsImportChangedItemsRequest(store.CompanyId, store.ProviderCode, start, end, Math.Clamp(run.Settings.MaxItemsPerRun, 1, 5000)),
                run.OwnerId, cancellationToken);

            var errors = new List<string>();
            CollectErrors(errors, result);

            if (result.HasMore && end - start > TimeSpan.FromMinutes(1))
            {
                // Pencere sığmadı: yarısı sonraki taramaya kalır, son tarih ilerlemez.
                var middle = (start + (end - start) / 2).ToString("O", CultureInfo.InvariantCulture);
                await SaveProgressAsync(run, state.Id, lastSyncedDate, middle, errors, cancellationToken);
            }
            else
            {
                await SaveProgressAsync(run, state.Id, end, syncCursor: null, errors, cancellationToken);
            }

            return result.FetchedCount;
        }

        private static Task<bool> IsStillEnabledAsync(SyncRun run, Guid stateId, CancellationToken cancellationToken)
            => run.Context.Set<WmsSyncState>().AsNoTracking().AnyAsync(s => s.Id == stateId && s.IsEnabled, cancellationToken);

        /// <summary>Kalınan yeri ve sonucu yazar; açık / kapalı seçimine dokunmaz.</summary>
        private static async Task SaveProgressAsync(SyncRun run, Guid stateId, DateTime? lastSyncedDate, string? syncCursor, List<string> errors, CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            var status = (byte?)(errors.Count == 0 ? WmsSyncRunStatus.Success : WmsSyncRunStatus.Error);
            var message = Truncate(string.Join(Environment.NewLine, errors));
            await run.Context.Set<WmsSyncState>().Where(s => s.Id == stateId)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(s => s.LastSyncedDate, lastSyncedDate)
                    .SetProperty(s => s.SyncCursor, syncCursor)
                    .SetProperty(s => s.LastRunDate, now)
                    .SetProperty(s => s.LastRunStatus, status)
                    .SetProperty(s => s.LastErrorMessage, message)
                    .SetProperty(s => s.LastUpdatedUserId, run.OwnerId)
                    .SetProperty(s => s.UpdatedDate, now), cancellationToken);
        }

        /// <summary>Aktarılamayan kartların nedenleri; aynı neden bir kez, en çok on neden yazılır.</summary>
        private static void CollectErrors(List<string> errors, WmsItemImportBatchResult result)
        {
            foreach (var message in result.Items.Where(i => i.IsFailed).Select(i => i.ErrorMessage).OfType<string>())
            {
                if (errors.Count >= 10)
                    return;
                if (!errors.Contains(message))
                    errors.Add(message);
            }
        }

        private static DateTime Min(DateTime first, DateTime second) => first < second ? first : second;

        private static WmsItemSyncOptions CopyDefaults(WmsItemSyncOptions source) => new()
        {
            Enabled = source.Enabled,
            IntervalMinutes = source.IntervalMinutes,
            OverlapMinutes = source.OverlapMinutes,
            MaxItemsPerRun = source.MaxItemsPerRun
        };

        private static string? Truncate(string? message)
            => string.IsNullOrEmpty(message) ? null : message.Length <= MaxErrorLength ? message : message[..MaxErrorLength];

        /// <summary>Bir şirketin taraması: şirketin veritabanına bağlı bağlam ve ortak ayarlar.</summary>
        private sealed record SyncRun(WmsDbContext Context, IWmsItemSyncService SyncService, WmsItemSyncOptions Settings, Guid OwnerId, DateTime End);
    }
}
