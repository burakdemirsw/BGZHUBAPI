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
using Wms.Domain.Exceptions;

namespace Wms.Persistance.Concretes.Services.OrderImport.Adapters
{
    /// <summary>
    /// Hepsiburada OMS listesini (GET /orders/merchantid) WMS aktarım modeline çevirir. OMS satırları kalem
    /// bazındadır; aynı paket numarasındaki kalemler tek siparişte toplanır. Aralık 24 saatle sınırlıdır.
    /// </summary>
    public sealed class HepsiburadaOrderSourceAdapter : IWmsOrderSourceAdapter
    {
        private const int PageSize = 100;
        private readonly IHepsiburadaService _hepsiburadaService;

        public HepsiburadaOrderSourceAdapter(IHepsiburadaService hepsiburadaService)
        {
            _hepsiburadaService = hepsiburadaService;
        }

        public string ProviderCode => "hepsiburada";

        public TimeSpan MaxWindow => TimeSpan.FromHours(24);

        public async Task<WmsOrderSourcePage> FetchAsync(Guid companyId, DateTime windowStart, DateTime windowEnd, WmsOrderSourceCursor cursor, CancellationToken cancellationToken = default)
        {
            var offset = cursor.Page;
            var response = await _hepsiburadaService.GetOrderListAsync(companyId, new HepsiburadaOrderListQuery(windowStart, windowEnd, offset, PageSize), cancellationToken);
            var items = response?.Items ?? [];
            var nextOffset = offset + items.Count;
            var hasMore = items.Count > 0 && nextOffset < (response?.TotalCount ?? 0);

            var orders = items
                .GroupBy(i => WmsImportText.FirstNonEmpty(i.PackageNumber, i.OrderNumber, i.OrderId) ?? string.Empty)
                .Where(g => g.Key.Length > 0)
                .Select(g => Map(g.ToList()))
                .ToList();

            return new WmsOrderSourcePage(orders, hasMore, new WmsOrderSourceCursor(nextOffset));
        }

        /// <summary>
        /// Hepsiburada'nın sipariş numarasıyla sorgu ucu (order/merchantid) satır, adres ve fiyat içermez;
        /// tekil aktarım OMS listesinden mümkün olmadığı için tarih aralıklı senkron kullanılmalıdır.
        /// </summary>
        public Task<IReadOnlyList<WmsOrderImportRequest>> FetchByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
            => throw WmsErrors.OrderImportInvalidRequest("Hepsiburada tekil sipariş çekmeyi desteklemiyor; sipariş tarihini kapsayan aralıkla senkron başlatın.");

