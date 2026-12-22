using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Catalog;

/// <summary>Bir ürünün taranacak görselleri, sitedeki sırasıyla.</summary>
public sealed record StorefrontProductImages(string ExternalProductId, IReadOnlyList<StorefrontProductImage> Images);

/// <summary>Taranacak görsel. SmallUrl aynı görselin sitedeki küçük kopyasıdır; varsa tarama onu indirir.</summary>
public sealed record StorefrontProductImage(string Url, string? SmallUrl);

/// <summary>
/// Görsel taramasını etkileyen değişikliklerin izi (eklenti başına): ürünlerin son yazılma zamanı ve sayısı, asistan ayarının son
/// kaydı. Ürün senkronu (webhook, elle güncelleme, zamanlı tam tarama) ürünü her yazışında zamanı günceller; iz aynı kaldıysa
/// taranacak ya da silinecek yeni görsel yoktur.
/// </summary>
public sealed record StorefrontImageChangeMarker(DateTime? ProductsUpdatedDate, int ProductCount, DateTime? WidgetUpdatedDate);

/// <summary>Resimle / benzerlikle bulunan ürün. Similarity 0-1 arasıdır; 1 aynı görseldir.</summary>
public sealed record StorefrontImageSearchHit(StorefrontCatalogSearchHit Product, float Similarity);

/// <summary>
/// Resimle aramanın durumu (panel). IsEnabled: sunucuda model dosyası ve Qdrant bağlantısı tanımlı; değilse sohbette fotoğraf
/// düğmesi görünmez ve görseller taranmaz. FailedCount: defalarca denenip okunamayan görseller. IsJobEnabled: tarama işi
/// (STOREFRONT_IMAGE_INDEX) açık; HasJobError: işin son çalışması hata aldı (ayrıntısı Arka Plan Servisleri'ndedir).
/// </summary>
public sealed record StorefrontImageIndexStatusResponse(
    bool IsEnabled,
    int TotalCount,
    int IndexedCount,
    int PendingCount,
    int FailedCount,
    DateTime? LastIndexedDate,
    bool IsJobEnabled = true,
    bool HasJobError = false);

/// <summary>
/// Ürün görseli tarama görevinin ayarları; appsettings → "StorefrontImageIndex" ilk değerdir, sonrası
/// BackgroundJobSettings'ten okunur.
/// </summary>
public sealed class StorefrontImageIndexOptions
{
    public const string SectionName = "StorefrontImageIndex";

    /// <summary>Görev çalışsın mı (ilk değer; sonrası BackgroundJobs.IsEnabled).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Görevin bekleyen görselleri kontrol etme aralığı (saniye).</summary>
    public int PollSeconds { get; set; } = 120;

    /// <summary>Bir çalışmada taranacak en fazla görsel; kalanı sonraki çalışmada sürer.</summary>
    public int MaxImagesPerRun { get; set; } = 2000;

    /// <summary>Aynı anda indirilen görsel sayısı.</summary>
    public int Parallelism { get; set; } = 4;
}
