using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Widget;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.Coupon;

/// <inheritdoc />
public sealed class StorefrontCouponService(
    IStorefrontRepository<StorefrontCouponOffer> offerRepository,
    IStorefrontRepository<StorefrontOrder> orderRepository,
    IStorefrontRepository<StorefrontChatMessage> messageRepository,
    StorefrontCouponSource couponSource,
    ILogger<StorefrontCouponService> logger) : IStorefrontCouponService
{
    /// <summary>Bu kadar mesaj yazmamış ziyaretçi kararsız sayılmaz; ilk mesajda kupon dağıtılmaz.</summary>
    private const int MinUndecidedMessages = 3;

    /// <summary>Kartlarda ürün geçtiğini gösteren alan (ürün kartı, baktığı ürün, sepet).</summary>
    private const string ProductCardMarker = "\"productId\"";

    /// <inheritdoc />
    public async Task<StorefrontCouponState> GetStateAsync(StorefrontWidget widget, StorefrontChatSession session, CancellationToken cancellationToken = default)
    {
        var offer = await FindOfferAsync(session.Id, cancellationToken);
        var canOffer = IsEnabled(widget) && widget.IsCouponForUndecided
            && offer?.Code != widget.CouponCode
            && session.MessageCount >= MinUndecidedMessages
            && await messageRepository
                .GetWhere(m => m.SessionId == session.Id && m.CardsJson != null && m.CardsJson.Contains(ProductCardMarker), tracking: false)
                .AnyAsync(cancellationToken);

        return offer is null && !canOffer ? StorefrontCouponState.None : new StorefrontCouponState(offer?.Code, offer?.DiscountText, canOffer);
    }

    /// <inheritdoc />
    public Task<StorefrontCouponCard?> OfferForCartAsync(StorefrontWidget widget, StorefrontChatSession session, decimal cartTotal, CancellationToken cancellationToken = default)
        => IsEnabled(widget) && cartTotal >= widget.CouponMinCartTotal
            ? OfferAsync(widget, session, StorefrontCodes.CouponReasons.Cart, cartTotal, cancellationToken)
            : Task.FromResult<StorefrontCouponCard?>(null);

    /// <inheritdoc />
    public async Task<StorefrontCouponCard?> OfferToUndecidedAsync(StorefrontWidget widget, StorefrontChatSession session, CancellationToken cancellationToken = default)
        => (await GetStateAsync(widget, session, cancellationToken)).CanOffer
            ? await OfferAsync(widget, session, StorefrontCodes.CouponReasons.Undecided, cartTotal: null, cancellationToken)
            : null;

    /// <inheritdoc />
    public async Task<StorefrontCouponDiscount?> GetDiscountAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, Guid customerId, decimal productTotal, CancellationToken cancellationToken = default)
    {
        // Ayar sonradan kapatılsa da verilen kupon geçerlidir; geçerliliğine site karar verir.
        if (await FindOfferAsync(session.Id, cancellationToken) is not { } offer)
            return null;

        StorefrontSiteCoupon? coupon;
        try
        {
            coupon = await couponSource.FindAsync(widget.CompanyId, widget.CompanyExtensionId, offer.Code, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Storefront kuponu sipariş özetinde okunamadı: Session={SessionId}, Code={Code}", session.Id, offer.Code);
            return NotApplied(offer, "şu anda doğrulanamadı; indirim bu özete eklenmedi.");
        }

        var value = coupon is null || StorefrontCouponRules.FindProblem(coupon, DateTime.UtcNow) is not null
            ? null
            : StorefrontCouponRules.ReadValue(coupon.DiscountValue, offer.DiscountType);
        if (coupon is null || value is null)
            return NotApplied(offer, "artık geçerli değil.");
        if (productTotal < coupon.MinOrderAmount)
            return NotApplied(offer, $"{StorefrontCouponRules.NumberText(coupon.MinOrderAmount)} TL ve üzeri sepette geçerli.");
        if (await IsUsedBeforeAsync(widget.CompanyId, customerId, cart.Id, offer.Code, cancellationToken))
            return NotApplied(offer, "daha önceki siparişinizde kullanılmış.");

        var amount = StorefrontCouponRules.GetAmount(value, productTotal);
        return amount > 0
            ? new StorefrontCouponDiscount(offer.Code, amount, null)
            : NotApplied(offer, $"{StorefrontCouponRules.NumberText(value.Value)} TL'nin üzerindeki sepette geçerli.");
    }

    private static bool IsEnabled(StorefrontWidget widget) => widget is { IsOrderEnabled: true, IsCouponEnabled: true, CouponCode.Length: > 0 };

    private static StorefrontCouponDiscount NotApplied(StorefrontCouponOffer offer, string reason) => new(offer.Code, 0m, $"{offer.Code} kuponu {reason}");

    private Task<StorefrontCouponOffer?> FindOfferAsync(Guid sessionId, CancellationToken cancellationToken)
        => offerRepository
            .GetWhere(o => o.SessionId == sessionId, tracking: false)
            .OrderByDescending(o => o.CreatedDate)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>Kupon müşteri başına bir sohbet siparişinde kullanılır; ödemesi bekleyen ya da oluşturulamayan sipariş sayılmaz.</summary>
    private Task<bool> IsUsedBeforeAsync(Guid companyId, Guid customerId, Guid cartId, string code, CancellationToken cancellationToken)
        => orderRepository
            .GetWhere(o => o.CompanyId == companyId && o.CustomerId == customerId && o.CartId != cartId && o.CouponCode == code
                && (o.StatusCode == StorefrontCodes.OrderStatuses.Sent || o.StatusCode == StorefrontCodes.OrderStatuses.Sending), tracking: false)
            .AnyAsync(cancellationToken);

    /// <summary>Kuponu doğrulayıp kaydeder; kupon kullanılamıyorsa ya da bu sohbette verildiyse null.</summary>
    private async Task<StorefrontCouponCard?> OfferAsync(
        StorefrontWidget widget, StorefrontChatSession session, string reason, decimal? cartTotal, CancellationToken cancellationToken)
    {
        var code = widget.CouponCode!;
        try
        {
            if (await offerRepository.GetWhere(o => o.SessionId == session.Id && o.Code == code, tracking: false).AnyAsync(cancellationToken))
                return null;

            var coupon = await couponSource.FindCachedAsync(widget.CompanyId, widget.CompanyExtensionId, code, cancellationToken);
            var problem = coupon is null ? "Kupon sitede bulunamadı." : StorefrontCouponRules.FindProblem(coupon, DateTime.UtcNow);
            var value = coupon is null ? null : StorefrontCouponRules.ReadValue(coupon.DiscountValue, widget.CouponDiscountType);
            if (coupon is null || problem is not null || value is null)
            {
                logger.LogWarning("Storefront kuponu verilemedi: Widget={WidgetId}, Code={Code}, Reason={Reason}", widget.Id, code, problem ?? "İndirim türü bilinmiyor.");
                return null;
            }
            // Sepeti kuponun alt sınırını tutmayana kullanamayacağı kupon verilmez; kararsız ziyaretçi sınırı kartta görür.
            if (cartTotal < coupon.MinOrderAmount)
                return null;

            return await SaveOfferAsync(session, code, value, reason, cartTotal)
                ? new StorefrontCouponCard(code, value.Text, coupon.MinOrderAmount > 0 ? coupon.MinOrderAmount : null, coupon.EndDate?.Date)
                : null;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Kupon verilememesi sepeti ve cevabı bozmaz.
            logger.LogWarning(ex, "Storefront kuponu verilemedi: Widget={WidgetId}, Code={Code}", widget.Id, code);
            return null;
        }
    }

    /// <summary>Aynı anda gelen ikinci işlem kuponu yeniden vermez (false).</summary>
    private async Task<bool> SaveOfferAsync(StorefrontChatSession session, string code, StorefrontCouponValue value, string reason, decimal? cartTotal)
    {
        var now = DateTime.UtcNow;
        var offer = new StorefrontCouponOffer
        {
            Id = Guid.NewGuid(),
            CompanyId = session.CompanyId,
            SessionId = session.Id,
            Code = code,
            DiscountType = value.Type,
            DiscountText = value.Text,
            ReasonCode = reason,
            CartTotal = cartTotal,
            CreatedDate = now,
            UpdatedDate = now,
        };
        await offerRepository.AddAsync(offer);
        try
        {
            await offerRepository.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException)
        {
            offerRepository.Remove(offer);
            return false;
        }
    }
}
