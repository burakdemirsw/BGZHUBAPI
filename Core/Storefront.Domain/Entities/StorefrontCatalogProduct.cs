using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontCatalogProducts — e-ticaret sitesindeki ürünün arama dizini satırı. Sohbet ürünü
/// <see cref="SearchText"/> ile bulur; fiyat ve stok gösterilirken dış sistemden canlı okunur.
/// </summary>
public class StorefrontCatalogProduct : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CompanyExtensionId { get; set; }
    public string ExternalProductId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Brand { get; set; }
    public string? Category { get; set; }
    public string? ProductUrl { get; set; }
    public string? ImageUrl { get; set; }
    /// <summary>Son senkrondaki en düşük satış fiyatı (KDV dahil); yalnız aramada fikir verir.</summary>
    public decimal? MinPrice { get; set; }
    public string? CurrencyCode { get; set; }
    public decimal TotalStock { get; set; }
    /// <summary>
    /// Stoğu en yüksek satıştaki varyantın stoğu (son senkron). Kritik stok varyant başına uygulandığı için ürünün satılabilir
    /// olup olmadığına toplamdan değil buradan bakılır; kolon eklendikten sonra senkronlanmamış satırda boştur.
    /// </summary>
    public decimal? MaxVariantStock { get; set; }
    /// <summary>Ad, marka, kategori, varyant değerleri, stok kodu ve barkodun küçük harfli, Türkçe karaktersiz hâli.</summary>
    public string SearchText { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime LastSyncedDate { get; set; }
}
