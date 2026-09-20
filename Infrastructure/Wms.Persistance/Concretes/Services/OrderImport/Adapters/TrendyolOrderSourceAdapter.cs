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
    /// Trendyol sipariş paketlerini (GET /orders) WMS aktarım modeline çevirir.
    /// Bir paket = bir WMS siparişi; anahtar shipmentPackageId'dir. Satır fiyatları birim ve KDV dahildir.
    /// </summary>
    public sealed class TrendyolOrderSourceAdapter : IWmsOrderSourceAdapter
    {
        private const int PageSize = 200;
        private readonly ITrendyolService _trendyolService;

        public TrendyolOrderSourceAdapter(ITrendyolService trendyolService)
        {
            _trendyolService = trendyolService;
        }

        public string ProviderCode => "trendyol";

        /// <summary>Trendyol sipariş listesinde tarih aralığı en fazla 2 haftadır.</summary>
        public TimeSpan MaxWindow => TimeSpan.FromDays(14);

        public async Task<WmsOrderSourcePage> FetchAsync(Guid companyId, DateTime windowStart, DateTime windowEnd, WmsOrderSourceCursor cursor, CancellationToken cancellationToken = default)
        {
            var response = await _trendyolService.GetOrdersByDateRangeAsync(companyId, windowStart, windowEnd, cursor.Page, PageSize, null, cancellationToken);
            var orders = response?.Content ?? [];
            var hasMore = response?.TotalPages is int totalPages && cursor.Page + 1 < totalPages && orders.Count > 0;

            return new WmsOrderSourcePage(orders.Select(Map).ToList(), hasMore, new WmsOrderSourceCursor(cursor.Page + 1));
        }

        public async Task<IReadOnlyList<WmsOrderImportRequest>> FetchByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
        {
            var response = await _trendyolService.GetOrderByOrderNumberAsync(companyId, orderNumber, cancellationToken);
            return (response?.Content ?? []).Select(Map).ToList();
        }

        internal static WmsOrderImportRequest Map(TrendyolOrder order)
        {
            var packageId = order.ShipmentPackageId?.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var orderNumber = WmsImportText.FirstNonEmpty(order.OrderNumber, packageId) ?? string.Empty;
            var key = packageId ?? orderNumber;
            var shipment = order.ShipmentAddress;
            var invoice = order.InvoiceAddress;

            var customer = new WmsImportCustomer(
                ExternalCustomerId: order.CustomerId?.ToString(System.Globalization.CultureInfo.InvariantCulture),
                FirstName: order.CustomerFirstName,
                LastName: order.CustomerLastName,
                FullName: shipment?.FullName,
                Email: order.CustomerEmail,
                Phone: shipment?.Phone ?? invoice?.Phone)
            {
                IdentityNumber = order.IdentityNumber,
                TaxNumber = invoice?.TaxNumber ?? order.TaxNumber,
                TaxOffice = invoice?.TaxOffice,
                CompanyName = order.IsCommercial == true ? invoice?.Company : null,
                IsCorporate = order.IsCommercial == true
            };

            var lines = order.Lines.Select(line => new WmsImportLine(
                ExternalLineId: line.LineId?.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Barcode: line.Barcode,
                StockCode: line.StockCode,
                ProductName: line.ProductName,
                Quantity: Math.Max(1, line.Quantity ?? 1),
                UnitPriceGross: line.LineGrossAmount ?? line.LineUnitPrice ?? 0m,
                VatRate: line.VatRate ?? 0m)
            {
                ExternalProductId = line.ContentId?.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ColorName = line.ProductColor,
                SizeName = line.ProductSize,
                UnitDiscount = line.LineTotalDiscount ?? Math.Max(0m, (line.LineGrossAmount ?? 0m) - (line.LineUnitPrice ?? line.LineGrossAmount ?? 0m)),
                CommissionRate = line.Commission,
                SourceStatus = line.OrderLineItemStatusName,
                CancelReason = line.CancelReason,
                CancelledQuantity = IsCancelledStatus(line.OrderLineItemStatusName) ? line.Quantity ?? 0 : 0,
                CurrencyCode = line.CurrencyCode ?? order.CurrencyCode
            }).ToList();

            return new WmsOrderImportRequest(
                SourceProvider: "trendyol",
                CompanyExtensionId: null,
                SyncSource: (byte)WmsSyncSource.Service,
                SourceOrderKey: key,
                DocumentNumber: orderNumber,
                OrderDate: WmsImportText.FromUnixMilliseconds(order.OrderDate) ?? DateTime.UtcNow,
                Customer: customer,
                Lines: lines)
            {
                ExternalOrderId = orderNumber,
                ExternalPackageId = packageId,
                SourceStatus = order.ShipmentPackageStatus ?? order.Status,
                SourceLastModifiedDate = WmsImportText.FromUnixMilliseconds(order.LastModifiedDate),
                AgreedDeliveryDate = WmsImportText.FromUnixMilliseconds(order.AgreedDeliveryDate),
                SalesChannel = order.ChannelId?.ToString(System.Globalization.CultureInfo.InvariantCulture),
                CurrencyCode = order.CurrencyCode ?? WmsDefaults.LocalCurrencyCode,
                SourcePaymentMethod = order.PaymentMethod,
                IsCashOnDelivery = order.IsCashOnDelivery == true,
                IsCommercial = order.IsCommercial == true,
                IsGiftBoxRequested = order.IsGiftBoxRequested == true,
                ShippingAddress = MapAddress(shipment),
                BillingAddress = MapAddress(invoice),
                Cargo = new WmsImportCargo(order.CargoProviderName, order.CargoTrackingNumber, order.CargoTrackingLink)
                {
                    SenderNumber = order.CargoSenderNumber,
                    Deci = order.CargoDeci,
                    DeliveryType = order.DeliveryType,
                    IsFastDelivery = order.IsFastDelivery == true,
                    EstimatedDeliveryStartDate = WmsImportText.FromUnixMilliseconds(order.EstimatedDeliveryStartDate),
                    EstimatedDeliveryEndDate = WmsImportText.FromUnixMilliseconds(order.EstimatedDeliveryEndDate),
                    ShippedDate = WmsImportText.FromUnixMilliseconds(order.OriginShipmentDate)
                },
                RawPayload = WmsOrderSourceJson.Serialize(order)
            };
        }

        private static WmsImportAddress? MapAddress(TrendyolAddress? address)
        {
            if (address is null)
                return null;

            var line = WmsImportText.FirstNonEmpty(
                address.FullAddress,
                string.Join(" ", new[] { address.Address1 ?? address.AddressLines?.AddressLine1, address.Address2 ?? address.AddressLines?.AddressLine2 }.Where(p => !string.IsNullOrWhiteSpace(p))));

            return new WmsImportAddress(line ?? "-", address.FirstName, address.LastName, address.FullName, address.Phone)
            {
                ExternalAddressId = address.Id?.ToString(System.Globalization.CultureInfo.InvariantCulture),
                CompanyName = address.Company,
                CountryCode = address.CountryCode,
                StateName = address.StateName,
                CityName = address.City,
                DistrictName = address.District,
                QuarterName = address.Neighborhood,
                PostalCode = address.PostalCode,
                TaxOffice = address.TaxOffice,
                TaxNumber = address.TaxNumber
            };
        }

        private static bool IsCancelledStatus(string? status)
            => status is not null && (status.Contains("cancel", StringComparison.OrdinalIgnoreCase) || status.Contains("unsupplied", StringComparison.OrdinalIgnoreCase));
    }
}
