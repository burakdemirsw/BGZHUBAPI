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
    /// ikas siparişini (<see cref="IkasOrder"/>, Admin GraphQL <c>listOrder</c>) sipariş takip modeline çevirir.
    ///
    /// Fiyatlar: ikas satırdaki <c>price</c> / <c>finalPrice</c>'ı <b>birim</b> ve <b>KDV dahil</b> verir
    /// (WMS aktarımındaki <c>IkasOrderSourceAdapter</c> ile aynı yorum); müşterinin ödediği indirimli birim fiyat
    /// <c>finalPrice</c>'tır. KDV hariç tutar satırın KDV oranından (<c>taxValue</c>, yoksa varyantınki) geri hesaplanır.
    ///
    /// Durum: sipariş durumu (<c>status</c>) iptal / iade / taslak bilgisini, paket durumu (<c>orderPackageStatus</c>)
    /// gönderim aşamasını taşır. Kısmi iptalde sipariş iadeye kapanmaz; iptal / iade edilmiş satırlar satır
    /// bazında iade dışı kalır.
    ///
    /// ikas görsel kimliğinden (<c>mainImageId</c>) adres üretmenin belgelenmiş bir yolu olmadığı için satır
    /// görseli boş döner.
    /// </summary>
    public sealed class IkasOrderTrackingProvider : IOrderTrackingOrderProvider
    {
        /// <summary>
        /// Satırı iade dışı bırakan satır durumları: iptal edilmiş ya da iadesi ikas'ta başlamış / yapılmış adet
        /// burada ikinci kez iade edilemez.
        /// </summary>
        private static readonly HashSet<OrderLineItemStatusEnum> NotReturnableLineStatuses =
        [
            OrderLineItemStatusEnum.CANCELLED,
            OrderLineItemStatusEnum.CANCEL_REQUESTED,
            OrderLineItemStatusEnum.REFUNDED,
            OrderLineItemStatusEnum.REFUND_REQUESTED,
            OrderLineItemStatusEnum.REFUND_REQUEST_ACCEPTED,
            OrderLineItemStatusEnum.RETURN_PARCEL_WAITING,
            OrderLineItemStatusEnum.RETURN_IN_TRANSIT,
            OrderLineItemStatusEnum.RETURN_DELIVERED
        ];

        /// <summary>Müşteriye paket durumu yerine sipariş durumu gösterilen sipariş durumları.</summary>
        private static readonly HashSet<OrderStatusEnum> OrderLevelStatuses =
        [
            OrderStatusEnum.CANCELLED,
            OrderStatusEnum.PARTIALLY_CANCELLED,
            OrderStatusEnum.REFUNDED,
            OrderStatusEnum.PARTIALLY_REFUNDED,
            OrderStatusEnum.REFUND_REQUESTED,
            OrderStatusEnum.REFUND_REJECTED
        ];

        /// <summary>Sipariş sayısına giren durumlar; iptal edilmiş, taslak ve ödemesi süren siparişler girmez.</summary>
        private static readonly string[] CountedOrderStatuses =
        [
            nameof(OrderStatusEnum.CREATED),
            nameof(OrderStatusEnum.PARTIALLY_CANCELLED),
            nameof(OrderStatusEnum.PARTIALLY_REFUNDED),
            nameof(OrderStatusEnum.REFUNDED),
            nameof(OrderStatusEnum.REFUND_REQUESTED),
            nameof(OrderStatusEnum.REFUND_REJECTED)
        ];

        private readonly IIkasService _ikasService;

        public IkasOrderTrackingProvider(IIkasService ikasService)
        {
            _ikasService = ikasService;
        }

        /// <inheritdoc />
        public string ProviderCode => OrderTrackingProviderCodes.Ikas;

        /// <inheritdoc />
        public async Task<OrderTrackingProviderOrder?> GetOrderAsync(
            Guid companyId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            var orders = await _ikasService.GetOrderByOrderNumberAsync(companyId, orderNumber, cancellationToken);
            var order = orders.FirstOrDefault();

            return order is null ? null : Map(order, orderNumber);
        }

        /// <inheritdoc />
        public async Task<int?> CountOrdersAsync(
            Guid companyId,
            DateTime startUtc,
            DateTime endUtc,
            CancellationToken cancellationToken = default)
        {
            // Toplam sayı listenin kendisinde döner; tek sipariş istemek yeterlidir. Bitiş anı aralığa girmez.
            var page = await _ikasService.GetOrdersAsync(
                companyId,
                new IkasOrderQuery(StartDate: startUtc, EndDate: endUtc.AddMilliseconds(-1), Limit: 1, OrderStatuses: CountedOrderStatuses),
                cancellationToken);

            return page.TotalCount;
        }

        private static OrderTrackingProviderOrder Map(IkasOrder order, string requestedOrderNumber)
        {
            var state = ResolveState(order);
            var items = order.OrderLineItems.Select(item => MapItem(item, state)).ToList();
            var package = order.OrderPackages.FirstOrDefault(p => Trim(p.TrackingInfo?.TrackingNumber) is not null)
                          ?? order.OrderPackages.FirstOrDefault();
            var cargoAmount = (double)order.ShippingLines.Sum(line => line.FinalPrice);
            var payment = order.PaymentMethods.OrderByDescending(method => method.Price).FirstOrDefault();

            var totalExcludingVat = RoundAmount(items.Sum(i => i.UnitPriceExcludingVat * i.Quantity));
            var totalVat = RoundAmount(items.Sum(i => i.UnitVat * i.Quantity));
            var grandTotal = (double)(order.TotalFinalPrice ?? order.TotalPrice ?? 0m);
            if (grandTotal <= 0)
                grandTotal = RoundAmount(totalExcludingVat + totalVat + cargoAmount);

            return new OrderTrackingProviderOrder(
                Trim(order.OrderNumber) ?? requestedOrderNumber,
                ResolveCustomerName(order),
                Trim(order.Customer?.Email),
                FromUnixMilliseconds(order.OrderedAt != 0 ? order.OrderedAt : order.CreatedAt),
                state,
                (int)state,
                ResolveStatusName(order),
                Trim(package?.TrackingInfo?.CargoCompany),
                Trim(package?.TrackingInfo?.TrackingNumber),
                Trim(package?.TrackingInfo?.TrackingLink),
                // ikas fatura tarihi ve görüntüleme adresi vermez; yalnızca numara gösterilir.
                order.Invoices.Select(invoice => Trim(invoice.InvoiceNumber)).FirstOrDefault(number => number is not null),
                null,
                null,
                grandTotal,
                totalExcludingVat,
                totalVat,
                cargoAmount,
                payment is null
                    ? null
                    : new OrderTrackingProviderPayment(
                        IkasPaymentTypeMap.ResolveCode(payment.Type),
                        null,
                        IkasPaymentTypeMap.ResolveName(payment.Type) ?? Trim(payment.PaymentGatewayName)),
                ResolveCashOnDelivery(order),
                Trim(order.Note),
                MapAddress(order),
                items,
                StatusKey: IkasOrderStatusKeys.Resolve(order));
        }

        /// <summary>
        /// Durum sınıfı: önce sipariş durumu (iptal, iade, taslak), sonra paket durumu okunur. Hiç paketlenmemiş
        /// (<c>UNFULFILLED</c>) sipariş henüz hazırlanmamış sayılır.
        /// </summary>
        private static OrderTrackingOrderState ResolveState(IkasOrder order)
        {
            switch (order.Status)
            {
                case OrderStatusEnum.CANCELLED:
                    return OrderTrackingOrderState.Cancelled;
                case OrderStatusEnum.REFUNDED:
                    return OrderTrackingOrderState.Refunded;
                case OrderStatusEnum.DRAFT:
                case OrderStatusEnum.WAITING_UPSELL_ACTION:
                    return OrderTrackingOrderState.Received;
            }

            return (order.OrderPackageStatus ?? string.Empty).Trim().ToUpperInvariant() switch
            {
                "" or "UNFULFILLED" => OrderTrackingOrderState.Received,
                "DELIVERED" => OrderTrackingOrderState.Delivered,
                "CANCELLED" => OrderTrackingOrderState.Cancelled,
                "REFUNDED" => OrderTrackingOrderState.Refunded,
                _ => OrderTrackingOrderState.InProgress
            };
        }

        /// <summary>İptal / iade gibi sipariş düzeyindeki durumlar öne çıkar; diğerlerinde paketin aşaması gösterilir.</summary>
        private static string? ResolveStatusName(IkasOrder order) =>
            OrderLevelStatuses.Contains(order.Status) || string.IsNullOrWhiteSpace(order.OrderPackageStatus)
                ? IkasStatusNameMap.Resolve(order.Status.ToString())
                : IkasStatusNameMap.Resolve(order.OrderPackageStatus);

        private static string? ResolveCustomerName(IkasOrder order) =>
            Trim(order.Customer?.FullName)
            ?? JoinName(order.Customer?.FirstName, order.Customer?.LastName)
            ?? JoinName(order.ShippingAddress?.FirstName, order.ShippingAddress?.LastName);

        /// <summary>
        /// Kapıda ödeme: ödeme satırlarından biri kapıda ödemeyse sipariş kapıda ödemelidir; tahsil edilecek tutar
        /// bu satırların tutarıdır (karma ödemede yalnızca kapıda ödenecek kısım), gelmezse siparişin genel toplamı.
        /// </summary>
        private static OrderTrackingCashOnDelivery? ResolveCashOnDelivery(IkasOrder order)
        {
            var codPayments = order.PaymentMethods
                .Where(method => IkasPaymentTypeMap.IsCashOnDelivery(method.Type))
                .ToList();

            if (codPayments.Count == 0)
                return null;

            var amount = codPayments.Sum(method => method.Price);
            if (amount <= 0)
                amount = order.TotalFinalPrice ?? order.TotalPrice ?? 0m;

            bool? isCash = codPayments.All(method => method.Type == PaymentMethodTypeEnum.CASH_ON_DELIVERY)
                ? true
                : codPayments.All(method => method.Type == PaymentMethodTypeEnum.CREDIT_CARD_ON_DELIVERY)
                    ? false
                    : null;

            return new OrderTrackingCashOnDelivery(isCash, Math.Round(amount, 2, MidpointRounding.AwayFromZero));
        }

        /// <summary>
        /// Teslimat adresi: açık adres iki satırın birleşimidir (ikas mahalleyi ayrı alanda tutmaz, adres satırına
        /// yazar). Telefon adreste yoksa müşterinin telefonu kullanılır.
        /// </summary>
        private static OrderTrackingProviderAddress? MapAddress(IkasOrder order)
        {
            var address = order.ShippingAddress;
            if (address is null)
                return null;

            var fullAddress = string.Join(" ", new[] { Trim(address.AddressLine1), Trim(address.AddressLine2) }
                .Where(part => part is not null));

            return new OrderTrackingProviderAddress(
                JoinName(address.FirstName, address.LastName),
                Trim(address.Phone) ?? Trim(order.Customer?.Phone),
                Trim(address.City?.Name),
                Trim(address.District?.Name),
                null,
                null,
                fullAddress.Length == 0 ? null : fullAddress,
                Trim(address.PostalCode));
        }

        /// <summary>
        /// Satır: birim fiyat KDV dahil <c>finalPrice</c> (yoksa <c>price</c>); KDV hariç tutar orandan geri
        /// hesaplanır. İptal / iade edilmiş satırın ve iptal edilmiş siparişin iade edilebilir adedi 0'dır.
        /// </summary>
        private static OrderTrackingProviderItem MapItem(IkasOrderLineItem item, OrderTrackingOrderState orderState)
        {
            var unitPrice = (double)(item.FinalPrice ?? item.Price ?? 0m);
            var vatRate = item.TaxValue ?? item.Variant?.TaxValue ?? 0d;
            var unitPriceExcludingVat = vatRate > 0 ? unitPrice / (1d + vatRate / 100d) : unitPrice;

            var isReturnable = orderState is not (OrderTrackingOrderState.Cancelled or OrderTrackingOrderState.Refunded)
                               && !(item.Status is { } status && NotReturnableLineStatuses.Contains(status));

            return new OrderTrackingProviderItem(
                item.Id,
                Trim(item.Variant?.Name),
                Trim(item.Variant?.Sku),
                (item.Variant?.BarcodeList ?? []).Select(Trim).FirstOrDefault(barcode => barcode is not null),
                item.Quantity,
                isReturnable ? Math.Max(0, item.Quantity) : 0,
                unitPriceExcludingVat,
                unitPrice - unitPriceExcludingVat,
                vatRate,
                null,
                item.Status is { } code ? (int)code : 0,
                IkasStatusNameMap.Resolve(item.Status?.ToString()),
                MapOptions(item.Variant),
                Trim(item.Variant?.ProductId));
        }

        /// <summary>Varyant değerleri "Renk: Siyah" biçiminde; tip adı yoksa yalnızca değer.</summary>
        private static List<string> MapOptions(IkasOrderVariant? variant) =>
            (variant?.VariantValues ?? [])
                .Select(value => (Type: Trim(value.VariantTypeName), Value: Trim(value.VariantValueName)))
                .Where(value => value.Value is not null)
                .Select(value => value.Type is null ? value.Value! : $"{value.Type}: {value.Value}")
                .ToList();

        private static DateTime? FromUnixMilliseconds(long milliseconds) =>
            milliseconds > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).UtcDateTime : null;

        private static string? JoinName(string? firstName, string? lastName)
        {
            var joined = string.Join(" ", new[] { Trim(firstName), Trim(lastName) }.Where(part => part is not null));
            return joined.Length == 0 ? null : joined;
        }

        private static double RoundAmount(double value) =>
            Math.Round(value, 2, MidpointRounding.AwayFromZero);

        private static string? Trim(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
