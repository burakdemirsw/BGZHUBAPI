#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.DTOs.OrderTracking;
using Extension.Application.Services;
using Extension.Application.Services.Marketplace;

namespace Extension.Persistance.Concretes.Services.OrderTracking.Providers
{
    /// <summary>
    /// ikas'ta değişim: müşteri bedeni / rengi seçer, siparişi mağaza ikas panelinden açıp numarasını talebe yazar. ikas'a
    /// sipariş yazma bağlantısı yoktur.
    /// </summary>
    public sealed class IkasOrderExchangeProvider : IOrderExchangeProvider
    {
        /// <summary>"Stoksuz sat" açık olan seçenek her adedi karşılar.</summary>
        private const int UnlimitedStock = 999;

        private readonly IIkasService _ikasService;

        public IkasOrderExchangeProvider(IIkasService ikasService)
        {
            _ikasService = ikasService;
        }

        /// <inheritdoc />
        public string ProviderCode => OrderTrackingProviderCodes.Ikas;

        /// <inheritdoc />
        public bool CanCreateOrder => false;

        /// <inheritdoc />
        public async Task<IReadOnlyList<OrderExchangeLineOptions>> GetOptionsAsync(
            Guid companyId,
            string orderNumber,
            IReadOnlyCollection<string> lineIds,
            CancellationToken cancellationToken = default)
        {
            var orders = await _ikasService.GetOrderByOrderNumberAsync(companyId, orderNumber, cancellationToken);
            var lines = (orders.FirstOrDefault()?.OrderLineItems ?? [])
                .Where(line => lineIds.Contains(line.Id))
                .ToList();
            var skus = lines
                .Select(line => line.Variant?.Sku?.Trim())
                .OfType<string>()
                .Where(sku => sku.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var products = skus.Count == 0
                ? []
                : await _ikasService.GetProductsBySkusAsync(companyId, skus, cancellationToken);

            return lines.Select(line => new OrderExchangeLineOptions(line.Id, GetExchangeableVariants(line, products))).ToList();
        }

        /// <inheritdoc />
        public Task<OrderExchangeOrderResult> CreateOrderAsync(
            Guid companyId,
            OrderExchangeOrderRequest request,
            CancellationToken cancellationToken = default) =>
            throw AppErrors.OrderTrackingExchangeOrderNotSupported;

        private static List<OrderExchangeVariant> GetExchangeableVariants(
            IkasOrderLineItem line,
            IReadOnlyCollection<IkasProductDetailResponse> products)
        {
            var orderedVariantId = line.Variant?.Id;
            var product = products.FirstOrDefault(p => p.Variants.Any(v => v.Id == orderedVariantId));
            if (product is null)
                return [];

            var orderedPrice = PriceOf(product.Variants.First(v => v.Id == orderedVariantId));
            return product.Variants
                .Where(variant => variant.IsActive
                               && (variant.SellIfOutOfStock || variant.TotalStock >= 1)
                               && PriceOf(variant) == orderedPrice)
                .Select(variant => new OrderExchangeVariant(
                    variant.Id,
                    DescribeVariant(variant) ?? product.Name,
                    variant.SellIfOutOfStock ? UnlimitedStock : (int)Math.Floor(variant.TotalStock),
                    variant.Id == orderedVariantId,
                    null))
                .ToList();
        }

        private static decimal? PriceOf(IkasVariantResponse variant) =>
            variant.DiscountPrice is > 0 ? variant.DiscountPrice : variant.SellPrice;

        private static string? DescribeVariant(IkasVariantResponse variant)
        {
            var values = variant.VariantValues
                .Select(value => value.Value?.Trim())
                .Where(value => !string.IsNullOrEmpty(value))
                .ToList();
            return values.Count == 0 ? null : string.Join(" / ", values);
        }
    }
}