        internal static WmsOrderImportRequest Map(List<HepsiburadaOrderItem> items)
        {
            var first = items[0];
            var packageNumber = WmsImportText.Trim(first.PackageNumber);
            var orderNumber = WmsImportText.FirstNonEmpty(first.OrderNumber, first.OrderId, packageNumber) ?? string.Empty;
            var key = packageNumber ?? orderNumber;
            var shipping = first.ShippingAddress;
            var invoice = first.Invoice;
            var currency = WmsImportText.FirstNonEmpty(first.UnitPrice?.Currency, first.TotalPrice?.Currency) ?? WmsDefaults.LocalCurrencyCode;

            var customer = new WmsImportCustomer(
                ExternalCustomerId: first.CustomerId,
                FirstName: null,
                LastName: null,
                FullName: WmsImportText.FirstNonEmpty(first.CustomerName, shipping?.Name),
                Email: shipping?.Email ?? invoice?.Address?.Email,
                Phone: shipping?.PhoneNumber ?? shipping?.AlternatePhoneNumber ?? invoice?.Address?.PhoneNumber)
            {
                IdentityNumber = invoice?.TurkishIdentityNumber,
                TaxNumber = invoice?.TaxNumber,
                TaxOffice = invoice?.TaxOffice,
                IsCorporate = !string.IsNullOrWhiteSpace(invoice?.TaxNumber)
            };

            var lines = items.Select(item =>
            {
                var quantity = Math.Max(1, item.Quantity);
                var unitPrice = item.UnitPrice?.Amount ?? (item.TotalPrice is null ? 0m : item.TotalPrice.Amount / quantity);
                var lineDiscount = (item.HbDiscount?.Amount ?? 0m) + (item.MerchantDiscount?.Amount ?? 0m);

                return new WmsImportLine(
                    ExternalLineId: item.Id,
                    Barcode: WmsImportText.FirstNonEmpty(item.ProductBarcode, item.Barcode),
                    StockCode: item.MerchantSku,
                    ProductName: item.Name,
                    Quantity: quantity,
                    UnitPriceGross: unitPrice,
                    VatRate: item.VatRate ?? 0m)
                {
                    ExternalProductId = item.Sku,
                    ColorName = FindProperty(item, "renk", "color"),
                    SizeName = FindProperty(item, "beden", "numara", "size", "ebat"),
                    UnitDiscount = lineDiscount / quantity,
                    CommissionRate = item.CommissionRate,
                    SourceStatus = item.Status,
                    CancelledQuantity = IsCancelledStatus(item.Status) ? quantity : 0,
                    CurrencyCode = currency
                };
            }).ToList();

            var cargoCompany = WmsImportText.FirstNonEmpty(first.CargoCompanyModel?.Name, first.CargoCompany);

            return new WmsOrderImportRequest(
                SourceProvider: "hepsiburada",
                CompanyExtensionId: null,
                SyncSource: (byte)WmsSyncSource.Service,
                SourceOrderKey: key,
                DocumentNumber: orderNumber,
                OrderDate: first.OrderDate ?? DateTime.UtcNow,
                Customer: customer,
                Lines: lines)
            {
                ExternalOrderId = WmsImportText.FirstNonEmpty(first.OrderId, first.OrderNumber),
                ExternalPackageId = packageNumber,
                SourceStatus = first.Status,
                SourceLastModifiedDate = items.Max(i => i.LastStatusUpdateDate),
                AgreedDeliveryDate = items.Min(i => i.DueDate),
                CurrencyCode = currency,
                IsCommercial = customer.IsCorporate,
                ShippingAddress = MapAddress(shipping, null),
                BillingAddress = MapAddress(invoice?.Address ?? shipping, invoice),
                Cargo = cargoCompany is null && first.CargoCompanyModel?.TrackingUrl is null
                    ? null
                    : new WmsImportCargo(cargoCompany, null, first.CargoCompanyModel?.TrackingUrl) { DeliveryType = first.DeliveryType },
                RawPayload = WmsOrderSourceJson.Serialize(items)
            };
        }

        private static WmsImportAddress? MapAddress(HepsiburadaAddress? address, HepsiburadaInvoice? invoice)
        {
            if (address is null)
                return null;

            // Hepsiburada: city = il, town = ilçe, district = semt/mahalle.
            return new WmsImportAddress(
                WmsImportText.FirstNonEmpty(address.Address, address.Directions) ?? "-",
                null,
                null,
                address.Name,
                address.PhoneNumber ?? address.AlternatePhoneNumber)
            {
                ExternalAddressId = address.AddressId,
                CountryCode = address.CountryCode,
                CityName = address.City,
                DistrictName = address.Town ?? address.District,
                QuarterName = address.Town is null ? null : address.District,
                PostalCode = address.PostalCode,
                TaxOffice = invoice?.TaxOffice,
                TaxNumber = invoice?.TaxNumber,
                IdentityNumber = invoice?.TurkishIdentityNumber
            };
        }

        private static string? FindProperty(HepsiburadaOrderItem item, params string[] keys)
        {
            foreach (var property in item.Properties)
            {
                var name = (property.DisplayName ?? property.Name ?? string.Empty).ToLowerInvariant();
                if (keys.Any(k => name.Contains(k, StringComparison.OrdinalIgnoreCase)))
                    return WmsImportText.Trim(property.Value);
            }

            return null;
        }

        private static bool IsCancelledStatus(string? status)
            => status is not null && (status.Contains("cancel", StringComparison.OrdinalIgnoreCase) || status.Contains("iptal", StringComparison.OrdinalIgnoreCase));
    }
}
