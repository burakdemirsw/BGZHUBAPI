#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.Services;

namespace OrderTracking.Persistance.Concretes.Services.Providers
{
    /// <summary>
    /// Shopify siparişini (<see cref="ShopifySiteOrder"/>) sipariş takip modeline çevirir. Bugün yalnız Web Sitesi AI Asistanı'nın
    /// sipariş durumu ve iptali okur; Sipariş Takip &amp; İade Shopify'da açılmaz (<see cref="OrderTrackingProviderCodes.Supported"/>).
    /// </summary>
    public sealed class ShopifyOrderTrackingProvider : IOrderTrackingOrderProvider
    {
        /// <summary>Kapıda ödemenin ödeme yöntemi adında geçen yazılar; Shopify ödeme türünü kodla vermez, adı mağaza yazar.</summary>
        private static readonly string[] CashOnDeliveryNames = ["cash on delivery", "(cod)", "kapıda", "kapida"];

        private static readonly Dictionary<string, (OrderTrackingOrderState State, string Name)> Statuses = new(StringComparer.Ordinal)
        {
            [ShopifyOrderStatusKeys.WaitingPayment] = (OrderTrackingOrderState.Received, "Sipariş Alındı"),
            [ShopifyOrderStatusKeys.Unfulfilled] = (OrderTrackingOrderState.Received, "Sipariş Alındı"),
            [ShopifyOrderStatusKeys.OnHold] = (OrderTrackingOrderState.Received, "Beklemede"),
            [ShopifyOrderStatusKeys.Scheduled] = (OrderTrackingOrderState.Received, "İleri Tarihte Gönderilecek"),
            [ShopifyOrderStatusKeys.InProgress] = (OrderTrackingOrderState.InProgress, "Hazırlanıyor"),
            [ShopifyOrderStatusKeys.PartiallyFulfilled] = (OrderTrackingOrderState.InProgress, "Kısmen Kargoya Verildi"),
            [ShopifyOrderStatusKeys.Fulfilled] = (OrderTrackingOrderState.InProgress, "Kargoya Verildi"),
            [ShopifyOrderStatusKeys.Delivered] = (OrderTrackingOrderState.Delivered, "Teslim Edildi"),
            [ShopifyOrderStatusKeys.Cancelled] = (OrderTrackingOrderState.Cancelled, "İptal Edildi"),
            [ShopifyOrderStatusKeys.Refunded] = (OrderTrackingOrderState.Refunded, "İade Edildi"),
        };

        /// <summary>Shopify'ın eklediği yeni bir durum kodu müşteriye gösterilmez.</summary>
        private static readonly (OrderTrackingOrderState State, string Name) UnknownStatus = (OrderTrackingOrderState.InProgress, "İşleniyor");

        private readonly IShopifyOrderService _orderService;

        public ShopifyOrderTrackingProvider(IShopifyOrderService orderService)
        {
            _orderService = orderService;
        }

        /// <inheritdoc />
        public string ProviderCode => OrderTrackingProviderCodes.Shopify;

        /// <inheritdoc />
        public async Task<OrderTrackingProviderOrder?> GetOrderAsync(
            Guid companyId,
            string orderNumber,
            CancellationToken cancellationToken = default)
            => await _orderService.FindOrderAsync(companyId, orderNumber, cancellationToken) is { } order ? Map(order) : null;

        private static OrderTrackingProviderOrder Map(ShopifySiteOrder order)
        {
            var statusKey = ShopifyOrderStatusKeys.Resolve(order);
            var (state, statusName) = Statuses.GetValueOrDefault(statusKey, UnknownStatus);
            var package = order.MainPackage;
            var paymentName = order.PaymentNames.Count == 0 ? null : string.Join(", ", order.PaymentNames);

            return new OrderTrackingProviderOrder(
                order.Number,
                order.Address?.Name,
                order.Email,
                order.Date?.UtcDateTime,
                state,
                (int)state,
                statusName,
                package?.TrackingCompany,
                package?.TrackingNumber,
                package?.TrackingUrl,
                null,
                null,
                null,
                (double)order.Total,
                (double)(order.Total - order.TaxTotal - order.ShippingTotal),
                (double)order.TaxTotal,
                (double)order.ShippingTotal,
                paymentName is null ? null : new OrderTrackingProviderPayment(null, null, paymentName),
                IsCashOnDelivery(order) ? new OrderTrackingCashOnDelivery(null, order.Total) : null,
                order.Note,
                MapAddress(order),
                order.Lines.Select(line => MapItem(line, state)).ToList(),
                StatusKey: statusKey);
        }

        private static bool IsCashOnDelivery(ShopifySiteOrder order) =>
            order.PaymentNames.Any(name => CashOnDeliveryNames.Any(part => name.Contains(part, StringComparison.OrdinalIgnoreCase)));

        private static OrderTrackingProviderAddress? MapAddress(ShopifySiteOrder order)
        {
            if (order.Address is not { } address)
                return order.Phone is null ? null : new OrderTrackingProviderAddress(null, order.Phone, null, null, null, null, null, null);

            // Shopify Türkiye'de ili "province", ilçeyi "city" alanında tutar.
            var isTurkey = string.Equals(address.CountryCode, "TR", StringComparison.OrdinalIgnoreCase);
            return new OrderTrackingProviderAddress(
                address.Name,
                order.Phone,
                isTurkey ? address.Province ?? address.City : address.City,
                isTurkey ? address.City : null,
                null,
                null,
                address.AddressLine,
                address.PostalCode);
        }

        private static OrderTrackingProviderItem MapItem(ShopifySiteOrderLine line, OrderTrackingOrderState state)
        {
            var unitPrice = (double)line.UnitPrice;
            var vatRate = (double)line.VatRate;
            var unitPriceExcludingVat = vatRate > 0 ? unitPrice / (1d + vatRate / 100d) : unitPrice;
            var isReturnable = state is not (OrderTrackingOrderState.Cancelled or OrderTrackingOrderState.Refunded);

            return new OrderTrackingProviderItem(
                line.Id,
                line.ProductName,
                line.Sku,
                null,
                line.Quantity,
                isReturnable ? line.Quantity : 0,
                unitPriceExcludingVat,
                unitPrice - unitPriceExcludingVat,
                vatRate,
                line.ImageUrl,
                0,
                null,
                line.VariantName is null ? [] : [line.VariantName]);
        }
    }
}
