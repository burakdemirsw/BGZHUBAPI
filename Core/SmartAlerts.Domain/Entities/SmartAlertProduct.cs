using System;
using Domain.Entities.Common;

namespace SmartAlerts.Domain.Entities;

/// <summary>E-ticaret sitesindeki ürünün son taramadaki stoğu ve fiyatı.</summary>
public class SmartAlertProduct : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CompanyExtensionId { get; set; }
    public string ExternalProductId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? ProductUrl { get; set; }

    /// <summary>Ürünün ilk bedeninin stok kodu; aynı adlı ürünleri (renkleri) ayırt etmek için gösterilir.</summary>
    public string? StockCode { get; set; }

    /// <summary>Bütün bedenlerin stok kodu ve barkodları, boşlukla ayrılmış; yalnız aramada kullanılır.</summary>
    public string? SearchCodes { get; set; }

    /// <summary>Ürün sitede satışta mı.</summary>
    public bool IsActive { get; set; }

    /// <summary>Ürün artık sitede yok; stok ve fiyat uyarılarına girmez.</summary>
    public bool IsRemoved { get; set; }

    /// <summary>Satıştaki bütün bedenlerin / renklerin toplam stoğu; ürün satışa kapalıysa bütün bedenlerin.</summary>
    public int StockQuantity { get; set; }

    /// <summary>Site ürünü stoğu bitse de satıyor; stok uyarısı verilmez.</summary>
    public bool SellsWithoutStock { get; set; }

    /// <summary>En düşük satış fiyatı (KDV dahil); fiyatı okunamadıysa null.</summary>
    public decimal? Price { get; set; }
    public string? CurrencyCode { get; set; }

    /// <summary>Düşüşten önceki en yüksek fiyat (birkaç gün içindeki ardışık düşüşlerde ilki); fiyat düşmediyse null.</summary>
    public decimal? ReferencePrice { get; set; }
    /// <summary>En yüksek fiyatın son görüldüğü an (UTC).</summary>
    public DateTime? ReferencePriceDate { get; set; }
}
