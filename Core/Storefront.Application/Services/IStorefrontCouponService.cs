using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Kurala bağlı kupon (sohbet tarafı). Kime verileceğine sunucu karar verir, asistan kendiliğinden kupon üretemez; bir kupon
/// sohbet başına bir kez verilir. Kupon okunamazsa ya da artık geçerli değilse verilmez, sohbet bundan etkilenmez.
/// </summary>
public interface IStorefrontCouponService
{
    /// <summary>Sohbetteki kuponun durumu: verilen kupon ve asistanın kararsız ziyaretçiye verip veremeyeceği.</summary>
    Task<StorefrontCouponState> GetStateAsync(StorefrontWidget widget, StorefrontChatSession session, CancellationToken cancellationToken = default);

    /// <summary>Sepet ayardaki tutara ulaştıysa kuponu verir; kural tutmuyorsa ya da kupon verilmişse null.</summary>
    Task<StorefrontCouponCard?> OfferForCartAsync(StorefrontWidget widget, StorefrontChatSession session, decimal cartTotal, CancellationToken cancellationToken = default);

    /// <summary>Karar veremeyen ziyaretçiye kuponu verir; kural kapalıysa ya da kupon verilmişse null.</summary>
    Task<StorefrontCouponCard?> OfferToUndecidedAsync(StorefrontWidget widget, StorefrontChatSession session, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sohbette verilen kuponun bu sepetteki indirimi; kupon verilmediyse null. Kupon siteden yeniden okunur: kullanılamıyorsa
    /// tutar 0, nedeni Note alanındadır.
    /// </summary>
    Task<StorefrontCouponDiscount?> GetDiscountAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, Guid customerId, decimal productTotal, CancellationToken cancellationToken = default);
}

/// <summary>OfferedCode / OfferedText: sohbette en son verilen kupon (yoksa null). CanOffer: kararsız ziyaretçiye verilebilir.</summary>
public sealed record StorefrontCouponState(string? OfferedCode, string? OfferedText, bool CanOffer)
{
    public static readonly StorefrontCouponState None = new(null, null, false);
}

/// <summary>Kuponun sepetteki karşılığı. Amount 0 ise indirim uygulanmaz ve Note nedenini söyler.</summary>
public sealed record StorefrontCouponDiscount(string Code, decimal Amount, string? Note);
