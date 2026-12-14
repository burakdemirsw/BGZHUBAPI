using System;
using Domain.Entities.Common;
using Storefront.Domain.Constants;

namespace Storefront.Domain.Entities;

/// <summary>dbo.StorefrontCouponOffers — asistanın bir sohbette verdiği kupon; aynı kupon sohbet başına bir kez verilir.</summary>
public class StorefrontCouponOffer : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid SessionId { get; set; }
    public string Code { get; set; } = string.Empty;
    /// <summary>İndirimin türü (<see cref="StorefrontCodes.CouponDiscountTypes"/>); tutarı siparişte siteden yeniden okunur.</summary>
    public string DiscountType { get; set; } = string.Empty;
    /// <summary>Ziyaretçiye gösterilen indirim, örn. "%10 indirim".</summary>
    public string DiscountText { get; set; } = string.Empty;
    /// <summary>Neden verildiği (<see cref="StorefrontCodes.CouponReasons"/>).</summary>
    public string ReasonCode { get; set; } = string.Empty;
    /// <summary>Sepet kuralıyla verildiyse o anki sepet tutarı.</summary>
    public decimal? CartTotal { get; set; }
}
