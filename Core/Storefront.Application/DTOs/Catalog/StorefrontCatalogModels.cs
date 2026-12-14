using System;
using System.Collections.Generic;
using System.Linq;

namespace Storefront.Application.DTOs.Catalog;

/// <summary>
/// E-ticaret sitesinden okunan ürün (platformdan bağımsız biçim). Fiyatlar KDV dahildir.
/// <see cref="ImageUrls"/> sitedeki sırasıyla ürünün görselleridir.
/// </summary>
public sealed record StorefrontCatalogProductModel(
    string ExternalProductId,
    string Name,
    string? Brand,
    string? Category,
    string? ProductUrl,
    IReadOnlyList<string> ImageUrls,
    bool IsActive,
    IReadOnlyList<StorefrontCatalogVariantModel> Variants)
{
    /// <summary>Ana görsel (ilk görsel).</summary>
    public string? ImageUrl => ImageUrls.Count > 0 ? ImageUrls[0] : null;

    /// <summary>Sitedeki ürün açıklaması (HTML). Yalnız tek ürün okunurken dolar; dizin senkronunda boştur.</summary>
    public string? DescriptionHtml { get; init; }

    /// <summary>Satışta olan varyantlar.</summary>
    public IEnumerable<StorefrontCatalogVariantModel> ActiveVariants => Variants.Where(v => v.IsActive);

    /// <summary>Ürün satışta ve en az bir varyantı stokta mı.</summary>
    public bool IsInStock => IsActive && Variants.Any(v => v.IsAvailable);

    public int TotalStock => ActiveVariants.Sum(v => Math.Max(v.StockQuantity, 0));

    /// <summary>Stoğu en yüksek satıştaki varyantın stoğu; stoksuz da satılan varyant hep satılabilir sayılır.</summary>
    public int MaxVariantStock => ActiveVariants.Select(v => v.SellableQuantity).DefaultIfEmpty(0).Max();

    /// <summary>Stoklardan kritik stok düşülmüş hâli: her varyantta yalnız satılabilir adet kalır.</summary>
    public StorefrontCatalogProductModel WithCriticalStock(int criticalStock)
        => criticalStock <= 0
            ? this
            : this with { Variants = Variants.Select(v => v with { StockQuantity = Math.Max(v.StockQuantity - criticalStock, 0) }).ToList() };
}

/// <summary>
/// Ürünün satılan kalemi (beden / renk). <see cref="Label"/> özellik değerlerinden üretilir (örn. "Siyah / M").
/// <see cref="ListPrice"/> indirim varsa üstü çizili gösterilen fiyattır.
/// </summary>
public sealed record StorefrontCatalogVariantModel(
    string ExternalVariantId,
    string? StockCode,
    string? Barcode,
    string Label,
    decimal Price,
    decimal? ListPrice,
    decimal VatRate,
    string CurrencyCode,
    int StockQuantity,
    bool IsActive,
    string? ImageUrl,
    IReadOnlyList<string> Barcodes)
{
    /// <summary>Site bu varyantı stoğu bitse de satar (ikas: "stok yokken satmaya devam et").</summary>
    public bool SellsWithoutStock { get; init; }

    public bool IsAvailable => IsActive && (StockQuantity > 0 || SellsWithoutStock) && Price > 0;

    /// <summary>Sepete eklenebilecek en çok adet; stoğu bitince de satılan varyantta sınır yoktur.</summary>
    public int SellableQuantity => SellsWithoutStock ? int.MaxValue : Math.Max(StockQuantity, 0);
}

/// <summary>Sağlayıcıdan okunan ürün sayfası. HasNext false ise son sayfadır; sayfadaki ürün sayısı son sayfayı göstermez.</summary>
public sealed record StorefrontCatalogPage(IReadOnlyList<StorefrontCatalogProductModel> Items, bool HasNext);

/// <summary>Ürün dizini senkronlanacak eklenti.</summary>
public sealed record StorefrontCatalogTarget(Guid CompanyId, Guid CompanyExtensionId, string ProviderCode);

/// <summary>Bir eklentinin senkron sonucu.</summary>
public sealed record StorefrontCatalogSyncResult(Guid CompanyExtensionId, bool Succeeded, int ProductCount, string? Message);

/// <summary>
/// Ürün dizininin durumu (panel). LastRunStatus: succeeded / failed / null (hiç çalışmadı).
/// IsQueued: senkron sıraya alındı, arka plan görevi birkaç dakika içinde çalıştıracak.
/// ImageIndex: ürün görsellerinin resimle arama için taranma durumu.
/// LastProductNoticeDate: sitenin asistana ulaşan son ürün bildirimi (UTC). IsProductWebhookActive: site bildirim gönderiyor;
/// değişen ürün hemen yenilenir, tam tarama gece yapılır.
/// </summary>
public sealed record StorefrontCatalogStatusResponse(
    int ProductCount,
    DateTime? LastSyncedDate,
    DateTime? LastRunDate,
    string? LastRunStatus,
    string? LastErrorMessage,
    bool IsQueued,
    StorefrontImageIndexStatusResponse? ImageIndex = null,
    DateTime? LastProductNoticeDate = null,
    bool IsProductWebhookActive = false);

/// <summary>Ürün aramasının sonucu (yerel dizinden; fiyat yalnız fikir verir, kartta canlı fiyat gösterilir).</summary>
public sealed record StorefrontCatalogSearchHit(
    string ProductId,
    string Name,
    string? Brand,
    string? Category,
    decimal? MinPrice,
    string? CurrencyCode,
    bool IsInStock);

/// <summary>Ürünün dizindeki kısa bilgisi (fiyat ve stok içermez).</summary>
public sealed record StorefrontCatalogProductSummary(
    string ProductId,
    string Name,
    string? ProductUrl,
    string? ImageUrl);

/// <summary>
/// Ürün dizini senkron görevinin ayarları; appsettings → "StorefrontCatalogSync" ilk değerdir, sonrası
/// BackgroundJobSettings'ten okunur.
/// </summary>
public sealed class StorefrontCatalogSyncOptions
{
    public const string SectionName = "StorefrontCatalogSync";

    /// <summary>Görev çalışsın mı (ilk değer; sonrası BackgroundJobs.IsEnabled).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Görevin sırayı kontrol etme aralığı (saniye); panelden istenen senkron en geç bu sürede başlar.</summary>
    public int PollSeconds { get; set; } = 120;

    /// <summary>Ürün bildirimi gelmeyen eklentinin iki tam senkronu arasındaki süre (dakika).</summary>
    public int IntervalMinutes { get; set; } = 360;

    /// <summary>Ürün bildirimi (webhook) gelen eklentinin günlük tam senkronunun saati (Türkiye saati, 0-23).</summary>
    public int NightlyScanHour { get; set; } = 3;

    /// <summary>Bir senkronda okunacak en fazla sayfa (sayfa başına 100 ürün).</summary>
    public int MaxPages { get; set; } = 200;
}
