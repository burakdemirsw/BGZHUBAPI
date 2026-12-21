#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.Services;

namespace OrderTracking.Persistance.Concretes.Services.Providers
{
    /// <summary>
    /// Shopify'da iade tutarı kadar, yalnız siparişin müşterisinin kullanabileceği indirim kodu açar
    /// (<see cref="IShopifyCouponService"/>; izinler: <c>write_discounts</c>, müşteri için <c>read_customers</c>). Kodun indirimi
    /// siteden geri okunarak doğrulanır; doğrulanamayan kod müşteriye verilmez.
    /// </summary>
    public sealed class ShopifyOrderGiftVoucherProvider : IOrderGiftVoucherProvider
    {
        private const string SiteName = "Shopify";

        private readonly IShopifyOrderService _orderService;
        private readonly IShopifyOrderDetailService _orderDetailService;
        private readonly IShopifyCouponService _couponService;

        public ShopifyOrderGiftVoucherProvider(
            IShopifyOrderService orderService,
            IShopifyOrderDetailService orderDetailService,
            IShopifyCouponService couponService)
        {
            _orderService = orderService;
            _orderDetailService = orderDetailService;
            _couponService = couponService;
        }

        /// <inheritdoc />
        public string ProviderCode => OrderTrackingProviderCodes.Shopify;

        /// <inheritdoc />
        public async Task<OrderGiftVoucherResult> CreateAsync(
            Guid companyId,
            OrderGiftVoucherRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            var order = await _orderService.FindOrderAsync(companyId, request.OrderNumber, cancellationToken)
                        ?? throw AppErrors.OrderTrackingOrderNotFound;
            var customerId = await _orderDetailService.GetCustomerIdAsync(companyId, order.Id, cancellationToken)
                             ?? throw AppErrors.OrderTrackingOrderCustomerMissing(SiteName);

            try
            {
                var code = await _couponService.IssueAsync(
                    companyId, OrderGiftVoucherCoupons.ToRequest(customerId, request), cancellationToken);
                return new OrderGiftVoucherResult(code, request.Amount);
            }
            catch (ShopifyRequestRejectedException ex)
            {
                throw AppErrors.OrderTrackingGiftVoucherRejected(SiteName, ex.Message);
            }
        }
    }
}
