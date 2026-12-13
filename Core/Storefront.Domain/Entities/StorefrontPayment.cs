using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontPayments — sohbetteki siparişin kartla ödeme denemesi. Id (tiresiz) PayTR'deki merchant_oid'dir. Ödeme yalnız
/// PayTR'nin imzalı bildirimi ya da sunucudan yapılan durum sorgusuyla "ödendi" olur. Kart bilgisi tutulmaz.
/// </summary>
public class StorefrontPayment : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid SessionId { get; set; }
    public Guid OrderId { get; set; }
    public string ProviderCode { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string CurrencyCode { get; set; } = "TRY";
    /// <summary>StorefrontCodes.PaymentStatuses</summary>
    public byte StatusCode { get; set; } = 1;
    /// <summary>Ödeme açılırken siparişin onay anahtarı; sipariş sonradan değiştiyse eşleşmez.</summary>
    public string ConfirmationKey { get; set; } = string.Empty;
    /// <summary>Deneme ödemesi: para çekilmedi.</summary>
    public bool IsTest { get; set; }
    public string? FormUrl { get; set; }
    /// <summary>Ödeme formunun süresi (UTC); sonrasında yeni form açılır.</summary>
    public DateTime ExpireDate { get; set; }
    /// <summary>Müşteriden çekilen tutar; taksit farkı eklendiyse Amount'tan büyüktür.</summary>
    public decimal? PaidAmount { get; set; }
    public DateTime? PaidDate { get; set; }
    /// <summary>Ödenmediyse nedeni; ödendiyse ama siparişe işlenemediyse mağazanın bilmesi gereken.</summary>
    public string? ErrorMessage { get; set; }
}
