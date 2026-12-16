using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontAttributedOrders — sohbetten sonra sitede verilen sipariş (Raporlar → Sohbetten gelen satış). Sohbette
/// verilen sipariş burada değil <see cref="StorefrontOrder"/>'dadır. Şirkette sipariş numarası başına tek satır.
/// <see cref="MatchType"/>: <c>site</c> sohbet eden ziyaretçinin tarayıcısı sipariş sayfasında siparişi bildirdi (kesin);
/// <c>member</c> siparişi veren üye son 30 günde sohbet etmişti (olası, ciroya katılmaz). Site bildirimi üye eşleşmesini
/// kesine çevirir. CreatedDate siparişin ilk görüldüğü andır.
/// </summary>
public class StorefrontAttributedOrder : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid WidgetId { get; set; }
    public Guid SessionId { get; set; }
    public string MatchType { get; set; } = string.Empty;
    public string OrderNumber { get; set; } = string.Empty;
    public string? ExternalOrderId { get; set; }

    /// <summary>
    /// Sipariş tutarı. <see cref="IsAmountConfirmed"/> false ise ziyaretçinin tarayıcısının bildirdiğidir; sitenin sipariş
    /// bildirimi gelince onunkiyle değişir.
    /// </summary>
    public decimal? Amount { get; set; }
    public string? CurrencyCode { get; set; }
    public bool IsAmountConfirmed { get; set; }

    /// <summary>Sitenin bildirdiği son sipariş durumu (Ticimax <c>SiparisDurumu</c>); iptal / iade ciroya sayılmaz.</summary>
    public int? ExternalStatusCode { get; set; }

    /// <summary>Eşleşmede ziyaretçinin sohbete son yazdığı an.</summary>
    public DateTime TouchDate { get; set; }
}
