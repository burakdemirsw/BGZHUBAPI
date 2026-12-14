using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontPayments — sohbette kart ödemesi alındığı dönemin ödeme denemeleri. Yeni kayıt açılmaz (kartla ödeme sitenin kendi
/// ödeme sayfasındadır); eski siparişlerin ödemesi panelde görünsün diye okunur. Id (tiresiz) PayTR'deki merchant_oid'dir.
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
