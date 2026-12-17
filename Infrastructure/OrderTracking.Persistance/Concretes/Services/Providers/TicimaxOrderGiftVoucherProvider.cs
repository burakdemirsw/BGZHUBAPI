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
    /// Ticimax'ta iade tutarı kadar hediye çeki açar. Çekin tutarı siteden geri okunarak doğrulanır
    /// (<see cref="ITicimaxGiftVoucherIssuer"/>); doğrulanamayan çekin kodu müşteriye verilmez.
    /// </summary>
    public sealed class TicimaxOrderGiftVoucherProvider : IOrderGiftVoucherProvider
    {
        private const string CodePrefix = "IADE";

        private readonly ITicimaxService _ticimaxService;
        private readonly ITicimaxGiftVoucherIssuer _giftVoucherIssuer;

        public TicimaxOrderGiftVoucherProvider(ITicimaxService ticimaxService, ITicimaxGiftVoucherIssuer giftVoucherIssuer)
        {
            _ticimaxService = ticimaxService;
            _giftVoucherIssuer = giftVoucherIssuer;
        }

        /// <inheritdoc />
        public string ProviderCode => OrderTrackingProviderCodes.Ticimax;

        /// <inheritdoc />
        public async Task<OrderGiftVoucherResult> CreateAsync(
            Guid companyId,
            OrderGiftVoucherRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            var order = await _ticimaxService.FindOrderAsync(
                            companyId, new TicimaxOrderQuery(OrderNumber: request.OrderNumber), cancellationToken)
                        ?? throw AppErrors.TicimaxOrderNotFoundInApi;

            // İade bedeli olduğu için en az tutar yoktur; indirimli üründe ve kampanyayla birlikte de geçer.
            var code = await _giftVoucherIssuer.IssueAsync(companyId, new TicimaxGiftVoucherRequest
            {
                MemberId = order.UyeID,
                MemberName = order.UyeAdi,
                CodePrefix = CodePrefix,
                Discount = TicimaxGiftVoucherDiscount.Amount,
                Value = request.Amount,
                ValidUntil = request.ValidUntil
            }, cancellationToken);

            return new OrderGiftVoucherResult(code, request.Amount);
        }
    }
}
