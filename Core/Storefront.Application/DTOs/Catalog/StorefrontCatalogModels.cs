using System;
using System.Collections.Generic;
using System.Linq;

namespace Storefront.Application.DTOs.Catalog;

/// <summary>
/// E-ticaret sitesinden okunan ürün (platformdan bağımsız biçim). Fiyatlar KDV dahildir.
/// </summary>
public sealed record StorefrontCatalogProductModel(
    string ExternalProductId,
    string Name,
    string? Brand,
    string? Category,
    string? ProductUrl,
    string? ImageUrl,
    bool IsActive,
    IReadOnlyList<StorefrontCatalogVariantModel> Variants)
{
    /// <summary>Satışta olan varyantlar.</summary>
    public IEnumerable<StorefrontCatalogVariantModel> ActiveVariants => Variants.Where(v => v.IsActive);

    /// <summary>Ürün satışta ve en az bir varyantı stokta mı.</summary>
    public bool IsInStock => IsActive && Variants.Any(v => v.IsAvailable);

    public int TotalStock => ActiveVariants.Sum(v => Math.Max(v.StockQuantity, 0));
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
    public bool IsAvailable => IsActive && StockQuantity > 0 && Price > 0;
}

/// <summary>Ürün dizini senkronlanacak eklenti.</summary>
public sealed record StorefrontCatalogTarget(Guid CompanyId, Guid CompanyExtensionId, string ProviderCode);

/// <summary>Bir eklentinin senkron sonucu.</summary>
public sealed record StorefrontCatalogSyncResult(Guid CompanyExtensionId, bool Succeeded, int ProductCount, string? Message);

/// <summary>
/// Ürün dizininin durumu (panel). LastRunStatus: succeeded / failed / null (hiç çalışmadı).
/// IsQueued: senkron sıraya alındı, arka plan görevi birkaç dakika içinde çalıştıracak.
/// </summary>
public sealed record StorefrontCatalogStatusResponse(
    int ProductCount,
    DateTime? LastSyncedDate,
    DateTime? LastRunDate,
    string? LastRunStatus,
    string? LastErrorMessage,
    bool IsQueued);

/// <summary>Ürün aramasının sonucu (yerel dizinden; fiyat yalnız fikir verir, kartta canlı fiyat gösterilir).</summary>
public sealed record StorefrontCatalogSearchHit(
    string ProductId,
    string Name,
    string? Brand,
    string? Category,
    decimal? MinPrice,
    string? CurrencyCode,
    bool IsInStock);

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

    /// <summary>Bir eklentinin iki tam senkronu arasındaki süre (dakika).</summary>
    public int IntervalMinutes { get; set; } = 360;

    /// <summary>Bir senkronda okunacak en fazla sayfa (sayfa başına 100 ürün).</summary>
    public int MaxPages { get; set; } = 200;
}
