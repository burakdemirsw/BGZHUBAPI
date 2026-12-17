using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.BackgroundJobs;
using Application.Services;
using Application.Services.BackgroundJobs;
using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Catalog.Webhook;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Catalog;

/// <summary>
/// Ürün dizini senkronu. Eklenti başına tam tarama yapılır (sayfa başına 100 ürün); tarama sonuna kadar
/// ulaşırsa bu taramada görülmeyen ürünler pasife alınır. Hata olursa yazılan sayfalar kalır, pasife alma yapılmaz;
/// durum dbo.StorefrontCatalogSyncStates'e yazılır. Taramanın zamanı <see cref="StorefrontCatalogSchedule"/>'dadır; ürün bildirimi
/// gelen sitede değişen ürünü <see cref="StorefrontCatalogUpdateService"/> tarama beklemeden yazar.
/// </summary>
public class StorefrontCatalogService(
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontRepository<StorefrontCatalogSyncState> stateRepository,
    IStorefrontCatalogRepository catalogRepository,
    IExtensionWebhookEventRepository webhookEventRepository,
    IServiceScopeFactory scopeFactory,
    IBackgroundJobService backgroundJobService,
    ISubscriptionServiceGate serviceGate,
    IStorefrontImageIndexService imageIndexService,
    StorefrontWebhookSubscription webhookSubscription,
    IOptions<StorefrontCatalogSyncOptions> options) : IStorefrontCatalogService
{
    /// <summary>Sağlayıcı sayfa boyutu (Ticimax en fazla 100).</summary>
    public const int PageSize = 100;

    private const int MaxErrorLength = 1000;

    /// <inheritdoc />
    public async Task<StorefrontCatalogStatusResponse?> GetStatusAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var widget = await FindWidgetAsync(userId, cancellationToken);
        if (widget is null)
            return null;

        var state = await stateRepository
            .GetWhere(s => s.CompanyExtensionId == widget.CompanyExtensionId, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);
        return await ToStatusAsync(state, widget.CompanyExtensionId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<StorefrontCatalogStatusResponse> RequestSyncAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var widget = await FindWidgetAsync(userId, cancellationToken) ?? throw StorefrontErrors.WidgetNotFound;
        var state = await GetOrAddStateAsync(widget.CompanyId, widget.CompanyExtensionId, cancellationToken);

        // Son çalışma tarihi boş olan eklenti görevin ilk turunda senkronlanır.
        state.LastRunDate = null;
        state.UpdatedDate = DateTime.UtcNow;
        await stateRepository.SaveChangesAsync();

        return await ToStatusAsync(state, widget.CompanyExtensionId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontCatalogSyncResult>> SyncDueAsync(CancellationToken cancellationToken = default)
    {
        var settings = await backgroundJobService.BindSettingsAsync(
            BackgroundJobCodes.StorefrontCatalogSync, CopyDefaults(options.Value), cancellationToken);
        var stoppedCompanyIds = await serviceGate.GetStoppedCompanyIdsAsync(AppCodes.StorefrontAssistant, cancellationToken);
        var targets = (await referenceRepository.GetCatalogTargetsAsync(StorefrontCodes.SourceProviders.WithCatalog, null, cancellationToken))
            .Where(t => !stoppedCompanyIds.Contains(t.CompanyId))
            .ToList();
        if (targets.Count == 0)
            return [];

        var extensionIds = targets.Select(t => t.CompanyExtensionId).ToList();
        var states = await stateRepository
            .GetWhere(s => extensionIds.Contains(s.CompanyExtensionId), tracking: false)
            .ToDictionaryAsync(s => s.CompanyExtensionId, cancellationToken);
        var notices = await GetLastNoticeDatesAsync(extensionIds, cancellationToken);

        var now = DateTime.UtcNow;
        var results = new List<StorefrontCatalogSyncResult>();
        foreach (var target in targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var isWebhookActive = StorefrontCatalogSchedule.IsWebhookActive(notices.GetValueOrDefault(target.CompanyExtensionId), now);
            if (!StorefrontCatalogSchedule.IsDue(states.GetValueOrDefault(target.CompanyExtensionId), settings, isWebhookActive, now))
                continue;

            // ikas'ta bildirim adresleri bizim kaydımızdır: tarama başlarken kayıtlı olduğu doğrulanır, yoksa kaydedilir.
            await webhookSubscription.EnsureAsync(target, cancellationToken);

            // Her eklenti kendi kapsamında yazılır: izlenen kayıtlar ve hata durumu birbirine karışmaz.
            await using var scope = scopeFactory.CreateAsyncScope();
            var runner = ActivatorUtilities.CreateInstance<StorefrontCatalogSyncRunner>(scope.ServiceProvider);
            results.Add(await runner.RunAsync(target, Math.Max(settings.MaxPages, 1), cancellationToken));
        }

        return results;
    }

    /// <summary>Eklentilerin asistana ulaşan son ürün ya da stok (ikas) bildirimi (bildirimi olmayan eklenti sözlükte yoktur).</summary>
    private async Task<Dictionary<Guid, DateTime?>> GetLastNoticeDatesAsync(List<Guid> extensionIds, CancellationToken cancellationToken)
    {
        var rows = await webhookEventRepository
            .GetWhere(e => extensionIds.Contains(e.CompanyExtensionId)
                && (e.Resource == ExtensionWebhookCodes.Resources.Product || e.Resource == ExtensionWebhookCodes.Resources.Stock)
                && e.StatusCode == ExtensionWebhookCodes.EventStatuses.Delivered, tracking: false)
            .GroupBy(e => e.CompanyExtensionId)
            .Select(g => new { CompanyExtensionId = g.Key, LastDate = g.Max(e => e.CreatedDate) })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(r => r.CompanyExtensionId, r => (DateTime?)r.LastDate);
    }

    private async Task<StorefrontWidget?> FindWidgetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var companyId = await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;
        return await widgetRepository
            .GetWhere(w => w.CompanyId == companyId, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<StorefrontCatalogSyncState> GetOrAddStateAsync(Guid companyId, Guid companyExtensionId, CancellationToken cancellationToken)
    {
        var state = await stateRepository
            .GetWhere(s => s.CompanyExtensionId == companyExtensionId)
            .FirstOrDefaultAsync(cancellationToken);
        if (state is not null)
            return state;

        var now = DateTime.UtcNow;
        state = new StorefrontCatalogSyncState
        {
            Id = Guid.NewGuid(),
            CompanyId = companyId,
            CompanyExtensionId = companyExtensionId,
            CreatedDate = now,
            UpdatedDate = now,
        };
        await stateRepository.AddAsync(state);
        return state;
    }

    private async Task<StorefrontCatalogStatusResponse> ToStatusAsync(StorefrontCatalogSyncState? state, Guid companyExtensionId, CancellationToken cancellationToken)
    {
        var lastNoticeDate = (await GetLastNoticeDatesAsync([companyExtensionId], cancellationToken)).GetValueOrDefault(companyExtensionId);
        return new StorefrontCatalogStatusResponse(
            // Taramadaki sayı değil güncel sayı: ürün bildirimi iki tarama arasında da ürün ekler.
            await catalogRepository.CountActiveAsync(companyExtensionId, cancellationToken),
            state?.LastSyncedDate,
            state?.LastRunDate,
            state?.LastRunStatus switch
            {
                StorefrontCodes.SyncStatuses.Succeeded => "succeeded",
                StorefrontCodes.SyncStatuses.Failed => "failed",
                _ => null,
            },
            state?.LastErrorMessage,
            state?.LastRunDate is null,
            await imageIndexService.GetStatusAsync(companyExtensionId, cancellationToken),
            lastNoticeDate,
            StorefrontCatalogSchedule.IsWebhookActive(lastNoticeDate, DateTime.UtcNow));
    }

    private static StorefrontCatalogSyncOptions CopyDefaults(StorefrontCatalogSyncOptions source) => new()
    {
        Enabled = source.Enabled,
        PollSeconds = source.PollSeconds,
        IntervalMinutes = source.IntervalMinutes,
        NightlyScanHour = source.NightlyScanHour,
        MaxPages = source.MaxPages,
    };

    internal static string? TruncateError(string? message)
        => string.IsNullOrEmpty(message) ? null : message.Length <= MaxErrorLength ? message : message[..MaxErrorLength];
}

/// <summary>Tek eklentinin tam taraması (kendi DI kapsamında çalışır).</summary>
internal sealed class StorefrontCatalogSyncRunner(
    IEnumerable<IStorefrontCatalogProvider> providers,
    IStorefrontCatalogRepository catalogRepository,
    IStorefrontRepository<StorefrontCatalogSyncState> stateRepository,
    IStorefrontImageIndexService imageIndexService,
    IStorefrontPushNotifier pushNotifier,
    ILogger<StorefrontCatalogSyncRunner> logger)
{
    public async Task<StorefrontCatalogSyncResult> RunAsync(StorefrontCatalogTarget target, int maxPages, CancellationToken cancellationToken)
    {
        var startedAt = DateTime.UtcNow;
        string? message = null;
        bool succeeded;

        try
        {
            var provider = providers.FirstOrDefault(p => string.Equals(p.ProviderCode, target.ProviderCode, StringComparison.OrdinalIgnoreCase))
                ?? throw StorefrontErrors.CatalogProviderNotSupported(target.ProviderCode);

            var reachedEnd = false;
            for (var page = 1; page <= maxPages; page++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var (items, hasNext) = await provider.GetPageAsync(target.CompanyId, page, StorefrontCatalogService.PageSize, cancellationToken);
                var now = DateTime.UtcNow;
                await catalogRepository.UpsertAsync(
                    target.CompanyExtensionId,
                    items.Select(i => StorefrontCatalogRows.ToRow(target, i, now)).ToList(),
                    cancellationToken);
                // Ürün kaydedildikten sonra: görsel taraması yalnız dizindeki ürünlere bakar.
                await imageIndexService.QueueAsync(target, items, cancellationToken);

                if (!hasNext)
                {
                    reachedEnd = true;
                    break;
                }
            }

            if (reachedEnd)
                await catalogRepository.DeactivateNotSyncedSinceAsync(target.CompanyExtensionId, startedAt, cancellationToken);
            else
                message = $"Ürün sayısı sınırı aşıldı: ilk {maxPages * StorefrontCatalogService.PageSize} ürün alındı.";

            succeeded = true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            succeeded = false;
            message = ex.Message;
            logger.LogError(ex, "Storefront ürün dizini senkronu başarısız. Company={CompanyId}, Extension={ExtensionId}",
                target.CompanyId, target.CompanyExtensionId);
        }

        var productCount = await catalogRepository.CountActiveAsync(target.CompanyExtensionId, cancellationToken);
        var previousStatus = await SaveStateAsync(target, startedAt, succeeded, productCount, message, cancellationToken);

        // Telefon bildirimi yalnız sorun başlarken gider; senkron düzelmedikçe her turda tekrarlanmaz.
        if (!succeeded && previousStatus != StorefrontCodes.SyncStatuses.Failed)
            await pushNotifier.NotifyCatalogSyncFailedAsync(target.CompanyId, target.CompanyExtensionId, message, cancellationToken);

        return new StorefrontCatalogSyncResult(target.CompanyExtensionId, succeeded, productCount, message);
    }

    /// <summary>Turun sonucunu yazar; önceki turun durumunu döner (ilk turda boş).</summary>
    private async Task<byte?> SaveStateAsync(StorefrontCatalogTarget target, DateTime startedAt, bool succeeded, int productCount, string? message, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var state = await stateRepository
            .GetWhere(s => s.CompanyExtensionId == target.CompanyExtensionId)
            .FirstOrDefaultAsync(cancellationToken);
        var previousStatus = state?.LastRunStatus;
        if (state is null)
        {
            state = new StorefrontCatalogSyncState
            {
                Id = Guid.NewGuid(),
                CompanyId = target.CompanyId,
                CompanyExtensionId = target.CompanyExtensionId,
                CreatedDate = now,
            };
            await stateRepository.AddAsync(state);
        }

        state.ProductCount = productCount;
        state.LastRunDate = startedAt;
        state.LastRunStatus = succeeded ? StorefrontCodes.SyncStatuses.Succeeded : StorefrontCodes.SyncStatuses.Failed;
        state.LastErrorMessage = StorefrontCatalogService.TruncateError(message);
        if (succeeded)
            state.LastSyncedDate = now;
        state.UpdatedDate = now;

        await stateRepository.SaveChangesAsync();
        return previousStatus;
    }
}
