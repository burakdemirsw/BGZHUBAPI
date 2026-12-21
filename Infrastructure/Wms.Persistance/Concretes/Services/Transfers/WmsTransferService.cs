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
    /// Şirketin ürün ve sipariş aktarımını mağaza bazında açıp kapatması ve yöntemini seçmesi. Aktarımın kendisini yapmaz: seçimi
    /// WmsSyncStates'e yazar, işi (WMS_ITEM_SYNC / WMS_ORDER_SYNC) sıraya alır. Hangi mağazadan ne çekilebileceğini adaptörler, hangi sitenin
    /// bildirim gönderebildiğini <see cref="ExtensionWebhookCodes.SupportedResources"/>, WMS'in hangisini işlediğini kendi bildirim alıcıları
    /// söyler (bildirim gönderen ama WMS alıcısı olmayan site, Shopify, Webhook seçemez).
    /// </summary>
    /// <remarks>
    /// Yöntem satırda tek değerdir (<see cref="WmsSyncState.TransferModeCode"/>, <see cref="WmsSyncSource"/>): arka plan servisi seçili mağazaya
    /// bildirimle kayıt alınmaz, webhook ya da manuel seçili mağazayı arka plan işi yalnız aktarım istendiyse
    /// (<see cref="WmsSyncState.RunRequestedDate"/>: "Şimdi aktar", webhook'ta ilk aktarım) tarar.
    /// </remarks>
    public sealed class WmsTransferService(
        WmsDbContext context,
        WmsSourceStoreReader storeReader,
        IEnumerable<IWmsOrderSourceAdapter> orderAdapters,
        IWmsOrderImportSettingService orderSettings,
        IBackgroundJobService backgroundJobs,
        IExtensionWebhookService webhooks,
        IEnumerable<IExtensionWebhookHandler> webhookHandlers) : IWmsTransferService
    {
        private readonly HashSet<string> _orderProviders = orderAdapters.Select(a => WmsImportText.NormalizeProvider(a.ProviderCode)).ToHashSet();

        /// <summary>WMS'in bildirim alıcıları (sağlayıcı, tür); başka uygulamanın alıcısı sayılmaz.</summary>
        private readonly HashSet<(string Provider, string Resource)> _webhookResources = webhookHandlers
            .Where(h => h.GetType().Assembly == typeof(WmsTransferService).Assembly)
            .SelectMany(h => h.Resources.Select(r => (WmsImportText.NormalizeProvider(h.ProviderCode), r.ToLowerInvariant())))
            .ToHashSet();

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
                        StateOf(store, Transfers[WmsTransferKinds.Items]),
                        StateOf(store, Transfers[WmsTransferKinds.Orders])))
                    .ToList());

            WmsTransferState? StateOf(WmsSourceStore store, Transfer transfer)
                => transfer.IsSupported(this, store)
                    ? ToTransferState(
                        states.FirstOrDefault(s => s.CompanyExtensionId == store.CompanyExtensionId && s.EntityType == (byte)transfer.EntityType),
                        SupportsWebhook(store, transfer))
                    : null;
        }

        /// <inheritdoc />
        public async Task<WmsTransferOverview> SetStoreAsync(UpdateWmsStoreTransferRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var transfer = ResolveTransfer(request.Kind);
            var store = await GetStoreAsync(request.CompanyId, request.CompanyExtensionId, transfer, cancellationToken);
            var state = await context.Set<WmsSyncState>()
                .FirstOrDefaultAsync(s => s.CompanyExtensionId == store.CompanyExtensionId && s.EntityType == (byte)transfer.EntityType, cancellationToken);
            var mode = request.Mode is null ? ModeOf(state) : ResolveMode(request.Mode);

            if (request.IsEnabled)
            {
                if (!store.IsReady)
                    throw WmsErrors.TransferStoreNotReady(store.Name);

                if (mode == WmsSyncSource.Webhook)
                {
                    if (!SupportsWebhook(store, transfer))
                        throw WmsErrors.OperationInvalidRequest($"{store.Name} bu aktarım için bildirim (webhook) göndermiyor; arka plan servisi ya da manuel aktarımı seçin.");

                    // Önce sitedeki adres: site kaydı reddederse webhook seçilmiş görünmez.
                    if (ExtensionWebhookCodes.AutoRegisteredProviders.Contains(store.ProviderCode))
                        await webhooks.SubscribeAsync(store.CompanyId, store.CompanyExtensionId, transfer.WebhookResources, cancellationToken);
                }
            }

            state = await SaveStateAsync(store, transfer, state, request.IsEnabled, mode, userId, cancellationToken);

            // İş platformda durdurulmuşsa seçim yine kaydedilir; iş açılınca aktarım kendiliğinden başlar.
            if (state.IsEnabled && IsDue(state) && await IsServiceRunningAsync(transfer.JobCode, cancellationToken))
                await backgroundJobs.RunNowAsync(transfer.JobCode, cancellationToken);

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

            // İstek işaretlenince mağaza, yöntemi ne olursa olsun tarama aralığını beklemeden bir kez taranır; iş bitince işaret kalkar.
            var now = DateTime.UtcNow;
            var updated = await context.Set<WmsSyncState>()
                .Where(s => s.CompanyExtensionId == store.CompanyExtensionId && s.EntityType == (byte)transfer.EntityType && s.IsEnabled)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(s => s.LastRunDate, (DateTime?)null)
                    .SetProperty(s => s.RunRequestedDate, now)
                    .SetProperty(s => s.LastUpdatedUserId, userId)
                    .SetProperty(s => s.UpdatedDate, now), cancellationToken);
            if (updated == 0)
                throw WmsErrors.TransferNotEnabled(store.Name);

            await backgroundJobs.RunNowAsync(transfer.JobCode, cancellationToken);
            return await GetOverviewAsync(request.CompanyId, cancellationToken);
        }

        private async Task<WmsSyncState> SaveStateAsync(WmsSourceStore store, Transfer transfer, WmsSyncState? state, bool isEnabled, WmsSyncSource mode,
            Guid userId, CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            if (state is null)
            {
                state = new WmsSyncState
                {
                    Id = Guid.NewGuid(),
                    CompanyId = store.CompanyId,
                    SourceProvider = store.ProviderCode,
                    CompanyExtensionId = store.CompanyExtensionId,
                    EntityType = (byte)transfer.EntityType,
                    TransferModeCode = (byte)WmsSyncSource.Service,
                    CreatedUserId = userId,
                    CreatedDate = now
                };
                context.Add(state);
            }

            var isModeChanged = !state.IsEnabled || state.TransferModeCode != (byte)mode;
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

            // Webhook yalnız değişikliği bildirir: hiç aktarılmamış mağazanın ilk aktarımı (bütün ürünler / son günlerin siparişleri) bir kez
            // istenir. Manuelde "Şimdi aktar" beklenir; arka plan servisi kendi taramasıyla başlar.
            if (!isEnabled)
                state.RunRequestedDate = null;
            else if (isModeChanged)
                state.RunRequestedDate = mode == WmsSyncSource.Webhook && state.LastSyncedDate is null ? now : null;

            state.IsEnabled = isEnabled;
            state.TransferModeCode = (byte)mode;
            state.LastUpdatedUserId = userId;
            state.UpdatedDate = now;
            await context.SaveChangesAsync(cancellationToken);
            return state;
        }

        private async Task<bool> IsServiceRunningAsync(string jobCode, CancellationToken cancellationToken)
            => (await backgroundJobs.GetByCodeAsync(jobCode, cancellationToken)).IsEnabled;

        private Task<List<WmsSourceStore>> GetStoresAsync(Guid companyId, CancellationToken cancellationToken)
            => storeReader.GetAsync(_orderProviders.Union(WmsItemSyncJob.SiteProviders).ToList(), companyId, cancellationToken);

        private async Task<WmsSourceStore> GetStoreAsync(Guid companyId, Guid companyExtensionId, Transfer transfer, CancellationToken cancellationToken)
            => (await GetStoresAsync(companyId, cancellationToken)).FirstOrDefault(s => s.CompanyExtensionId == companyExtensionId && transfer.IsSupported(this, s))
               ?? throw WmsErrors.TransferStoreNotFound;

        private static bool SupportsItems(WmsSourceStore store) => WmsItemSyncJob.SiteProviders.Contains(store.ProviderCode);

        private bool SupportsOrders(WmsSourceStore store) => _orderProviders.Contains(store.ProviderCode);

        /// <summary>Site bu aktarımın bütün bildirim türlerini gönderebiliyor ve WMS onları işliyor mu.</summary>
        private bool SupportsWebhook(WmsSourceStore store, Transfer transfer)
            => ExtensionWebhookCodes.SupportedResources.TryGetValue(store.ProviderCode, out var resources)
               && transfer.WebhookResources.All(r => resources.Contains(r)
                                                      && _webhookResources.Contains((WmsImportText.NormalizeProvider(store.ProviderCode), r.ToLowerInvariant())));

        /// <summary>Arka plan işinin bu mağazayı taraması gerekiyor mu: yöntemi arka plan servisi ya da aktarım istendi.</summary>
        private static bool IsDue(WmsSyncState state)
            => state.TransferModeCode == (byte)WmsSyncSource.Service || state.RunRequestedDate is not null;

        private static WmsSyncSource ModeOf(WmsSyncState? state)
            => state is not null && Enum.IsDefined((WmsSyncSource)state.TransferModeCode) ? (WmsSyncSource)state.TransferModeCode : WmsSyncSource.Service;

        /// <summary>Durum satırının yönteminin ekrandaki adı (<see cref="WmsTransferModes"/>); satır yoksa arka plan servisi.</summary>
        internal static string ModeName(WmsSyncState? state) => Modes[ModeOf(state)];

        private static WmsSyncSource ResolveMode(string mode)
            => Modes.FirstOrDefault(m => string.Equals(m.Value, mode, StringComparison.OrdinalIgnoreCase)) is { Value: not null } match
                ? match.Key
                : throw WmsErrors.OperationInvalidRequest("Aktarım yöntemi tanınmadı.");

        private static WmsTransferState ToTransferState(WmsSyncState? state, bool supportsWebhook)
        {
            var mode = ModeName(state);
            if (state is not { IsEnabled: true })
                return new WmsTransferState(false, mode, supportsWebhook, WmsTransferStatuses.Off, state?.LastRunDate, null, null);

            var catalog = WmsItemCatalogCursor.Parse(state.SyncCursor);
            var isDue = IsDue(state);
            var status = state switch
            {
                { LastRunDate: null } when isDue => WmsTransferStatuses.Waiting,
                { LastRunStatus: (byte)WmsSyncRunStatus.Error } => WmsTransferStatuses.Failed,
                _ when catalog is not null => isDue ? WmsTransferStatuses.FirstTransfer : WmsTransferStatuses.Ready,
                { LastRunDate: null } => WmsTransferStatuses.Ready,
                _ => WmsTransferStatuses.Succeeded
            };
            return new WmsTransferState(true, mode, supportsWebhook, status, state.LastRunDate, catalog?.ProcessedCount,
                status == WmsTransferStatuses.Failed ? state.LastErrorMessage : null);
        }

        private static Transfer ResolveTransfer(string? kind)
            => Transfers.GetValueOrDefault(kind ?? string.Empty) ?? throw WmsErrors.OperationInvalidRequest("Aktarım türü tanınmadı.");

        /// <summary>Yöntemin ekrandaki / istekteki adı.</summary>
        private static readonly Dictionary<WmsSyncSource, string> Modes = new()
        {
            [WmsSyncSource.Service] = WmsTransferModes.Scheduled,
            [WmsSyncSource.Webhook] = WmsTransferModes.Webhook,
            [WmsSyncSource.Manual] = WmsTransferModes.Manual
        };

        private static readonly Dictionary<string, Transfer> Transfers = new(StringComparer.OrdinalIgnoreCase)
        {
            [WmsTransferKinds.Items] = new(WmsIntegrationEntityType.Product, BackgroundJobCodes.WmsItemSync,
                [ExtensionWebhookCodes.Resources.Product], (_, store) => SupportsItems(store)),
            [WmsTransferKinds.Orders] = new(WmsIntegrationEntityType.Order, BackgroundJobCodes.WmsOrderSync,
                [ExtensionWebhookCodes.Resources.Order, ExtensionWebhookCodes.Resources.OrderCreated], (service, store) => service.SupportsOrders(store))
        };

        /// <summary>Aktarım türünün durum satırı, çalıştıran işi, webhook'ta dinlenen bildirim türleri ve hangi mağazada olduğu.</summary>
        private sealed record Transfer(WmsIntegrationEntityType EntityType, string JobCode, string[] WebhookResources,
            Func<WmsTransferService, WmsSourceStore, bool> IsSupported);
    }
}
