#nullable enable
using System;
using Extension.Application.DTOs.Marketplace;
using OrderTracking.Application.DTOs;

namespace OrderTracking.Persistance.Concretes.Services.Providers
{
    /// <summary>
    /// İade bedeli yerine ikas / Shopify'da açılan hediye çekinin ayarı. Ticimax'taki çekle aynıdır: tutar indirimi, en az tutar
    /// yok, indirimli üründe ve başka kampanyayla birlikte de geçer, yalnız siparişin müşterisi bir kez kullanır.
    /// </summary>
    internal static class OrderGiftVoucherCoupons
    {
        public const string CodePrefix = "IADE";

        /// <summary>Kampanyanın sitenin panelinde görünen adı.</summary>
        public const string Title = "İade Hediye Çeki";

        public static CustomerCouponRequest ToRequest(string customerId, OrderGiftVoucherRequest request) => new()
        {
            CodePrefix = CodePrefix,
            Title = Title,
            CustomerId = customerId,
            IsPercent = false,
            Value = request.Amount,
            MinimumAmount = 0,
            EndDate = DateOnly.FromDateTime(request.ValidUntil),
            UsageCount = 1,
            IsCombinable = true,
            AllowDiscountedProducts = true,
        };
    }
}
