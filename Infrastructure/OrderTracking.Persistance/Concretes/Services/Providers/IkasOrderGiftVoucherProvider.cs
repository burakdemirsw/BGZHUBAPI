#nullable enable
using System;
using System.Linq;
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
    /// ikas'ta iade tutarı kadar, yalnız siparişin müşterisinin kullanabileceği kupon açar (<see cref="IIkasCouponService"/>;
    /// izin: kampanya düzenleme). Kuponun indirimi siteden geri okunarak doğrulanır; doğrulanamayan kod müşteriye verilmez.
    /// </summary>
    public sealed class IkasOrderGiftVoucherProvider : IOrderGiftVoucherProvider
    {
        private const string SiteName = "ikas";

        private readonly IIkasService _ikasService;
        private readonly IIkasCouponService _couponService;

        public IkasOrderGiftVoucherProvider(IIkasService ikasService, IIkasCouponService couponService)
        {
            _ikasService = ikasService;
            _couponService = couponService;
        }

        /// <inheritdoc />
        public string ProviderCode => OrderTrackingProviderCodes.Ikas;

        /// <inheritdoc />
        public async Task<OrderGiftVoucherResult> CreateAsync(
            Guid companyId,
            OrderGiftVoucherRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            var order = (await _ikasService.GetOrderByOrderNumberAsync(companyId, request.OrderNumber, cancellationToken)).FirstOrDefault()
                        ?? throw AppErrors.OrderTrackingOrderNotFound;
            var customerId = (order.Customer?.Id ?? order.CustomerId)?.Trim();
            if (string.IsNullOrEmpty(customerId))
                throw AppErrors.OrderTrackingOrderCustomerMissing(SiteName);

            try
            {
                var code = await _couponService.IssueAsync(
                    companyId, OrderGiftVoucherCoupons.ToRequest(customerId, request), cancellationToken);
                return new OrderGiftVoucherResult(code, request.Amount);
            }
            catch (IkasRequestRejectedException ex)
            {
                throw AppErrors.OrderTrackingGiftVoucherRejected(SiteName, ex.Message);
            }
        }
    }
}
