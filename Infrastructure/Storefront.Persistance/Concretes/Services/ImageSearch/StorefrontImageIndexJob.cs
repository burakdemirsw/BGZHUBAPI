using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.ImageSearch;

/// <summary>
/// Ürün görsellerini resimle arama için tarayan zamanlanmış iş (dbo.BackgroundJobs: STOREFRONT_IMAGE_INDEX). Sırayı ürün
/// senkronu doldurur; sunucuda model dosyası ya da Qdrant bağlantısı yoksa iş bir şey yapmadan biter. Yalnız stoktaki ürünler
/// taranır; eklentinin sırası bitince iş, ürünleri yeniden yazılana (webhook, elle güncelleme) kadar o eklentiye ucuz bir
/// "değişiklik var mı" okumasıyla bakar (<see cref="StorefrontImageIndexService"/>).
/// </summary>
public sealed class StorefrontImageIndexJob(
    IStorefrontImageIndexService imageIndexService,
    IOptions<StorefrontImageIndexOptions> options) : IScheduledJob
{
    private readonly StorefrontImageIndexOptions _defaults = options.Value;

    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.StorefrontImageIndex,
        "Web Sitesi AI Asistanı ürün görselleri",
        "Ürün görsellerini müşterinin gönderdiği fotoğrafla ürün bulunabilsin diye tarar (takip: dbo.StorefrontCatalogImages).",
        _defaults.Enabled,
        _defaults.PollSeconds,
        null,
        // Büyük katalogda ilk tarama uzun sürer; kilit bir saat tutulur.
        3600,
        [
            BackgroundJobSettingSeed.Int(nameof(StorefrontImageIndexOptions.MaxImagesPerRun), "Bir çalışmada en fazla görsel", "Kalan görseller sonraki çalışmada taranır.", _defaults.MaxImagesPerRun, 50, 20000),
            BackgroundJobSettingSeed.Int(nameof(StorefrontImageIndexOptions.Parallelism), "Aynı anda indirilen görsel", "Yüksek değer taramayı hızlandırır, sunucuyu daha çok yorar.", _defaults.Parallelism, 1, 16)
        ]);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
        => await imageIndexService.IndexPendingAsync(cancellationToken);
}
