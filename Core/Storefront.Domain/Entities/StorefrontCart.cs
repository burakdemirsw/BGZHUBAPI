using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>dbo.StorefrontCarts — oturumun sepeti; oturum başına tek açık sepet olur.</summary>
public class StorefrontCart : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid SessionId { get; set; }
    public Guid? CustomerId { get; set; }
    public byte StatusCode { get; set; } = 1;
    public string CurrencyCode { get; set; } = "TRY";
    /// <summary>Sohbette girilen teslimat adresi; sipariş onayında StorefrontOrders'a kopyalanır.</summary>
    public Guid? ShippingAddressId { get; set; }
    /// <summary>Fatura adresi (şimdilik teslimat adresiyle aynı).</summary>
    public Guid? BillingAddressId { get; set; }
    /// <summary>
    /// Teslimat adresi sitedeki üyenin kayıtlı adreslerinden seçildi (sohbette yazılmadı). Telefon SMS ile
    /// doğrulanmadıkça ziyaretçiye maskeli gösterilir.
    /// </summary>
    public bool IsSavedAddress { get; set; }
    /// <summary>Seçilen ödeme yöntemi (StorefrontCodes.PaymentMethods).</summary>
    public string? PaymentMethodCode { get; set; }

    public virtual ICollection<StorefrontCartLine> Lines { get; set; } = [];
}
