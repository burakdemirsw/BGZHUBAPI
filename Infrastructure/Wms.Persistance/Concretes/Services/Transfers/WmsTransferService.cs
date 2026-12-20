using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Extension.Application.Services.Webhook;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Setting;
using Wms.Application.DTOs.Transfer;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Concretes.Services.ItemImport;
using Wms.Persistance.Concretes.Services.OrderImport;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Transfers
{
    /// <summary>
    /// Şirketin ürün ve sipariş aktarımını mağaza bazında açıp kapatması. Aktarımın kendisini yapmaz: seçimi WmsSyncStates'e
    /// yazar, işi (WMS_ITEM_SYNC / WMS_ORDER_SYNC) sıraya alır. Hangi mağazadan ne çekilebileceğini adaptörler söyler.
    /// </summary>
    public sealed class WmsTransferService(
        WmsDbContext context,
        WmsSourceStoreReader storeReader,
        IEnumerable<IWmsOrderSourceAdapter> orderAdapters,
        IWmsOrderImportSettingService orderSettings,
        IWmsSettingService settings,
        IBackgroundJobService backgroundJobs,
        IExtensionWebhookService webhooks) : IWmsTransferService
    {
        private static readonly string[] OrderNoticeResources =
            [ExtensionWebhookCodes.Resources.Order, ExtensionWebhookCodes.Resources.OrderCreated];

        private readonly HashSet<string> _orderProviders = orderAdapters.Select(a => WmsImportText.NormalizeProvider(a.ProviderCode)).ToHashSet();

        /// <inheritdoc />
        public async Task<WmsTransferOverview> GetOverviewAsync(Guid companyId, CancellationToken cancellationToken = default)
        {
            var stores = await GetStoresAsync(companyId, cancellationToken);
            var states = await context.Set<WmsSyncState>().AsNoTracking()
                .Where(s => s.CompanyId == companyId)
                .ToListAsync(cancellationToken);

            return new WmsTransferOverview(
                IsItemServiceRunning: await IsServiceRunningAsync(BackgroundJobCodes.WmsItemSync, cancellationToken),
                IsOrderServiceRunning: await IsServiceRunningAsync(BackgroundJobCodes.WmsOrderSync, cancellationToken),
                IsOrderNoticeEnabled: await IsOrderNoticeEnabledAsync(companyId, cancellationToken),
                OrderLookbackDays: (await orderSettings.ResolveAsync(companyId, null, cancellationToken)).InitialLookbackDays,
                ItemCount: await context.Set<WmsItem>().CountAsync(i => i.CompanyId == companyId, cancellationToken),
                BarcodeCount: await context.Set<WmsItemBarcode>().CountAsync(b => b.CompanyId == companyId, cancellationToken),
                OrderCount: await context.Set<WmsOrder>().CountAsync(o => o.CompanyId == companyId, cancellationToken),
                Stores: stores.Select(store => new WmsTransferStore(
                        store.CompanyExtensionId,
                        store.ProviderCode,
                        store.Name,
                        store.PhotoUrl,
                        store.IsReady,
                        SupportsOrderNotice(store),
                        SupportsItems(store) ? ToTransferState(FindState(store, WmsIntegrationEntityType.Product)) : null,
                        SupportsOrders(store) ? ToTransferState(FindState(store, WmsIntegrationEntityType.Order)) : null))
                    .ToList());

            WmsSyncState? FindState(WmsSourceStore store, WmsIntegrationEntityType entityType)
                => states.FirstOrDefault(s => s.CompanyExtensionId == store.CompanyExtensionId && s.EntityType == (byte)entityType);
        }

        /// <inheritdoc />
        public async Task<WmsTransferOverview> SetStoreAsync(UpdateWmsStoreTransferRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var transfer = ResolveTransfer(request.Kind);
            var store = await GetStoreAsync(request.CompanyId, request.CompanyExtensionId, transfer, cancellationToken);

            if (request.IsEnabled)
            {
                if (!store.IsReady)
                    throw WmsErrors.TransferStoreNotReady(store.Name);

                // Önce sitedeki adres: site kaydı reddederse mağaza açılmış görünmez.
                if (transfer.EntityType == WmsIntegrationEntityType.Order && await IsOrderNoticeEnabledAsync(request.CompanyId, cancellationToken))
                    await SubscribeOrderNoticeAsync(store, cancellationToken);
            }

            await SaveStateAsync(store, transfer, request.IsEnabled, userId, cancellationToken);

            // İş platformda durdurulmuşsa seçim yine kaydedilir; iş açılınca aktarım kendiliğinden başlar.
            if (request.IsEnabled && await IsServiceRunningAsync(transfer.JobCode, cancellationToken))
                await backgroundJobs.RunNowAsync(transfer.JobCode, cancellationToken);

            return await GetOverviewAsync(request.CompanyId, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<WmsTransferOverview> SetOrderNoticeAsync(UpdateWmsOrderNoticeRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            if (request.IsEnabled)
            {
                var openStoreIds = await context.Set<WmsSyncState>().AsNoTracking()
                    .Where(s => s.CompanyId == request.CompanyId && s.EntityType == (byte)WmsIntegrationEntityType.Order && s.IsEnabled)
                    .Select(s => s.CompanyExtensionId)
                    .ToListAsync(cancellationToken);
                foreach (var store in (await GetStoresAsync(request.CompanyId, cancellationToken)).Where(s => s.IsReady && openStoreIds.Contains(s.CompanyExtensionId)))
                    await SubscribeOrderNoticeAsync(store, cancellationToken);
            }

            await settings.UpsertAsync(
                new UpsertWmsCompanySettingRequest(request.CompanyId, WmsSettingKeys.OrderWebhookEnabled, request.IsEnabled ? "true" : "false"),
                userId, cancellationToken);

            return await GetOverviewAsync(request.CompanyId, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<WmsTransferOverview> RunNowAsync(RunWmsTransferRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var transfer = ResolveTransfer(request.Kind);
            var store = await GetStoreAsync(request.CompanyId, request.CompanyExtensionId, transfer, cancellationToken);
            if (!store.IsReady)
                throw WmsErrors.TransferStoreNotReady(store.Name);
            if (!await IsServiceRunningAsync(transfer.JobCode, cancellationToken))
                throw WmsErrors.TransferServiceStopped;

            // Son çalışma silinince mağaza tarama aralığını beklemez.
            var now = DateTime.UtcNow;
            var updated = await context.Set<WmsSyncState>()
                .Where(s => s.CompanyExtensionId == store.CompanyExtensionId && s.EntityType == (byte)transfer.EntityType && s.IsEnabled)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(s => s.LastRunDate, (DateTime?)null)
                    .SetProperty(s => s.LastUpdatedUserId, userId)
                    .SetProperty(s => s.UpdatedDate, now), cancellationToken);
            if (updated == 0)
                throw WmsErrors.TransferNotEnabled(store.Name);

            await backgroundJobs.RunNowAsync(transfer.JobCode, cancellationToken);
            return await GetOverviewAsync(request.CompanyId, cancellationToken);
        }

        private async Task SaveStateAsync(WmsSourceStore store, Transfer transfer, bool isEnabled, Guid userId, CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            var state = await context.Set<WmsSyncState>()
                .FirstOrDefaultAsync(s => s.CompanyExtensionId == store.CompanyExtensionId && s.EntityType == (byte)transfer.EntityType, cancellationToken);
            if (state is null)
            {
                state = new WmsSyncState
                {
                    Id = Guid.NewGuid(),
                    CompanyId = store.CompanyId,
                    SourceProvider = store.ProviderCode,
                    CompanyExtensionId = store.CompanyExtensionId,
                    EntityType = (byte)transfer.EntityType,
                    CreatedUserId = userId,
                    CreatedDate = now
                };
                context.Add(state);
            }

            if (isEnabled && !state.IsEnabled)
            {
                state.LastRunDate = null;
                state.LastRunStatus = null;
                state.LastErrorMessage = null;

                // Uzun süre kapalı kalan mağazada aradaki bütün siparişler değil, yeni açılmış gibi son günlerinki gelir.
                if (transfer.EntityType == WmsIntegrationEntityType.Order)
                {
                    var lookbackDays = (await orderSettings.ResolveAsync(store.CompanyId, store.ProviderCode, cancellationToken)).InitialLookbackDays;
                    if (state.LastSyncedDate < now.AddDays(-Math.Max(1, lookbackDays)))
                        state.LastSyncedDate = null;
                }
            }

            state.IsEnabled = isEnabled;
            state.LastUpdatedUserId = userId;
            state.UpdatedDate = now;
            await context.SaveChangesAsync(cancellationToken);
        }

        private async Task<bool> IsServiceRunningAsync(string jobCode, CancellationToken cancellationToken)
            => (await backgroundJobs.GetByCodeAsync(jobCode, cancellationToken)).IsEnabled;

        /// <summary>Bildirim adresini bizim kaydettiğimiz sitede (ikas) kaydeder; ötekilerde adresi kullanıcı siteye girer.</summary>
        private async Task SubscribeOrderNoticeAsync(WmsSourceStore store, CancellationToken cancellationToken)
        {
            if (ExtensionWebhookCodes.AutoRegisteredProviders.Contains(store.ProviderCode))
                await webhooks.SubscribeAsync(store.CompanyId, store.CompanyExtensionId, OrderNoticeResources, cancellationToken);
        }

        private async Task<bool> IsOrderNoticeEnabledAsync(Guid companyId, CancellationToken cancellationToken)
            => bool.TryParse(await settings.GetValueAsync(companyId, WmsSettingKeys.OrderWebhookEnabled, cancellationToken), out var isEnabled) && isEnabled;

        private Task<List<WmsSourceStore>> GetStoresAsync(Guid companyId, CancellationToken cancellationToken)
            => storeReader.GetAsync(_orderProviders.Union(WmsItemSyncJob.SiteProviders).ToList(), companyId, cancellationToken);

        private async Task<WmsSourceStore> GetStoreAsync(Guid companyId, Guid companyExtensionId, Transfer transfer, CancellationToken cancellationToken)
            => (await GetStoresAsync(companyId, cancellationToken)).FirstOrDefault(s => s.CompanyExtensionId == companyExtensionId && transfer.IsSupported(this, s))
               ?? throw WmsErrors.TransferStoreNotFound;

        private static bool SupportsItems(WmsSourceStore store) => WmsItemSyncJob.SiteProviders.Contains(store.ProviderCode);

        private bool SupportsOrders(WmsSourceStore store) => _orderProviders.Contains(store.ProviderCode);

        private bool SupportsOrderNotice(WmsSourceStore store)
            => SupportsOrders(store)
               && ExtensionWebhookCodes.SupportedResources.TryGetValue(store.ProviderCode, out var resources)
               && OrderNoticeResources.All(resources.Contains);

        private static WmsTransferState ToTransferState(WmsSyncState? state)
        {
            if (state is not { IsEnabled: true })
                return new WmsTransferState(false, WmsTransferStatuses.Off, state?.LastRunDate, null, null);

            var catalog = WmsItemCatalogCursor.Parse(state.SyncCursor);
            var status = state switch
            {
                { LastRunDate: null } => WmsTransferStatuses.Waiting,
                { LastRunStatus: (byte)WmsSyncRunStatus.Error } => WmsTransferStatuses.Failed,
                _ => catalog is null ? WmsTransferStatuses.Succeeded : WmsTransferStatuses.FirstTransfer
            };
            return new WmsTransferState(true, status, state.LastRunDate, catalog?.ProcessedCount,
                status == WmsTransferStatuses.Failed ? state.LastErrorMessage : null);
        }

        private static Transfer ResolveTransfer(string? kind)
            => Transfers.GetValueOrDefault(kind ?? string.Empty) ?? throw WmsErrors.OperationInvalidRequest("Aktarım türü tanınmadı.");

        private static readonly Dictionary<string, Transfer> Transfers = new(StringComparer.OrdinalIgnoreCase)
        {
            [WmsTransferKinds.Items] = new(WmsIntegrationEntityType.Product, BackgroundJobCodes.WmsItemSync, (_, store) => SupportsItems(store)),
            [WmsTransferKinds.Orders] = new(WmsIntegrationEntityType.Order, BackgroundJobCodes.WmsOrderSync, (service, store) => service.SupportsOrders(store))
        };

        /// <summary>Aktarım türünün durum satırı, çalıştıran işi ve hangi mağazada olduğu.</summary>
        private sealed record Transfer(WmsIntegrationEntityType EntityType, string JobCode, Func<WmsTransferService, WmsSourceStore, bool> IsSupported);
    }
}
