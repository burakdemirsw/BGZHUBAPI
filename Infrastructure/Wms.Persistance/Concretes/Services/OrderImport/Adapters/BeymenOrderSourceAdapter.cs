using System;
using System.Collections.Generic;
using System.Globalization;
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
    /// Beymen gönderilerini (shipment) WMS aktarım modeline çevirir. Bir gönderi = bir WMS siparişi.
    /// Beymen servisi ham JSON döndüğü için önce <see cref="BeymenOrderResponse"/>'a çözülür.
    /// Ürün modeli model kodu + satıcı renk kodu içerdiğinden varyant doğrudan bu kodlarla açılır.
    /// </summary>
    public sealed class BeymenOrderSourceAdapter : IWmsOrderSourceAdapter
    {
        private const int PageSize = 100;
        private readonly IBeymenService _beymenService;

        public BeymenOrderSourceAdapter(IBeymenService beymenService)
        {
            _beymenService = beymenService;
        }

        public string ProviderCode => "beymen";

        /// <summary>Beymen tarih filtresi gün hassasiyetindedir; çok geniş aralık sayfa sayısını şişirir.</summary>
        public TimeSpan MaxWindow => TimeSpan.FromDays(30);

        public async Task<WmsOrderSourcePage> FetchAsync(Guid companyId, DateTime windowStart, DateTime windowEnd, WmsOrderSourceCursor cursor, CancellationToken cancellationToken = default)
        {
            var result = await _beymenService.GetOrdersAsync(companyId, new BeymenOrderQuery(StartDate: windowStart, EndDate: windowEnd, Page: cursor.Page, Size: PageSize), cancellationToken);
            if (!result.Success)
                throw new InvalidOperationException(result.ErrorMessage ?? "Beymen sipariş listesi alınamadı.");

            var response = WmsOrderSourceJson.Deserialize<BeymenOrderResponse>(result.DataJson);
            var orders = response?.Items ?? [];
            var hasMore = orders.Count > 0 && int.TryParse(response?.PageCount, NumberStyles.Integer, CultureInfo.InvariantCulture, out var pageCount) && cursor.Page + 1 < pageCount;

            return new WmsOrderSourcePage(orders.Select(Map).ToList(), hasMore, new WmsOrderSourceCursor(cursor.Page + 1));
        }

        public async Task<IReadOnlyList<WmsOrderImportRequest>> FetchByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
        {
            var result = await _beymenService.GetOrdersAsync(companyId, new BeymenOrderQuery(OrderNumber: orderNumber), cancellationToken);
            if (!result.Success)
                throw new InvalidOperationException(result.ErrorMessage ?? "Beymen sipariş sorgusu başarısız.");

            var response = WmsOrderSourceJson.Deserialize<BeymenOrderResponse>(result.DataJson);
            return (response?.Items ?? []).Select(Map).ToList();
        }

        internal static WmsOrderImportRequest Map(BeymenOrder order)
        {
            var shipmentNumber = WmsImportText.Trim(order.ShipmentNumber);
            var orderNumber = WmsImportText.FirstNonEmpty(order.OrderNumber, order.MpOrderId, order.OrderId, shipmentNumber, order.Id) ?? string.Empty;
            var key = WmsImportText.FirstNonEmpty(shipmentNumber, order.Id, orderNumber) ?? orderNumber;
            var shipment = order.ShipmentAddress;
            var invoice = order.InvoiceAddress;
            var isCancelled = order.CanceledDateTime.HasValue;

            var customer = new WmsImportCustomer(
                ExternalCustomerId: null,
                FirstName: null,
                LastName: null,
                FullName: WmsImportText.FirstNonEmpty(order.CustomerName, shipment?.CustomerName),
                Email: shipment?.Email ?? invoice?.Email,
                Phone: order.CustomerPhoneNumber ?? shipment?.Phone)
            {
                IdentityNumber = invoice?.TcIdentityNumber,
                TaxNumber = invoice?.TaxNumber,
                TaxOffice = invoice?.TaxHouse,
                CompanyName = invoice?.Company,
                IsCorporate = !string.IsNullOrWhiteSpace(invoice?.TaxNumber)
            };

            var lines = order.ShipmentLines.Select(line =>
            {
                var quantity = Math.Max(1, line.Quantity ?? 1);
                var product = line.Product;
                return new WmsImportLine(
                    ExternalLineId: WmsImportText.FirstNonEmpty(line.Id, line.OrderLineId),
                    Barcode: product?.Barcode,
                    StockCode: product?.StockCode,
                    ProductName: product?.Name,
                    Quantity: quantity,
                    UnitPriceGross: line.Price ?? 0m,
                    VatRate: line.VatRate ?? 0m)
                {
                    ModelCode = product?.ModelCode,
                    ExternalProductId = product?.Id ?? line.ProductId,
                    ColorCode = product?.MerchantColorCode,
                    ColorName = WmsImportText.FirstNonEmpty(product?.Color, product?.PlatformColor?.Name),
                    SizeName = WmsImportText.FirstNonEmpty(product?.Size?.Name, product?.Size?.Code),
                    ImageUrl = product?.Images.FirstOrDefault(),
                    UnitDiscount = line.CouponPrice ?? 0m,
                    CommissionRate = line.Commission,
                    SourceStatus = line.Status,
                    CancelledQuantity = isCancelled ? quantity : 0,
                    CurrencyCode = line.CurrencyCode ?? order.CurrencyCode
                };
            }).ToList();

            return new WmsOrderImportRequest(
                SourceProvider: "beymen",
                CompanyExtensionId: null,
                SyncSource: (byte)WmsSyncSource.Service,
                SourceOrderKey: key,
                DocumentNumber: orderNumber,
                OrderDate: order.OrderDate ?? DateTime.UtcNow,
                Customer: customer,
                Lines: lines)
            {
                ExternalOrderId = WmsImportText.FirstNonEmpty(order.OrderId, order.OrderNumber),
                ExternalPackageId = shipmentNumber,
                SourceStatus = order.ShipmentStatus?.ToString(CultureInfo.InvariantCulture),
                AgreedDeliveryDate = order.MaxPermittedShippingTime,
                CurrencyCode = order.CurrencyCode ?? WmsDefaults.LocalCurrencyCode,
                IsCommercial = customer.IsCorporate,
                IsGiftBoxRequested = order.IsMultipleGiftPackage == true || order.ShipmentLines.Any(l => l.Gift == true),
                GiftMessage = order.ShipmentLines.Select(l => l.GiftNote).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)),
                ShippingAddress = MapAddress(shipment),
                BillingAddress = MapAddress(invoice),
                Cargo = new WmsImportCargo(order.ShipmentProvider, order.ShipmentTrackingNumber, order.ShipmentTrackingUrl)
                {
                    SenderNumber = shipmentNumber,
                    Deci = order.ShipmentLines.Any(l => l.Desi.HasValue) ? order.ShipmentLines.Sum(l => l.Desi ?? 0m) : null,
                    DeliveredDate = order.CustomerDeliveryDate
                },
                RawPayload = WmsOrderSourceJson.Serialize(order)
            };
        }

        private static WmsImportAddress? MapAddress(BeymenAddress? address)
        {
            if (address is null)
                return null;

            return new WmsImportAddress(WmsImportText.Trim(address.Address) ?? "-", null, null, address.CustomerName, address.Phone)
            {
                ExternalAddressId = WmsImportText.FirstNonEmpty(address.Id, address.ExternalId),
                CompanyName = address.Company,
                CountryCode = "TR",
                CityName = address.City,
                DistrictName = address.District,
                QuarterName = address.Neighborhood,
                PostalCode = address.Postcode,
                TaxOffice = address.TaxHouse,
                TaxNumber = address.TaxNumber,
                IdentityNumber = address.TcIdentityNumber
            };
        }
    }
}
