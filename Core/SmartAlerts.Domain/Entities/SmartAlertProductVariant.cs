using System;
using Domain.Entities.Common;

namespace SmartAlerts.Domain.Entities;

/// <summary>
/// Ürünün sitedeki varyasyonu (beden / renk) ve son okumadaki stoğu. Stok olayları (stok azaldı, tükendi, eklendi, yeniden
/// geldi) varyasyon başına bakılır; ürün grubunda ve otomasyonda ürünün yalnız bazı varyasyonları seçilebilir.
/// </summary>
public class SmartAlertProductVariant : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid ProductId { get; set; }
    public string ExternalVariantId { get; set; } = string.Empty;

    /// <summary>Özellik değerleri (ör. "Kahve / 38"); sitede özellik yoksa "Standart".</summary>
    public string Label { get; set; } = string.Empty;
    public string? StockCode { get; set; }

    /// <summary>İlk barkodu; siparişin satırı varyasyona stok kodu ya da barkodla bağlanır.</summary>
    public string? Barcode { get; set; }

    /// <summary>Sitedeki sırası; varyasyonlar ekranda bu sırayla gösterilir (ör. 36, 38, 40).</summary>
    public int SortOrder { get; set; }

    /// <summary>Varyasyon sitede satışta mı (ürünün kendisi kapalıysa da satılmaz).</summary>
    public bool IsActive { get; set; }

    /// <summary>Varyasyon sitede artık yok (ya da ürünü siteden kalktı); stok uyarılarına girmez.</summary>
    public bool IsRemoved { get; set; }

    public int StockQuantity { get; set; }

    /// <summary>Site varyasyonu stoğu bitse de satıyor; stok uyarısı verilmez.</summary>
    public bool SellsWithoutStock { get; set; }
}
