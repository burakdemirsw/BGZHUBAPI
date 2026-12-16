using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Wms.Application.DTOs.OrderImport;
using Wms.Application.Services;
using Wms.Domain.Enums;

namespace Wms.Persistance.Concretes.Services.OrderImport.Adapters
{
    /// <summary>
    /// İkas listOrder sonucunu WMS aktarım modeline çevirir. Bir sipariş = bir WMS siparişi; paket numarası
    /// ilk orderPackage'dan alınır. Satır fiyatları birim ve KDV dahildir; kargo ücreti shippingLines'tan hizmet satırı olur.
    /// </summary>
    public sealed class IkasOrderSourceAdapter : IWmsOrderSourceAdapter
    {
        private const int PageSize = 200;
        private readonly IIkasService _ikasService;

        public IkasOrderSourceAdapter(IIkasService ikasService)
        {
            _ikasService = ikasService;
        }

        public string ProviderCode => "ikas";

        public TimeSpan MaxWindow => TimeSpan.FromDays(30);

        public async Task<WmsOrderSourcePage> FetchAsync(Guid companyId, DateTime windowStart, DateTime windowEnd, WmsOrderSourceCursor cursor, CancellationToken cancellationToken = default)
        {
            // İkas sayfaları 1'den başlar.
            var page = Math.Max(1, cursor.Page);
            var result = await _ikasService.GetOrdersAsync(companyId, new IkasOrderQuery(StartDate: windowStart, EndDate: windowEnd, Page: page, Limit: PageSize), cancellationToken);
            var orders = result.Orders.Select(Map).ToList();

            return new WmsOrderSourcePage(orders, result.HasNext && result.Orders.Count > 0, new WmsOrderSourceCursor(page + 1));
        }

        /// <summary>
        /// Siparişi numarasıyla okur. ikas'ın sipariş kimliği (GUID) verilirse kimlikle okunur: bildirimde (webhook) yalnız kimlik
        /// gelebilir.
        /// </summary>
        public async Task<IReadOnlyList<WmsOrderImportRequest>> FetchByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
        {
            var key = orderNumber.Trim();
            var orders = Guid.TryParse(key, out _)
                ? (await _ikasService.GetOrdersAsync(companyId, new IkasOrderQuery(OrderId: key, Page: 1, Limit: 1), cancellationToken)).Orders
                : await _ikasService.GetOrderByOrderNumberAsync(companyId, key, cancellationToken);
            return orders.Select(Map).ToList();
        }

