using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace SmartAlerts.Domain.Entities;

/// <summary>
/// Sitenin bildirdiği siparişin son bilinen durumu; durum değişikliği (iptal, kargoya verme) buna göre anlaşılır. Müşteri adı,
/// telefonu ve adresi tutulmaz. Bölünmüş gönderide her paket ayrı satırdır.
/// </summary>
public class SmartAlertOrder : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CompanyExtensionId { get; set; }

    /// <summary>Siparişin sitedeki tekil anahtarı (sipariş ya da paket kimliği).</summary>
    public string SourceOrderKey { get; set; } = string.Empty;
    public string OrderNumber { get; set; } = string.Empty;

    /// <summary>Sipariş tarihi (UTC).</summary>
    public DateTime OrderDate { get; set; }

    /// <summary>SmartAlertCodes.OrderStatuses.</summary>
    public byte StatusCode { get; set; }

    /// <summary>
    /// Siparişin iptal edildiğinin fark edildiği an (UTC). Tamamlanmamış sepet ve silinen sipariş için null kalır; iptal geri alınınca
    /// boşalır. Aynı iptal ikinci kez bildirilince uyarı yeniden açılmaz.
    /// </summary>
    public DateTime? CancelledDate { get; set; }

    public ICollection<SmartAlertOrderLine> Lines { get; set; } = [];
}

/// <summary>Siparişin ürün satırı.</summary>
public class SmartAlertOrderLine : BaseEntity
{
    public Guid OrderId { get; set; }
    public Guid CompanyId { get; set; }

    /// <summary>Satırın sitedeki ürünü (dbo.SmartAlertProducts); ürün sitede bulunamadıysa null.</summary>
    public Guid? ProductId { get; set; }

    /// <summary>Ürünün sitedeki kimliği.</summary>
    public string? ExternalProductId { get; set; }
    public string? Barcode { get; set; }
    public string? StockCode { get; set; }
    public string? ProductName { get; set; }
    public int Quantity { get; set; }
    public int CancelledQuantity { get; set; }

    public SmartAlertOrder Order { get; set; } = null!;
}
