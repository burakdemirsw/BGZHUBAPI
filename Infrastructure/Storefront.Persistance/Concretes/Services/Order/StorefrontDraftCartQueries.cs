using System;
using System.Linq;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Order;

/// <summary>
/// Siparişe dönüşmemiş sohbet sepetleri ve kaldıkları adım. Siparişler → Taslak Siparişler ile Raporlar → Sepette bekleyen aynı
/// kuralı kullanır.
/// </summary>
internal static class StorefrontDraftCartQueries
{
    /// <summary>
    /// Dolu ve siparişe dönüşmemiş sepetler; sipariş kaydı açılan sepet Siparişler ekranındadır. Kartla ödemek için sitenin ödeme
    /// sayfasına geçen ziyaretçinin siparişini sohbet bilmez, sepeti taslak kalır.
    /// </summary>
    public static IQueryable<StorefrontCart> GetDrafts(
        this IStorefrontRepository<StorefrontCart> carts, IStorefrontRepository<StorefrontOrder> orderRepository, Guid companyId)
    {
        var orders = orderRepository.GetAll(tracking: false);
        return carts.GetWhere(
            c => c.CompanyId == companyId
                && c.StatusCode != StorefrontCodes.CartStatuses.Ordered
                && c.Lines.Any()
                && !orders.Any(o => o.CartId == c.Id && o.StatusCode != StorefrontCodes.OrderStatuses.AwaitingPayment),
            tracking: false);
    }

    // Aşağıdaki iki metot aynı kuralı taşır: biri sorguda, biri okunan satırda.
    /// <summary>Verilen adımda (<see cref="StorefrontDraftOrderStages"/>) kalan sepetler; bilinmeyen adımda hepsi.</summary>
    public static IQueryable<StorefrontCart> WhereStage(this IQueryable<StorefrontCart> query, string? stage)
    {
        var rest = query.Where(c => c.PaymentMethodCode != StorefrontCodes.PaymentMethods.CardOnline);
        return stage switch
        {
            StorefrontDraftOrderStages.Payment => query.Where(c => c.PaymentMethodCode == StorefrontCodes.PaymentMethods.CardOnline),
            StorefrontDraftOrderStages.Cart => rest.Where(c => c.CustomerId == null),
            StorefrontDraftOrderStages.Info => rest.Where(c => c.CustomerId != null && (c.ShippingAddressId == null || c.PaymentMethodCode == null)),
            StorefrontDraftOrderStages.Confirm => rest.Where(c => c.CustomerId != null && c.ShippingAddressId != null && c.PaymentMethodCode != null),
            _ => query,
        };
    }

    /// <summary>Sepetin kaldığı adım (<see cref="StorefrontDraftOrderStages"/>).</summary>
    public static string StageOf(Guid? customerId, Guid? shippingAddressId, string? paymentMethodCode)
    {
        if (StorefrontPaymentRules.IsSiteCheckout(paymentMethodCode))
            return StorefrontDraftOrderStages.Payment;
        if (customerId is null)
            return StorefrontDraftOrderStages.Cart;
        return shippingAddressId is null || paymentMethodCode is null ? StorefrontDraftOrderStages.Info : StorefrontDraftOrderStages.Confirm;
    }
}
