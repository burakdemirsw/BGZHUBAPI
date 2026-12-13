using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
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
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Catalog;

/// <summary>
/// Ürün dizini senkronu. Eklenti başına tam tarama yapılır (sayfa başına 100 ürün); tarama sonuna kadar
/// ulaşırsa bu taramada görülmeyen ürünler pasife alınır. Hata olursa yazılan sayfalar kalır, pasife alma yapılmaz;
/// durum dbo.StorefrontCatalogSyncStates'e yazılır.
/// </summary>
public class StorefrontCatalogService(
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontRepository<StorefrontCatalogSyncState> stateRepository,
    IServiceScopeFactory scopeFactory,
    IBackgroundJobService backgroundJobService,
    IStorefrontImageIndexService imageIndexService,
    IOptions<StorefrontCatalogSyncOptions> options) : IStorefrontCatalogService
{
    /// <summary>Sağlayıcı sayfa boyutu (Ticimax en fazla 100).</summary>
    public const int PageSize = 100;

    /// <summary>Başarısız senkronun yeniden denenmesi için beklenen en uzun süre (dakika).</summary>
    private const int FailedRetryMinutes = 30;
    private const int MaxErrorLength = 1000;

    private static readonly string[] SupportedProviderCodes = [StorefrontCodes.SourceProviders.Ticimax];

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
        var targets = await referenceRepository.GetCatalogTargetsAsync(SupportedProviderCodes, null, cancellationToken);
        if (targets.Count == 0)
            return [];

        var extensionIds = targets.Select(t => t.CompanyExtensionId).ToList();
        var states = await stateRepository
            .GetWhere(s => extensionIds.Contains(s.CompanyExtensionId), tracking: false)
            .ToDictionaryAsync(s => s.CompanyExtensionId, cancellationToken);

        var now = DateTime.UtcNow;
        var results = new List<StorefrontCatalogSyncResult>();
        foreach (var target in targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsDue(states.GetValueOrDefault(target.CompanyExtensionId), settings.IntervalMinutes, now))
                continue;

            // Her eklenti kendi kapsamında yazılır: izlenen kayıtlar ve hata durumu birbirine karışmaz.
            await using var scope = scopeFactory.CreateAsyncScope();
            var runner = ActivatorUtilities.CreateInstance<StorefrontCatalogSyncRunner>(scope.ServiceProvider);
            results.Add(await runner.RunAsync(target, Math.Max(settings.MaxPages, 1), cancellationToken));
        }

        return results;
    }

    private static bool IsDue(StorefrontCatalogSyncState? state, int intervalMinutes, DateTime now)
    {
        if (state?.LastRunDate is not { } lastRun)
            return true;

        var waitMinutes = state.LastRunStatus == StorefrontCodes.SyncStatuses.Failed
            ? Math.Min(intervalMinutes, FailedRetryMinutes)
            : intervalMinutes;
        return lastRun.AddMinutes(Math.Max(waitMinutes, 1)) <= now;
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

    private async Task<StorefrontCatalogStatusResponse> ToStatusAsync(StorefrontCatalogSyncState? state, Guid companyExtensionId, CancellationToken cancellationToken) => new(
        state?.ProductCount ?? 0,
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
        await imageIndexService.GetStatusAsync(companyExtensionId, cancellationToken));

    private static StorefrontCatalogSyncOptions CopyDefaults(StorefrontCatalogSyncOptions source) => new()
    {
        Enabled = source.Enabled,
        PollSeconds = source.PollSeconds,
        IntervalMinutes = source.IntervalMinutes,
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
                var items = await provider.GetPageAsync(target.CompanyId, page, StorefrontCatalogService.PageSize, cancellationToken);
                var now = DateTime.UtcNow;
                await catalogRepository.UpsertAsync(
                    target.CompanyExtensionId,
                    items.Select(i => ToRow(target, i, now)).ToList(),
                    cancellationToken);
                // Ürün kaydedildikten sonra: görsel taraması yalnız dizindeki ürünlere bakar.
                await imageIndexService.QueueAsync(target, items, cancellationToken);

                if (items.Count < StorefrontCatalogService.PageSize)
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

    private static StorefrontCatalogProduct ToRow(StorefrontCatalogTarget target, StorefrontCatalogProductModel item, DateTime now)
    {
        var priced = item.ActiveVariants.Where(v => v.Price > 0).ToList();
        var available = priced.Where(v => v.IsAvailable).ToList();
        var priceSource = available.Count > 0 ? available : priced;

        return new StorefrontCatalogProduct
        {
            Id = Guid.NewGuid(),
            CompanyId = target.CompanyId,
            CompanyExtensionId = target.CompanyExtensionId,
            ExternalProductId = item.ExternalProductId,
            Name = Truncate(item.Name, 300)!,
            Brand = Truncate(item.Brand, 150),
            Category = Truncate(item.Category, 200),
            ProductUrl = Truncate(item.ProductUrl, 500),
            ImageUrl = Truncate(item.ImageUrl, 500),
            MinPrice = priceSource.Count > 0 ? priceSource.Min(v => v.Price) : null,
            CurrencyCode = priceSource.FirstOrDefault()?.CurrencyCode,
            TotalStock = item.TotalStock,
            MaxVariantStock = item.MaxVariantStock,
            SearchText = StorefrontSearchText.Build(item),
            IsActive = item.IsActive && item.ActiveVariants.Any(),
            LastSyncedDate = now,
            CreatedDate = now,
            UpdatedDate = now,
        };
    }

    private static string? Truncate(string? value, int maxLength)
        => string.IsNullOrEmpty(value) ? value : value.Length <= maxLength ? value : value[..maxLength];
}
