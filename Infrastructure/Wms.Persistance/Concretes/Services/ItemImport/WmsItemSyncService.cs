using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Wms.Application.DTOs.ItemImport;
using Wms.Application.Services;
using Wms.Domain.Exceptions;
using Wms.Persistance.Concretes.Services.OrderImport;

namespace Wms.Persistance.Concretes.Services.ItemImport
{
    /// <summary>
    /// Ürün kartlarını sağlayıcıdan adaptörle çeker ve <see cref="IWmsItemImportService"/> ile aktarır.
    /// Her kart kendi transaction'ında yazılır; bir kartın hatası sonuçta <c>IsFailed</c> olarak döner, diğerleri devam eder.
    /// Sağlayıcı sorgusu patlarsa istek hatayla biter (henüz hiçbir kart yazılmamış ya da yazılanlar kalıcıdır).
    /// </summary>
    public sealed class WmsItemSyncService : IWmsItemSyncService
    {
        private const int DefaultMaxItems = 500;
        private const int MaxItemsLimit = 5000;

        private readonly IWmsItemImportService _importService;
        private readonly IWmsSystemUserProvider _systemUserProvider;
        private readonly IReadOnlyDictionary<string, IWmsItemSourceAdapter> _adapters;
        private readonly ILogger<WmsItemSyncService> _logger;