        internal static WmsOrderImportRequest Map(IkasOrder order)
        {
            var package = order.OrderPackages.FirstOrDefault();
            var tracking = package?.TrackingInfo;
            var payment = order.PaymentMethods.FirstOrDefault();
            var isOrderCancelled = order.Status == OrderStatusEnum.CANCELLED;

            var customer = new WmsImportCustomer(
                ExternalCustomerId: order.CustomerId ?? order.Customer?.Id,
                FirstName: order.Customer?.FirstName ?? order.ShippingAddress?.FirstName,
                LastName: order.Customer?.LastName ?? order.ShippingAddress?.LastName,
                FullName: order.Customer?.FullName,
                Email: order.Customer?.Email,
                Phone: order.Customer?.Phone ?? order.ShippingAddress?.Phone)
            {
                IdentityNumber = order.BillingAddress?.IdentityNumber,
                TaxNumber = order.BillingAddress?.TaxNumber,
                TaxOffice = order.BillingAddress?.TaxOffice,
                CompanyName = order.BillingAddress?.Company,
                IsCorporate = !string.IsNullOrWhiteSpace(order.BillingAddress?.TaxNumber),
                AcceptsMarketing = order.Customer?.NotificationsAccepted,
                LanguageCode = order.Customer?.PreferredLanguage
            };

            var lines = order.OrderLineItems.Select(item =>
            {
                var unitPrice = item.Price ?? item.FinalPrice ?? 0m;
                var finalPrice = item.FinalPrice ?? unitPrice;
                var isCancelled = isOrderCancelled || item.Status == OrderLineItemStatusEnum.CANCELLED;

                return new WmsImportLine(
                    ExternalLineId: item.Id,
                    Barcode: item.Variant?.BarcodeList.FirstOrDefault(),
                    StockCode: item.Variant?.Sku,
                    ProductName: item.Variant?.Name,
                    Quantity: Math.Max(1, item.Quantity),
                    UnitPriceGross: unitPrice,
                    VatRate: 0m)
                {
                    // Ürünün numarası (Ticimax'teki UrunKartiID gibi); eski kayıtlarda yoksa varyantınki.
                    ExternalProductId = WmsImportText.FirstNonEmpty(item.Variant?.ProductId, item.Variant?.Id),
                    UnitDiscount = Math.Max(0m, unitPrice - finalPrice),
                    SourceStatus = item.Status?.ToString(),
                    CancelledQuantity = isCancelled ? Math.Max(1, item.Quantity) : 0,
                    CurrencyCode = order.CurrencyCode
                };
            }).ToList();

            return new WmsOrderImportRequest(
                SourceProvider: "ikas",
                CompanyExtensionId: null,
                SyncSource: (byte)WmsSyncSource.Service,
                SourceOrderKey: order.Id,
                DocumentNumber: WmsImportText.FirstNonEmpty(order.OrderNumber, order.Id) ?? order.Id,
                OrderDate: WmsImportText.FromUnixMilliseconds(order.OrderedAt != 0 ? order.OrderedAt : order.CreatedAt) ?? DateTime.UtcNow,
                Customer: customer,
                Lines: lines)
            {
                ExternalOrderId = order.Id,
                ExternalPackageId = WmsImportText.FirstNonEmpty(package?.OrderPackageNumber, package?.Id),
                SourceStatus = isOrderCancelled ? order.Status.ToString() : WmsImportText.FirstNonEmpty(package?.OrderPackageFulfillStatus?.ToString(), order.OrderPackageStatus, order.Status.ToString()),
                AgreedDeliveryDate = WmsImportText.FromUnixMilliseconds(order.DueDate),
                SalesChannel = order.SalesChannel?.Name,
                CurrencyCode = string.IsNullOrWhiteSpace(order.CurrencyCode) ? WmsDefaults.LocalCurrencyCode : order.CurrencyCode,
                SourcePaymentMethod = payment?.Type.ToString(),
                IsCashOnDelivery = payment?.Type is PaymentMethodTypeEnum.CASH_ON_DELIVERY or PaymentMethodTypeEnum.CREDIT_CARD_ON_DELIVERY,
                IsCommercial = customer.IsCorporate,
                IsGiftBoxRequested = order.IsGiftPackage == true,
                GiftMessage = order.GiftPackageNote,
                CustomerNote = order.Note,
                ShippingAddress = MapAddress(order.ShippingAddress),
                BillingAddress = MapAddress(order.BillingAddress),
                ShippingFee = order.ShippingLines.Sum(s => s.FinalPrice),
                Cargo = tracking is null && package is null ? null : new WmsImportCargo(tracking?.CargoCompany, tracking?.TrackingNumber, tracking?.TrackingLink)
                {
                    SenderNumber = tracking?.Barcode,
                    DeliveryType = order.ShippingMethod?.ToString()
                },
                RawPayload = WmsOrderSourceJson.Serialize(order)
            };
        }

        private static WmsImportAddress? MapAddress(IkasOrderAddress? address)
        {
            if (address is null)
                return null;

            var line = string.Join(" ", new[] { address.AddressLine1, address.AddressLine2 }.Where(p => !string.IsNullOrWhiteSpace(p)));
            return new WmsImportAddress(line.Length == 0 ? "-" : line, address.FirstName, address.LastName, null, address.Phone)
            {
                ExternalAddressId = address.Id,
                CompanyName = address.Company,
                CountryCode = address.Country?.Iso2 ?? address.Country?.Code,
                StateName = address.State?.Name,
                CityName = address.City?.Name,
                DistrictName = address.District?.Name,
                PostalCode = address.PostalCode,
                TaxOffice = address.TaxOffice,
                TaxNumber = address.TaxNumber,
                IdentityNumber = address.IdentityNumber
            };
        }
    }
}
