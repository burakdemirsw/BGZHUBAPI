using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace SmartAlerts.Domain.Entities;

/// <summary>
/// Kanaldan okunan siparişin uyarılara yeten özeti. Müşteri adı, telefonu ve adresi tutulmaz. Bölünmüş gönderide her paket
/// ayrı satırdır.
/// </summary>
public class SmartAlertOrder : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CompanyExtensionId { get; set; }

    /// <summary>Siparişin kanaldaki tekil anahtarı (sipariş ya da paket kimliği).</summary>
    public string SourceOrderKey { get; set; } = string.Empty;
    public string OrderNumber { get; set; } = string.Empty;

    /// <summary>Sipariş tarihi (UTC).</summary>
    public DateTime OrderDate { get; set; }

    /// <summary>SmartAlertCodes.OrderStatuses.</summary>
    public byte StatusCode { get; set; }

    /// <summary>Kargoya verilmesi gereken son an (UTC); bildirmeyen kanalda null.</summary>
    public DateTime? ShipByDate { get; set; }

    /// <summary>
    /// Müşterisi şirketin kara listesindeyse o kayıt (dbo.SmartAlertBlacklistCustomers); sipariş okunurken telefon ya da e-postayla
    /// eşleşir. Müşterinin kendi bilgisi yine tutulmaz. Kayıt listeden çıkarılınca boşalır.
    /// </summary>
    public Guid? BlacklistCustomerId { get; set; }

    public ICollection<SmartAlertOrderLine> Lines { get; set; } = [];
}

/// <summary>Siparişin ürün satırı.</summary>
public class SmartAlertOrderLine : BaseEntity
{
    public Guid OrderId { get; set; }
    public Guid CompanyId { get; set; }

    /// <summary>Satırın sitedeki ürünü (dbo.SmartAlertProducts); ürün taramasında eşleşir, eşleşmediyse null.</summary>
    public Guid? ProductId { get; set; }

    /// <summary>Ürünün kanaldaki kimliği; yalnız aynı kanalın ürünleriyle eşleştirilir.</summary>
    public string? ExternalProductId { get; set; }
    public string? Barcode { get; set; }
    public string? StockCode { get; set; }
    public string? ProductName { get; set; }
    public int Quantity { get; set; }
    public int CancelledQuantity { get; set; }

    public SmartAlertOrder Order { get; set; } = null!;
}
