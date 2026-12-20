using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.ItemTransfer;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Persistance.Concretes.Services.OrderImport;
using Wms.Persistance.Concretes.Services.Transfers;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.ItemImport
{
    /// <summary>
    /// Ürün Aktarımları ekranı: ürünlerin son aktarımı (dbo.WmsItemTransfers, <see cref="WmsItemTransferRecorder"/> yazar) ve aktarım
    /// servisinin mağaza başına çalışmaları (dbo.WmsItemTransferRuns, <see cref="WmsItemSyncJob"/> yazar). Yalnız okur.
    /// </summary>
    public sealed class WmsItemTransferService(WmsDbContext context, WmsSourceStoreReader storeReader) : IWmsItemTransferService
    {
        private const int MaxPageSize = 100;

        /// <inheritdoc />
        public async Task<WmsItemTransferSummary> GetSummaryAsync(WmsItemTransferSummaryRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            var stores = await storeReader.GetAsync(WmsItemSyncJob.SiteProviders, request.CompanyId, cancellationToken);
            var states = await context.Set<WmsSyncState>().AsNoTracking()
                .Where(s => s.CompanyId == request.CompanyId && s.EntityType == (byte)WmsIntegrationEntityType.Product)
                .ToListAsync(cancellationToken);

            // Ürün sonuçları sağlayıcıya göre tutulur: aynı sitenin birden çok hesabı tek satırda, açık olan hesabın durumuyla gösterilir.
            var items = stores
                .GroupBy(s => s.ProviderCode)
                .Select(group =>
                {
                    var store = group.First();
                    var ids = group.Select(s => s.CompanyExtensionId).ToHashSet();
                    var state = states
                        .Where(s => ids.Contains(s.CompanyExtensionId))
                        .OrderByDescending(s => s.IsEnabled)
                        .ThenByDescending(s => s.LastRunDate)
                        .FirstOrDefault();
                    return new WmsItemTransferStore(
                        store.ProviderCode,
                        store.Name,
                        store.PhotoUrl,
                        state?.IsEnabled == true,
                        WmsTransferService.ModeName(state),
                        state?.LastSyncedDate is not null,
                        state?.LastRunDate,
                        state?.LastRunStatus,
                        state?.LastErrorMessage);
                })
                .ToList();

            return new WmsItemTransferSummary(items);
        }

        /// <inheritdoc />
        public async Task<WmsItemTransferPage> GetPagedAsync(WmsItemTransferQuery query, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(query);

            var page = Math.Max(1, query.Page);
            var pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);

            var rows = context.Set<WmsItemTransfer>().AsNoTracking().Where(x => x.CompanyId == query.CompanyId);
            if (Provider(query.SourceProvider) is { } provider)
                rows = rows.Where(x => x.SourceProvider == provider);
            if (query.StartDate is { } startDate)
                rows = rows.Where(x => x.LastAttemptDate >= startDate);
            if (query.EndDate is { } endDate)
                rows = rows.Where(x => x.LastAttemptDate < endDate);
            if (WmsImportText.Trim(query.Search) is { } search)
            {
                rows = rows.Where(x => (x.ItemCode != null && x.ItemCode.Contains(search))
                    || (x.ProductName != null && x.ProductName.Contains(search))
                    || x.ExternalProductId.Contains(search));
            }

            // Özet kutuları durum süzgecinden önce sayılır: kutuya basınca öbür durumların sayısı kaybolmaz.
            var counts = await rows
                .GroupBy(x => x.StatusCode)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Status, x => x.Count, cancellationToken);

            if (query.StatusCode is { } statusCode)
                rows = rows.Where(x => x.StatusCode == statusCode);

            var totalCount = await rows.CountAsync(cancellationToken);
            var items = await rows
                .OrderByDescending(x => x.LastAttemptDate)
                .ThenBy(x => x.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            // Ürün detayına bağlantı: ürün kodu katalogda olan satırların ürün kimliği.
            var codes = items.Select(i => i.ItemCode).OfType<string>().Distinct().ToList();
            var itemIds = codes.Count == 0
                ? new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                : (await context.Set<WmsItem>().AsNoTracking()
                        .Where(i => i.CompanyId == query.CompanyId && codes.Contains(i.ItemCode))
                        .Select(i => new { i.ItemCode, i.Id })
                        .ToListAsync(cancellationToken))
                    .GroupBy(i => i.ItemCode, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);

            return new WmsItemTransferPage(
                page,
                pageSize,
                totalCount,
                new WmsItemTransferCounts(
                    counts.GetValueOrDefault((byte)WmsItemTransferStatus.Succeeded),
                    counts.GetValueOrDefault((byte)WmsItemTransferStatus.Warning),
                    counts.GetValueOrDefault((byte)WmsItemTransferStatus.Failed)),
                items.Select(x => new WmsItemTransferResponse(
                        x.Id,
                        x.SourceProvider,
                        x.ExternalProductId,
                        x.ItemCode,
                        x.ItemCode is not null && itemIds.TryGetValue(x.ItemCode, out var itemId) ? itemId : null,
                        x.ProductName,
                        x.StatusCode,
                        x.Message,
                        x.IsCreated,
                        x.VariantCount,
                        x.CreatedVariantCount,
                        x.CreatedBarcodeCount,
                        x.AttemptCount,
                        x.FailCount,
                        x.LastAttemptDate,
                        x.LastSuccessDate))
                    .ToList());
        }

        /// <inheritdoc />
        public async Task<WmsItemTransferRunPage> GetRunsAsync(WmsItemTransferRunQuery query, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(query);

            var page = Math.Max(1, query.Page);
            var pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);

            var runs = context.Set<WmsItemTransferRun>().AsNoTracking().Where(x => x.CompanyId == query.CompanyId);
            if (Provider(query.SourceProvider) is { } provider)
                runs = runs.Where(x => x.SourceProvider == provider);
            if (query.StatusCode is { } statusCode)
                runs = runs.Where(x => x.StatusCode == statusCode);
            if (query.StartDate is { } startDate)
                runs = runs.Where(x => x.StartedDate >= startDate);
            if (query.EndDate is { } endDate)
                runs = runs.Where(x => x.StartedDate < endDate);

            var totalCount = await runs.CountAsync(cancellationToken);
            var items = await runs
                .OrderByDescending(x => x.StartedDate)
                .ThenBy(x => x.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new WmsItemTransferRunResponse(
                    x.Id,
                    x.SourceProvider,
                    x.RunTypeCode,
                    x.StartedDate,
                    x.FinishedDate,
                    x.FetchedCount,
                    x.CreatedCount,
                    x.UpdatedCount,
                    x.WarningCount,
                    x.FailedCount,
                    x.StatusCode,
                    x.ErrorMessage))
                .ToListAsync(cancellationToken);

            return new WmsItemTransferRunPage(page, pageSize, totalCount, items);
        }

        private static string? Provider(string? code)
            => WmsImportText.Trim(code) is { } raw ? WmsImportText.NormalizeProvider(raw) : null;
    }
}