        public WmsItemSyncService(
            IWmsItemImportService importService,
            IWmsSystemUserProvider systemUserProvider,
            IEnumerable<IWmsItemSourceAdapter> adapters,
            ILogger<WmsItemSyncService> logger)
        {
            _importService = importService;
            _systemUserProvider = systemUserProvider;
            _adapters = adapters.ToDictionary(a => WmsImportText.NormalizeProvider(a.ProviderCode));
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<WmsItemImportBatchResult> ImportByProductCodeAsync(WmsImportItemByProductCodeRequest request, Guid? userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var adapter = ResolveAdapter(request.ProviderCode);
            var productCode = WmsImportText.Trim(request.ProductCode)
                ?? throw WmsErrors.ItemImportInvalidRequest("ProductCode zorunludur.");

            var items = await adapter.FetchByProductCodeAsync(request.CompanyId, productCode, cancellationToken);
            if (items.Count == 0)
                throw WmsErrors.ItemImportItemNotFound(adapter.ProviderCode, productCode);

            var ownerId = await _systemUserProvider.ResolveAsync(userId, cancellationToken);
            var results = await ImportRangeAsync(request.CompanyId, items, request.IsUpdateExisting, ownerId, cancellationToken);
            return BuildBatchResult(adapter.ProviderCode, items.Count, results, hasMore: false);
        }

        /// <inheritdoc />
        public async Task<WmsItemImportBatchResult> ImportByProductIdAsync(WmsImportItemByProductIdRequest request, Guid? userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var adapter = ResolveAdapter(request.ProviderCode);
            var productId = WmsImportText.Trim(request.ProductId)
                ?? throw WmsErrors.ItemImportInvalidRequest("ProductId zorunludur.");

            var items = await adapter.FetchByProductIdAsync(request.CompanyId, productId, cancellationToken);
            if (items.Count == 0)
                return BuildBatchResult(adapter.ProviderCode, 0, [], hasMore: false);

            var ownerId = await _systemUserProvider.ResolveAsync(userId, cancellationToken);
            var results = await ImportRangeAsync(request.CompanyId, items, request.IsUpdateExisting, ownerId, cancellationToken);
            return BuildBatchResult(adapter.ProviderCode, items.Count, results, hasMore: false);
        }

        /// <inheritdoc />
        public async Task<WmsItemImportBatchResult> ImportByBarcodeAsync(WmsImportItemByBarcodeRequest request, Guid? userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var adapter = ResolveAdapter(request.ProviderCode);
            var barcode = WmsImportText.Trim(request.Barcode)
                ?? throw WmsErrors.ItemImportInvalidRequest("Barcode zorunludur.");

            var items = await adapter.FetchByBarcodeAsync(request.CompanyId, barcode, cancellationToken);
            if (items.Count == 0)
                throw WmsErrors.ItemImportItemNotFound(adapter.ProviderCode, barcode);

            var ownerId = await _systemUserProvider.ResolveAsync(userId, cancellationToken);
            var results = await ImportRangeAsync(request.CompanyId, items, request.IsUpdateExisting, ownerId, cancellationToken);
            return BuildBatchResult(adapter.ProviderCode, items.Count, results, hasMore: false);
        }

        /// <inheritdoc />
        public async Task<WmsItemImportBatchResult> ImportByDateRangeAsync(WmsImportItemsByDateRangeRequest request, Guid? userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var adapter = ResolveAdapter(request.ProviderCode);

            if (request.StartDate > request.EndDate)
                throw WmsErrors.ItemImportInvalidRequest("StartDate, EndDate değerinden büyük olamaz.");

            var maxItems = Math.Clamp(request.MaxItems ?? DefaultMaxItems, 1, MaxItemsLimit);
            var ownerId = await _systemUserProvider.ResolveAsync(userId, cancellationToken);

            var results = new List<WmsItemImportResult>();
            var fetchedCount = 0;
            var hasMore = false;

            // Sağlayıcının tarih sınırı varsa (Hepsiburada 31 gün) aralık parçalara bölünür, her parça sayfa sayfa taranır.
            var windows = SplitRange(request.StartDate, request.EndDate, adapter.MaxDateRange).ToList();
            for (var i = 0; i < windows.Count && !hasMore; i++)
            {
                var hasMorePages = true;
                for (var page = 1; hasMorePages && !hasMore; page++)
                {
                    var sourcePage = await adapter.FetchByDateRangeAsync(request.CompanyId, windows[i].Start, windows[i].End, request.DateField, page, cancellationToken);
                    var items = sourcePage.Items.Take(maxItems - fetchedCount).ToList();

                    fetchedCount += items.Count;
                    results.AddRange(await ImportRangeAsync(request.CompanyId, items, request.IsUpdateExisting, ownerId, cancellationToken));

                    hasMorePages = sourcePage.HasMore && sourcePage.Items.Count > 0;

                    // Sınıra ulaşıldığında taranmamış sayfa, kesilen ürün veya parça kaldıysa devamı vardır.
                    if (fetchedCount >= maxItems)
                    {
                        hasMore = hasMorePages || items.Count < sourcePage.Items.Count || i < windows.Count - 1;
                        break;
                    }
                }

                if (fetchedCount >= maxItems)
                    break;
            }

            return BuildBatchResult(adapter.ProviderCode, fetchedCount, results, hasMore);
        }

        /// <inheritdoc />
        public async Task<WmsItemCatalogImportResult> ImportCatalogAsync(WmsImportItemCatalogRequest request, Guid? userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var adapter = ResolveAdapter(request.ProviderCode);
            var maxItems = Math.Clamp(request.MaxItems, 1, MaxItemsLimit);
            var ownerId = await _systemUserProvider.ResolveAsync(userId, cancellationToken);

            var results = new List<WmsItemImportResult>();
            var fetchedCount = 0;
            for (var page = Math.Max(1, request.StartPage); ; page++)
            {
                var sourcePage = await adapter.FetchCatalogPageAsync(request.CompanyId, request.Until, page, cancellationToken);
                fetchedCount += sourcePage.Items.Count;
                results.AddRange(await ImportRangeAsync(request.CompanyId, sourcePage.Items, isUpdateExisting: true, ownerId, cancellationToken));

                if (!sourcePage.HasMore || sourcePage.Items.Count == 0)
                    return new WmsItemCatalogImportResult(BuildBatchResult(adapter.ProviderCode, fetchedCount, results, hasMore: false), null);
                if (fetchedCount >= maxItems)
                    return new WmsItemCatalogImportResult(BuildBatchResult(adapter.ProviderCode, fetchedCount, results, hasMore: true), page + 1);
            }
        }

        /// <inheritdoc />
        public async Task<WmsItemImportBatchResult> ImportChangedAsync(WmsImportChangedItemsRequest request, Guid? userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            var changed = await ImportByDateRangeAsync(ToRange(WmsItemSourceDateField.Modified), userId, cancellationToken);
            if (changed.HasMore || ResolveAdapter(request.ProviderCode).IsNewItemInModifiedRange)
                return changed;

            var added = await ImportByDateRangeAsync(ToRange(WmsItemSourceDateField.Created), userId, cancellationToken);
            return BuildBatchResult(changed.SourceProvider, changed.FetchedCount + added.FetchedCount, [.. changed.Items, .. added.Items], added.HasMore);

            WmsImportItemsByDateRangeRequest ToRange(WmsItemSourceDateField field)
                => new(request.CompanyId, request.ProviderCode, request.StartDate, request.EndDate, field, request.MaxItems);
        }

        private static IEnumerable<(DateTime Start, DateTime End)> SplitRange(DateTime start, DateTime end, TimeSpan? maxRange)
        {
            if (maxRange is not { } window || window <= TimeSpan.Zero || end - start <= window)
            {
                yield return (start, end);
                yield break;
            }

            for (var windowStart = start; windowStart < end; windowStart += window)
                yield return (windowStart, windowStart + window < end ? windowStart + window : end);
        }

        private IWmsItemSourceAdapter ResolveAdapter(string? providerCode)
        {
            var provider = WmsImportText.Trim(providerCode) is { } raw
                ? WmsImportText.NormalizeProvider(raw)
                : throw WmsErrors.ItemImportInvalidRequest("ProviderCode zorunludur.");

            return _adapters.TryGetValue(provider, out var adapter)
                ? adapter
                : throw WmsErrors.ItemImportProviderNotSupported(provider);
        }

        private async Task<List<WmsItemImportResult>> ImportRangeAsync(Guid companyId, IReadOnlyList<WmsItemImportRequest> items,
            bool isUpdateExisting, Guid ownerId, CancellationToken cancellationToken)
        {
            var results = new List<WmsItemImportResult>(items.Count);
            foreach (var item in items)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    results.Add(await _importService.ImportAsync(companyId, item with { IsUpdateExisting = isUpdateExisting }, ownerId, cancellationToken));
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // Hata ayrıntısı import servisinde işlem günlüğüne yazıldı; burada yalnızca sonuca eklenir.
                    _logger.LogWarning(ex, "WMS ürün kartı aktarılamadı. Company={CompanyId}, Provider={Provider}, Key={Key}",
                        companyId, item.SourceProvider, item.ExternalProductId);
                    results.Add(new WmsItemImportResult(item.SourceProvider, item.ExternalProductId, null, false, true, 0, 0, 0, ex.Message, []));
                }
            }

            return results;
        }

        private static WmsItemImportBatchResult BuildBatchResult(string provider, int fetchedCount, List<WmsItemImportResult> results, bool hasMore) =>
            new(
                provider,
                fetchedCount,
                results.Count(r => r.IsCreated),
                results.Count(r => !r.IsCreated && !r.IsFailed),
                results.Count(r => r.IsFailed),
                hasMore,
                results);
    }
}
