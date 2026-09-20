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
    /// Boyner sipariş paketlerini WMS aktarım modeline çevirir (Trendyol ile aynı sözleşme: unix ms tarih, page/size).
    /// </summary>
    public sealed class BoynerOrderSourceAdapter : IWmsOrderSourceAdapter
    {
        private const int PageSize = 100;
        private readonly IBoynerService _boynerService;

        public BoynerOrderSourceAdapter(IBoynerService boynerService)
        {
            _boynerService = boynerService;
        }

        public string ProviderCode => "boyner";

        public TimeSpan MaxWindow => TimeSpan.FromDays(14);

        public async Task<WmsOrderSourcePage> FetchAsync(Guid companyId, DateTime windowStart, DateTime windowEnd, WmsOrderSourceCursor cursor, CancellationToken cancellationToken = default)
        {
            var response = await _boynerService.GetOrdersAsync(companyId, new BoynerOrderQuery(StartDate: windowStart, EndDate: windowEnd, Page: cursor.Page, Size: PageSize), cancellationToken);
            var orders = response?.Content ?? [];
            var hasMore = response?.TotalPages is int totalPages && cursor.Page + 1 < totalPages && orders.Count > 0;

            return new WmsOrderSourcePage(orders.Select(Map).ToList(), hasMore, new WmsOrderSourceCursor(cursor.Page + 1));
        }

        public async Task<IReadOnlyList<WmsOrderImportRequest>> FetchByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
        {
            var response = await _boynerService.GetOrdersAsync(companyId, new BoynerOrderQuery(OrderNumber: orderNumber), cancellationToken);
            return (response?.Content ?? []).Select(Map).ToList();
        }

        internal static WmsOrderImportRequest Map(BoynerOrder order)
        {
            var packageNumber = WmsImportText.Trim(order.PackageNumber);
            var orderNumber = WmsImportText.FirstNonEmpty(order.OrderNumber, order.OrderId?.ToString(CultureInfo.InvariantCulture), packageNumber) ?? string.Empty;
            var key = WmsImportText.FirstNonEmpty(packageNumber, order.Id?.ToString(CultureInfo.InvariantCulture), orderNumber) ?? orderNumber;
            var shipment = order.ShipmentAddress;
            var invoice = order.InvoiceAddress;

            var customer = new WmsImportCustomer(
                ExternalCustomerId: order.CustomerId?.ToString(CultureInfo.InvariantCulture),
                FirstName: null,
                LastName: null,
                FullName: WmsImportText.FirstNonEmpty(order.CustomerFullName, shipment?.FullName),
                Email: order.CustomerEmail,
                Phone: shipment?.Phone ?? invoice?.Phone)
            {
                IdentityNumber = order.TcIdentityNumber,
                TaxNumber = invoice?.TaxNumber ?? order.TaxNumber,
                TaxOffice = invoice?.TaxOffice,
                CompanyName = order.Commercial == true ? invoice?.Company : null,
                IsCorporate = order.Commercial == true
            };

            var lines = order.Lines.Select(line => new WmsImportLine(
                ExternalLineId: line.Id?.ToString(CultureInfo.InvariantCulture),
                Barcode: line.Barcode,
                StockCode: line.MerchantSku,
                ProductName: line.ProductName,
                Quantity: Math.Max(1, line.Quantity ?? 1),
                UnitPriceGross: line.Price ?? 0m,
                VatRate: ResolveVatRate(line))
            {
                ModelCode = line.ProductCode,
                ExternalProductId = line.Sku,
                ColorName = line.ProductColor,
                SizeName = line.ProductSize,
                UnitDiscount = line.Discount ?? 0m,
                SourceStatus = line.OrderLineItemStatusName,
                CancelledQuantity = IsCancelledStatus(line.OrderLineItemStatusName) ? line.Quantity ?? 0 : 0,
                CurrencyCode = line.CurrencyCode ?? order.CurrencyCode
            }).ToList();

            var cargoProvider = WmsImportText.FirstNonEmpty(order.CargoProviderName, order.Lines.Select(l => l.CargoProviderName).FirstOrDefault(p => !string.IsNullOrWhiteSpace(p)));

            return new WmsOrderImportRequest(
                SourceProvider: "boyner",
                CompanyExtensionId: null,
                SyncSource: (byte)WmsSyncSource.Service,
                SourceOrderKey: key,
                DocumentNumber: orderNumber,
                OrderDate: WmsImportText.FromUnixMilliseconds(order.OrderDate) ?? DateTime.UtcNow,
                Customer: customer,
                Lines: lines)
            {
                ExternalOrderId = WmsImportText.FirstNonEmpty(order.OrderId?.ToString(CultureInfo.InvariantCulture), order.OrderNumber),
                ExternalPackageId = packageNumber,
                SourceStatus = order.ShipmentPackageStatus ?? order.Status,
                SourceLastModifiedDate = WmsImportText.FromUnixMilliseconds(order.LastModifiedDate),
                AgreedDeliveryDate = WmsImportText.FromUnixMilliseconds(order.AgreedDeliveryDate),
                CurrencyCode = order.CurrencyCode ?? WmsDefaults.LocalCurrencyCode,
                IsCommercial = order.Commercial == true,
                ShippingAddress = MapAddress(shipment),
                BillingAddress = MapAddress(invoice),
                Cargo = new WmsImportCargo(cargoProvider, order.CargoTrackingNumber, order.CargoTrackingLink)
                {
                    SenderNumber = order.CargoSenderNumber,
                    DeliveryType = order.DeliveryType,
                    IsFastDelivery = order.FastDelivery == true,
                    EstimatedDeliveryEndDate = order.Lines.Select(l => l.EstimatedDeliveryEndDate).FirstOrDefault(d => d.HasValue),
                    ShippedDate = WmsImportText.FromUnixMilliseconds(order.OriginShipmentDate)
                },
                RawPayload = WmsOrderSourceJson.Serialize(order)
            };
        }

        /// <summary>
        /// Boyner satırda KDV oranını ayrı bir alanda vermez; birim fiyat ve <c>vatBaseAmount</c> varsa
        /// oran türetilir. Alanın anlamı sağlayıcı tarafında net belgelenmediği için sonuç yalnızca
        /// geçerli bir KDV oranı aralığına (0, 100] düşerse kullanılır; aksi halde 0 dönülür ve aktarım
        /// ayardaki varsayılan oranı yazar. Böylece hatalı veri satır tutarlarını bozmaz.
        /// </summary>
        private static decimal ResolveVatRate(BoynerOrderLine line)
        {
            if (line.Price is not > 0 || line.VatBaseAmount is not > 0 || line.VatBaseAmount >= line.Price)
                return 0m;

            var rate = Math.Round((line.Price.Value / line.VatBaseAmount.Value - 1m) * 100m, 0);
            return rate > 0m && rate <= 100m ? rate : 0m;
        }

        private static WmsImportAddress? MapAddress(BoynerAddress? address)
        {
            if (address is null)
                return null;

            var line = WmsImportText.FirstNonEmpty(
                address.FullAddress,
                string.Join(" ", new[] { address.Address1, address.Address2 }.Where(p => !string.IsNullOrWhiteSpace(p))));

            return new WmsImportAddress(line ?? "-", null, null, address.FullName, address.Phone)
            {
                ExternalAddressId = address.Id?.ToString(CultureInfo.InvariantCulture),
                CompanyName = address.Company,
                CountryCode = address.CountryCode,
                CityName = address.CityName,
                DistrictName = address.DistrictName,
                QuarterName = address.NeighborhoodName,
                PostalCode = address.PostalCode,
                TaxOffice = address.TaxOffice,
                TaxNumber = address.TaxNumber
            };
        }

        private static bool IsCancelledStatus(string? status)
            => status is not null && (status.Contains("cancel", StringComparison.OrdinalIgnoreCase) || status.Contains("unsupplied", StringComparison.OrdinalIgnoreCase));
    }
}
