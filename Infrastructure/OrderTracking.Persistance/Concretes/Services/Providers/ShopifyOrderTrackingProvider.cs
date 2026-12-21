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
    /// Shopify siparişini (<see cref="ShopifySiteOrder"/>) sipariş takip modeline çevirir: Sipariş Takip &amp; İade'nin takip ekranı,
    /// sipariş bağlantısı ve iade talebi ile Web Sitesi AI Asistanı'nın sipariş durumu ve iptali okur.
    /// </summary>
    public sealed class ShopifyOrderTrackingProvider : IOrderTrackingOrderProvider
    {
        /// <summary>Kapıda ödemenin ödeme yöntemi adında geçen yazılar; Shopify ödeme türünü kodla vermez, adı mağaza yazar.</summary>
        private static readonly string[] CashOnDeliveryNames = ["cash on delivery", "(cod)", "kapıda", "kapida"];

        /// <summary>Havale / EFT gibi elle alınan ödemenin adında geçen yazılar (mağazanın yazdığı ad); iade hesaba yapılır.</summary>
        private static readonly string[] BankPaymentNames = ["bank deposit", "money order", "havale", "eft", "banka", "nakit", "cash"];

        /// <summary>Mağazanın panelde "ödendi" diye işaretlediği sipariş.</summary>
        private const string ManualGateway = "manual";

        private const string GiftCardGateway = "gift_card";

        /// <summary>Shopify'ın kendi ödeme kodlarının müşteriye gösterilen adı; mağazanın yazdığı adlar olduğu gibi gösterilir.</summary>
        private static readonly Dictionary<string, string> GatewayNames = new(StringComparer.OrdinalIgnoreCase)
        {
            ["shopify_payments"] = "Kredi Kartı",
            [GiftCardGateway] = "Hediye Kartı",
            [ManualGateway] = "Elle Girilen Ödeme",
            ["bogus"] = "Deneme Ödemesi",
        };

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
        private readonly IShopifyOrderDetailService _orderDetailService;

        public ShopifyOrderTrackingProvider(IShopifyOrderService orderService, IShopifyOrderDetailService orderDetailService)
        {
            _orderService = orderService;
            _orderDetailService = orderDetailService;
        }

        /// <inheritdoc />
        public string ProviderCode => OrderTrackingProviderCodes.Shopify;

        /// <inheritdoc />
        public async Task<OrderTrackingProviderOrder?> GetOrderAsync(
            Guid companyId,
            string orderNumber,
            CancellationToken cancellationToken = default)
            => await _orderService.FindOrderAsync(companyId, orderNumber, cancellationToken) is { } order ? Map(order) : null;

        /// <inheritdoc />
        public Task<int?> CountOrdersAsync(
            Guid companyId,
            DateTime startUtc,
            DateTime endUtc,
            CancellationToken cancellationToken = default)
            => _orderDetailService.CountOrdersAsync(companyId, startUtc, endUtc, cancellationToken);

        private static OrderTrackingProviderOrder Map(ShopifySiteOrder order)
        {
            var statusKey = ShopifyOrderStatusKeys.Resolve(order);
            var (state, statusName) = Statuses.GetValueOrDefault(statusKey, UnknownStatus);
            var package = order.MainPackage;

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
                MapPayment(order),
                IsCashOnDelivery(order) ? new OrderTrackingCashOnDelivery(null, order.Total) : null,
                order.Note,
                MapAddress(order),
                order.Lines.Select(line => MapItem(line, state)).ToList(),
                StatusKey: statusKey);
        }

        private static OrderTrackingProviderPayment? MapPayment(ShopifySiteOrder order)
        {
            if (order.PaymentNames.Count == 0)
                return null;

            var name = string.Join(", ", order.PaymentNames.Select(n => GatewayNames.GetValueOrDefault(n, n)).Distinct());
            return new OrderTrackingProviderPayment(ResolvePaymentType(order), null, name);
        }

        /// <summary>
        /// İadenin nereye yapılacağı: kapıda, havale ya da elle girilen ödemede hesaba (IBAN), yalnız hediye kartıyla ödenen
        /// siparişte hediye kartına, öteki ödeme sağlayıcılarında (Shopify Payments, iyzico, PayTR…) karta.
        /// </summary>
        private static string ResolvePaymentType(ShopifySiteOrder order)
        {
            if (IsCashOnDelivery(order) || order.PaymentNames.Any(IsBankPayment))
                return OrderTrackingPaymentTypeCodes.Bank;

            return order.PaymentNames.All(name => string.Equals(name, GiftCardGateway, StringComparison.OrdinalIgnoreCase))
                ? OrderTrackingPaymentTypeCodes.GiftCode
                : OrderTrackingPaymentTypeCodes.CreditCard;
        }

        private static bool IsBankPayment(string name) =>
            string.Equals(name, ManualGateway, StringComparison.OrdinalIgnoreCase)
            || BankPaymentNames.Any(part => name.Contains(part, StringComparison.OrdinalIgnoreCase));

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
