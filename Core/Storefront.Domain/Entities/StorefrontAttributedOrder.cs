using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontAttributedOrders — sohbetten sonra sitede verilen sipariş (Raporlar → Sohbetten gelen satış). Sohbette
/// verilen sipariş burada değil <see cref="StorefrontOrder"/>'dadır. Şirkette sipariş numarası başına tek satır.
/// <see cref="MatchType"/> (StorefrontAttributionCodes.MatchTypes) kesin: <c>site</c> ziyaretçinin tarayıcısı bildirdi,
/// <c>product</c> telefon ya da üye aynı ve sohbette konuşulan ürün alındı; olası (ciroya katılmaz): <c>phone</c> yalnız telefon,
/// <c>member</c> yalnız üye aynı. CreatedDate siparişin sitede verildiği andır.
/// </summary>
public class StorefrontAttributedOrder : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid WidgetId { get; set; }
    public Guid SessionId { get; set; }
    public string MatchType { get; set; } = string.Empty;

    /// <summary>
    /// Siparişteki bir ürün, siparişten önce sohbetin sepetine eklenmişti: raporda direkt katkı sayılır, değilse dolaylı. Yalnız
    /// kesin eşleşmede doğru olur; bir kez görülünce değişmez (sohbetteki sepet sonradan boşaltılabilir).
    /// </summary>
    public bool HasCartProduct { get; set; }

    public string OrderNumber { get; set; } = string.Empty;
    public string? ExternalOrderId { get; set; }

    /// <summary>
    /// Siparişin genel toplamı (KDV ve kargo dahil). <see cref="IsAmountConfirmed"/> false ise ziyaretçinin tarayıcısının
    /// bildirdiğidir; sipariş siteden okununca onunkiyle değişir.
    /// </summary>
    public decimal? Amount { get; set; }
    public string? CurrencyCode { get; set; }
    public bool IsAmountConfirmed { get; set; }

    /// <summary>
    /// Sitenin bildirdiği son sipariş durumu (Ticimax <c>SiparisDurumu</c>; ikas'ta durumun bu ölçekteki karşılığı, bkz.
    /// <c>IkasStorefrontAttributionWebhookHandler</c>); iptal / iade ciroya sayılmaz.
    /// </summary>
    public int? ExternalStatusCode { get; set; }

    /// <summary>Eşleşmede ziyaretçinin sohbete son yazdığı an.</summary>
    public DateTime TouchDate { get; set; }
}
