#nullable enable

using System;
using Application.DTOs.Billing;
using Domain.Entities;

namespace Persistance.Concretes.Services.Billing
{
    /// <summary>Ödemenin satırlarını kurar; ürünün kodu ve adı ödeme anındaki hâliyle yazılır.</summary>
    internal static class SubscriptionPaymentItems
    {
        /// <param name="netAmount">Satırın KDV hariç TL tutarı; toplamı elle girilen ödemede boş.</param>
        public static SubscriptionPaymentItem ForPlan(
            SubscriptionPayment payment, Plan plan, string billingPeriod, decimal? netAmount = null, Guid? subscriptionId = null) => new()
        {
            Id = Guid.NewGuid(),
            PaymentId = payment.Id,
            PlanId = plan.Id,
            ProductCode = plan.Code,
            ProductName = plan.Name,
            SubscriptionId = subscriptionId,
            ListPrice = SubscriptionLifecycleService.PriceOf(plan, billingPeriod),
            ListCurrency = plan.CurrencyCode,
            NetAmount = netAmount,
            CreatedDate = payment.CreatedDate,
            UpdatedDate = payment.UpdatedDate
        };

        public static SubscriptionPaymentItem ForCredit(SubscriptionPayment payment, AiCreditQuote quote, string productCode) => new()
        {
            Id = Guid.NewGuid(),
            PaymentId = payment.Id,
            ProductCode = productCode,
            ProductName = BillingText.CreditDescription(quote.Credits),
            ListPrice = quote.ListPrice,
            ListCurrency = quote.ListCurrency,
            NetAmount = Math.Round(quote.AmountTry, 2, MidpointRounding.AwayFromZero),
            CreatedDate = payment.CreatedDate,
            UpdatedDate = payment.UpdatedDate
        };
    }
}
