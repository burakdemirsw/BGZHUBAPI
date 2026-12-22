using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.BackgroundJobs;
using Application.Services;
using Application.Services.BackgroundJobs;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.ImageSearch;

/// <inheritdoc />
public class StorefrontImageIndexService(
    IStorefrontCatalogImageRepository imageRepository,
    IEmbeddingService embeddingService,
    IImageVectorStore vectorStore,
    IHttpClientFactory httpClientFactory,
    IEnumerable<IStorefrontCatalogProvider> providers,
    IBackgroundJobService backgroundJobService,
    ISubscriptionServiceGate serviceGate,
    IOptions<StorefrontImageIndexOptions> options,
    ILogger<StorefrontImageIndexService> logger) : IStorefrontImageIndexService
{
    /// <summary>Görsel indirme istemcisi (zaman aşımı ve boyut sınırı kayıtta verilir).</summary>
    public const string HttpClientName = "StorefrontCatalogImages";

    /// <summary>
    /// Üründe taranan en fazla görsel. Ürünün bütün görselleri taranır (ziyaretçinin fotoğrafı arkadan, yandan ya da
    /// başka renkten çekilmiş olabilir); sınır yalnız olağan dışı sayıda görseli olan kayıt içindir.
    /// </summary>
    private const int MaxProductImages = 20;
    private const int MaxUrlLength = 500;
    private const int MaxErrorLength = 500;
    private const int BatchSize = 48;

    /// <summary>
    /// Bir istekte silinen vektör. Silme indirme / çevirme istemediği için büyük partiyle yapılır: stoğu biten çok ürünün
    /// (kural ilk açıldığında on binlerce görsel) vektörleri tek çalışmada silinir.
    /// </summary>
    private const int ObsoleteBatchSize = 500;

    /// <summary>
    /// Sırası biten eklentilerin o anki değişiklik izi (bellekte, uygulama boyunca). Yalnız stoktaki ürünlerin görselleri taranır;
    /// ilk tarama bitince eklenti, ürünleri yeniden yazılana (webhook, elle güncelleme, zamanlı tam tarama) ya da asistan ayarı
    /// kaydedilene kadar taranmaz (kullanıcı kararı, 2026-12-22). Uygulama yeniden başlayınca ilk tur her eklentiye bir kez bakar.
    /// </summary>
    private static readonly ConcurrentDictionary<Guid, StorefrontImageChangeMarker> CompletedMarkers = new();

    private bool IsEnabled => vectorStore.IsConfigured && embeddingService.IsAvailable;

    /// <inheritdoc />
    public Task QueueAsync(StorefrontCatalogTarget target, IReadOnlyList<StorefrontCatalogProductModel> products, CancellationToken cancellationToken = default)
    {
        var provider = providers.FirstOrDefault(p => string.Equals(p.ProviderCode, target.ProviderCode, StringComparison.OrdinalIgnoreCase));
        return imageRepository.SyncAsync(
            target.CompanyId,
            target.CompanyExtensionId,
            // Satışta olmayan ürünün görsel listesi tutulmaz. Stokta olmayanınki tutulur ama (firma asistan ayarında açmadıysa)
            // taranmaz (StorefrontImageRules.IsScannedProduct): stoğa girince ya da ayar açılınca hemen taranır. Satıştan kalkan
            // ya da artık taranmayan ürünün taranmış görsellerini görev siler.
            products.Where(p => p.IsActive && p.ActiveVariants.Any())
                .Select(p => new StorefrontProductImages(p.ExternalProductId, SelectImages(p, provider)))
                .ToList(),
            cancellationToken);
    }

    /// <inheritdoc />
    public async Task<int> IndexPendingAsync(CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
            return 0;

        var settings = await backgroundJobService.BindSettingsAsync(
            BackgroundJobCodes.StorefrontImageIndex, CopyDefaults(options.Value), cancellationToken);
        var remaining = Math.Max(settings.MaxImagesPerRun, 1);
        var indexed = 0;

        var stoppedCompanyIds = await serviceGate.GetStoppedCompanyIdsAsync(AppCodes.StorefrontAssistant, cancellationToken);
        foreach (var extensionId in await imageRepository.GetExtensionsAsync(stoppedCompanyIds, cancellationToken))
        {
            var collection = StorefrontImageRules.CollectionName(extensionId, embeddingService.ModelVersion);
            var wasReset = false;
            if (await vectorStore.EnsureCollectionAsync(collection, embeddingService.EmbeddingDimension, cancellationToken))
            {
                // Vektörler Qdrant'ta, durumları veritabanındadır: Qdrant taşındıysa ya da verisi silindiyse hepsi yeniden taranır.
                var resetCount = await imageRepository.ResetIndexedAsync(extensionId, cancellationToken);
                wasReset = resetCount > 0;
                if (wasReset)
                    logger.LogWarning("Qdrant koleksiyonu boş bulundu, {Count} görsel yeniden sıraya alındı. Extension={ExtensionId}", resetCount, extensionId);
            }

            // Değişiklik var mı: önceki tur bu eklentide taranacak görsel bırakmadıysa ve o günden beri ürün ya da asistan ayarı
            // yazılmadıysa yapılacak iş yoktur; ağır sorgular (sıradaki / silinecek görseller) çalıştırılmaz.
            var marker = await imageRepository.GetChangeMarkerAsync(extensionId, cancellationToken);
            if (!wasReset && CompletedMarkers.TryGetValue(extensionId, out var completed) && completed == marker)
                continue;

            await RemoveObsoleteAsync(extensionId, collection, cancellationToken);

            var isDrained = false;
            while (remaining > 0)
            {
                var take = Math.Min(BatchSize, remaining);
                var images = await imageRepository.GetPendingAsync(extensionId, embeddingService.ModelVersion, take, cancellationToken);
                if (images.Count == 0)
                {
                    isDrained = true;
                    break;
                }

                var succeeded = await IndexBatchAsync(images, collection, Math.Max(settings.Parallelism, 1), cancellationToken);
                indexed += succeeded;
                remaining -= images.Count;

                // Hiçbiri okunamadıysa sorun görsellerde değil sitededir: kalanların deneme hakkı tüketilmez.
                if (succeeded == 0 && images.Count == BatchSize)
                {
                    logger.LogWarning("Ürün görselleri okunamıyor, tarama sonraki çalışmaya bırakıldı. Extension={ExtensionId}, Error={Error}",
                        extensionId, images[0].LastErrorMessage);
                    break;
                }

                if (images.Count < take)
                {
                    isDrained = true;
                    break;
                }
            }

            // Sıra bittiyse iz saklanır: sonraki turlar ürün değişene kadar bu eklentiyi atlar. Sıra bitmediyse (çalışma sınırı,
            // site cevap vermiyor) iz saklanmaz, sonraki tur kaldığı yerden sürer. Tur sırasında gelen değişiklik izi büyüttüğünden
            // kaçmaz.
            if (isDrained)
                CompletedMarkers[extensionId] = marker;
            else
                CompletedMarkers.TryRemove(extensionId, out _);
        }

        return indexed;
    }

    /// <inheritdoc />
    public async Task<StorefrontImageIndexStatusResponse> GetStatusAsync(Guid companyExtensionId, CancellationToken cancellationToken = default)
    {
        var status = await imageRepository.GetStatusAsync(companyExtensionId, embeddingService.ModelVersion, IsEnabled, cancellationToken);
        if (!status.IsEnabled)
            return status;

        // Bekleyen görsel olması taramanın sürdüğünü göstermez: iş kapatılmış ya da hata alıyor olabilir.
        var job = await backgroundJobService.GetByCodeAsync(BackgroundJobCodes.StorefrontImageIndex, cancellationToken);
        return status with { IsJobEnabled = job.IsEnabled, HasJobError = job.LastRunStatus == (byte)BackgroundJobRunStatus.Error };
    }

    /// <inheritdoc />
    public IQueryable<StorefrontCatalogProduct> WhereImageState(IQueryable<StorefrontCatalogProduct> products, string state)
        => imageRepository.WhereImageState(products, state, embeddingService.ModelVersion);

    /// <inheritdoc />
    public async Task<StorefrontProductImageCountsResponse> CountByImageStateAsync(IQueryable<StorefrontCatalogProduct> products, CancellationToken cancellationToken = default)
    {
        var indexed = await WhereImageState(products, StorefrontProductImageStates.Indexed).CountAsync(cancellationToken);
        var pending = await WhereImageState(products, StorefrontProductImageStates.Pending).CountAsync(cancellationToken);
        var failed = await WhereImageState(products, StorefrontProductImageStates.Failed).CountAsync(cancellationToken);
        var none = await WhereImageState(products, StorefrontProductImageStates.None).CountAsync(cancellationToken);
        return new StorefrontProductImageCountsResponse(indexed, pending, failed, none);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, StorefrontProductImageScanResponse>> GetProductScansAsync(
        Guid companyExtensionId, IReadOnlyCollection<string> externalProductIds, CancellationToken cancellationToken = default)
        => await imageRepository.GetProductScansAsync(companyExtensionId, externalProductIds, embeddingService.ModelVersion, cancellationToken);

    private async Task<int> IndexBatchAsync(List<StorefrontCatalogImage> images, string collection, int parallelism, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(HttpClientName);
        var vectors = new ConcurrentDictionary<Guid, float[]>();
        var errors = new ConcurrentDictionary<Guid, string>();

        await Parallel.ForEachAsync(
            images,
            new ParallelOptions { MaxDegreeOfParallelism = parallelism, CancellationToken = cancellationToken },
            async (image, token) =>
            {
                try
                {
                    var data = await StorefrontImageDownloader.DownloadAsync(client, image, token);
                    vectors[image.Id] = await embeddingService.GenerateEmbeddingFromBytesAsync(data, token);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // Tek görselin hatası taramayı durdurmaz; görsel daha sonra yeniden denenir.
                    errors[image.Id] = ex.Message;
                }
            });

        await vectorStore.UpsertAsync(
            collection,
            images.Where(i => vectors.ContainsKey(i.Id)).Select(i => new ImageVectorPoint(i.Id, i.ExternalProductId, vectors[i.Id])).ToList(),
            cancellationToken);

        var now = DateTime.UtcNow;
        foreach (var image in images)
        {
            image.UpdatedDate = now;
            if (vectors.ContainsKey(image.Id))
            {
                image.StatusCode = StorefrontCodes.ImageStatuses.Indexed;
                image.ModelVersion = embeddingService.ModelVersion;
                image.IndexedDate = now;
                image.AttemptCount = 0;
                image.NextAttemptDate = null;
                image.LastErrorMessage = null;
                continue;
            }

            var error = errors.GetValueOrDefault(image.Id, string.Empty);
            image.StatusCode = StorefrontCodes.ImageStatuses.Failed;
            image.AttemptCount++;
            image.NextAttemptDate = StorefrontImageRules.NextAttempt(image.AttemptCount, now);
            image.LastErrorMessage = error.Length <= MaxErrorLength ? error : error[..MaxErrorLength];
        }

        await imageRepository.SaveAsync(null, cancellationToken);
        return vectors.Count;
    }

    private async Task RemoveObsoleteAsync(Guid extensionId, string collection, CancellationToken cancellationToken)
    {
        while (await imageRepository.GetObsoleteAsync(extensionId, ObsoleteBatchSize, cancellationToken) is { Count: > 0 } images)
        {
            await vectorStore.DeleteAsync(collection, images.Select(i => i.Id).ToList(), cancellationToken);

            // Satıştan kalkan ya da stoğu biten ürünün satırı kalır: ürün yeniden satışa / stoğa girerse görselleri tekrar
            // sıraya girmiş olur.
            var now = DateTime.UtcNow;
            foreach (var image in images.Where(i => i.StatusCode == StorefrontCodes.ImageStatuses.Indexed))
            {
                image.StatusCode = StorefrontCodes.ImageStatuses.Pending;
                image.IndexedDate = null;
                image.UpdatedDate = now;
            }
            await imageRepository.SaveAsync(
                images.Where(i => i.StatusCode == StorefrontCodes.ImageStatuses.Removed).ToList(), cancellationToken);
        }
    }

    private static List<StorefrontProductImage> SelectImages(StorefrontCatalogProductModel product, IStorefrontCatalogProvider? provider)
        => product.ImageUrls
            .Concat(product.ActiveVariants.Select(v => v.ImageUrl).OfType<string>())
            .Where(IsDownloadable)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxProductImages)
            .Select(url => new StorefrontProductImage(url, SmallUrl(url, provider)))
            .ToList();

    private static string? SmallUrl(string url, IStorefrontCatalogProvider? provider)
    {
        var small = provider?.GetSmallImageUrl(url);
        return small is not null && small != url && IsDownloadable(small) ? small : null;
    }

    private static bool IsDownloadable(string url)
        => url.Length <= MaxUrlLength && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";

    private static StorefrontImageIndexOptions CopyDefaults(StorefrontImageIndexOptions source) => new()
    {
        Enabled = source.Enabled,
        PollSeconds = source.PollSeconds,
        MaxImagesPerRun = source.MaxImagesPerRun,
        Parallelism = source.Parallelism,
    };
}
