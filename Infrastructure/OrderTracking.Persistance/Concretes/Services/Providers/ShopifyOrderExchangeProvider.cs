#nullable enable
using System;
using System.Collections.Generic;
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
    /// Shopify'da değişim: müşteri aynı ürünün aynı fiyattaki bedenini / rengini seçer, siparişi mağaza Shopify panelinden açıp
    /// numarasını talebe yazar (ikas'taki gibi). Bağlantının <c>read_products</c> izni gerekir.
    /// </summary>
    public sealed class ShopifyOrderExchangeProvider : IOrderExchangeProvider
    {
        /// <summary>"Stok bitince de sat" açık ya da stoğu takip edilmeyen seçenek her adedi karşılar.</summary>
        private const int UnlimitedStock = 999;

        private readonly IShopifyOrderService _orderService;
        private readonly IShopifyOrderDetailService _orderDetailService;
        private readonly IShopifySiteProductService _productService;

        public ShopifyOrderExchangeProvider(
            IShopifyOrderService orderService,
            IShopifyOrderDetailService orderDetailService,
            IShopifySiteProductService productService)
        {
            _orderService = orderService;
            _orderDetailService = orderDetailService;
            _productService = productService;
        }

        /// <inheritdoc />
        public string ProviderCode => OrderTrackingProviderCodes.Shopify;

        /// <inheritdoc />
        public bool CanCreateOrder => false;

        /// <inheritdoc />
        public async Task<IReadOnlyList<OrderExchangeLineOptions>> GetOptionsAsync(
            Guid companyId,
            string orderNumber,
            IReadOnlyCollection<string> lineIds,
            CancellationToken cancellationToken = default)
        {
            var order = await _orderService.FindOrderAsync(companyId, orderNumber, cancellationToken);
            if (order is null)
                return [];

            var lines = (await _orderDetailService.GetLineProductsAsync(companyId, order.Id, cancellationToken))
                .Where(line => lineIds.Contains(line.LineId))
                .ToList();
            var productIds = lines.Select(line => line.ProductId).OfType<string>().Distinct(StringComparer.Ordinal).ToList();
            var products = productIds.Count == 0
                ? []
                : (await _productService.GetByIdsAsync(companyId, productIds, cancellationToken)).Items;

            return lines.Select(line => new OrderExchangeLineOptions(line.LineId, GetExchangeableVariants(line, products))).ToList();
        }

        /// <inheritdoc />
        public Task<OrderExchangeOrderResult> CreateOrderAsync(
            Guid companyId,
            OrderExchangeOrderRequest request,
            CancellationToken cancellationToken = default) =>
            throw AppErrors.OrderTrackingExchangeOrderNotSupported;

        private static List<OrderExchangeVariant> GetExchangeableVariants(
            ShopifyOrderLineProduct line,
            IReadOnlyList<ShopifySiteProduct> products)
        {
            var product = products.FirstOrDefault(p => p.Id == line.ProductId);
            var ordered = product?.Variants.FirstOrDefault(v => v.Id == line.VariantId);
            if (product is not { IsActive: true } || ordered is null)
                return [];

            return product.Variants
                .Where(variant => variant.IsAvailable
                               && (variant.SellsWithoutStock || variant.Quantity >= 1)
                               && variant.Price == ordered.Price)
                .Select(variant => new OrderExchangeVariant(
                    variant.Id,
                    variant.Title ?? product.Title,
                    variant.SellsWithoutStock ? UnlimitedStock : variant.Quantity,
                    variant.Id == ordered.Id,
                    null))
                .ToList();
        }
    }
}
