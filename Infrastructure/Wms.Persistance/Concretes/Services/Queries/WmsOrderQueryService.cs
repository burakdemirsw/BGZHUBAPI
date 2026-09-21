using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Common;
using Wms.Application.DTOs.Order;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Queries
{
    /// <summary>
    /// Sipariş liste/detay ekranlarının okuma servisi. Bir sipariş ≈15 tabloya yayıldığı için
    /// (satır, döviz, adres, ödeme, kargo, fatura, iade + kod tabloları) repository başına inject yerine
    /// <see cref="WmsDbContext"/> üzerinden salt okunur (AsNoTracking) sorgu yapar; kayıt yazmaz.
    /// </summary>
    public sealed class WmsOrderQueryService : IWmsOrderQueryService
    {
        private const string Lang = WmsDefaults.LangCode;
        private const byte ShippingAddressType = (byte)WmsAddressType.Shipping;
        private const byte BillingAddressType = (byte)WmsAddressType.Billing;
        private const byte EmailCommunicationType = (byte)WmsCommunicationType.Email;
        private const byte MobileCommunicationType = (byte)WmsCommunicationType.Mobile;

        private readonly WmsDbContext _context;

        public WmsOrderQueryService(WmsDbContext context)
        {
            _context = context;
        }

        // ══════════════════════════════════════════════════════════════
        // Liste
        // ══════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<PagedResult<WmsOrderListItem>> GetListAsync(WmsOrderListRequest request, CancellationToken cancellationToken = default)
        {
            var pageNumber = WmsPagination.NormalizePageNumber(request.PageNumber);
            var pageSize = WmsPagination.NormalizePageSize(request.PageSize);

            var query = ApplyFilters(
                _context.Set<WmsOrder>().AsNoTracking().Where(o => o.CompanyId == request.CompanyId),
                request);

            var totalCount = await query.CountAsync(cancellationToken);

            var lines = _context.Set<WmsOrderLine>();
            var lineCurrencies = _context.Set<WmsOrderLineCurrency>();
            var addresses = _context.Set<WmsOrderPostalAddress>();
            var payments = _context.Set<WmsOrderPayment>();
            var cargos = _context.Set<WmsOrderCargo>();
            var customers = _context.Set<WmsCustomer>();
            var customerDescs = _context.Set<WmsCustomerDesc>();

            // Sayfa önce kesilir, özet alanlar yalnızca sayfadaki siparişler için hesaplanır.
            var rows = await ApplySorting(query, request)
                .Page(pageNumber, pageSize)
                .Select(o => new
                {
                    Order = o,
                    CustomerId = customers
                        .Where(c => c.CompanyId == o.CompanyId && c.CustomerTypeCode == o.CustomerTypeCode && c.CustomerCode == o.CustomerCode)
                        .Select(c => (Guid?)c.Id)
                        .FirstOrDefault(),
                    CustomerName = customerDescs
                        .Where(d => d.CompanyId == o.CompanyId && d.CustomerTypeCode == o.CustomerTypeCode && d.CustomerCode == o.CustomerCode && d.LangCode == Lang)
                        .Select(d => d.CustomerDescription)
                        .FirstOrDefault(),
                    Shipping = addresses
                        .Where(a => a.OrderHeaderId == o.Id && a.AddressTypeCode == ShippingAddressType)
                        .Select(a => new { a.FirstLastName, a.FirstName, a.LastName, a.CityCode, a.DistrictCode })
                        .FirstOrDefault(),
                    LineCount = lines.Count(l => l.OrderHeaderId == o.Id),
                    TotalQuantity = lines.Where(l => l.OrderHeaderId == o.Id).Sum(l => (int?)l.Quantity) ?? 0,
                    TotalNetAmount = (from l in lines
                                      where l.OrderHeaderId == o.Id
                                      join c in lineCurrencies
                                          on new { LineId = l.Id, CurrencyCode = l.Doc_CurrencyCode }
                                          equals new { LineId = c.OrderLineId, c.CurrencyCode }
                                      select (decimal?)c.NetAmount).Sum() ?? 0m,
                    PaymentMethodCode = payments
                        .Where(p => p.OrderHeaderId == o.Id)
                        .OrderBy(p => p.SortOrder)
                        .Select(p => p.PaymentMethodCode)
                        .FirstOrDefault(),
                    Cargo = cargos
                        .Where(c => c.OrderHeaderId == o.Id)
                        .OrderByDescending(c => c.IsCurrent)
                        .ThenByDescending(c => c.UpdatedDate)
                        .Select(c => new { c.DeliveryCompanyCode, c.CargoTrackingNumber })
                        .FirstOrDefault()
                })
                .ToListAsync(cancellationToken);

            var orders = rows.Select(r => r.Order).ToList();
            var statusDescriptions = await _context.GetOrderStatusDescriptionsAsync(cancellationToken);
            var orderTypeDescriptions = await _context.GetOrderTypeDescriptionsAsync(cancellationToken);
            var processDescriptions = await _context.GetProcessDescriptionsAsync(cancellationToken);
            var paymentMethodDescriptions = await _context.GetPaymentMethodDescriptionsAsync(cancellationToken);
            var extensionNames = await _context.GetExtensionNamesAsync(
                WmsDescriptionLookups.DistinctCodes(orders.Select(o => o.ExtensionCode)), cancellationToken);
            var warehouseDescriptions = await _context.GetWarehouseDescriptionsAsync(
                request.CompanyId, WmsDescriptionLookups.DistinctCodes(orders.Select(o => o.WarehouseCode)), cancellationToken);
            var deliveryCompanyDescriptions = await _context.GetDeliveryCompanyDescriptionsAsync(
                request.CompanyId, WmsDescriptionLookups.DistinctCodes(rows.Select(r => r.Cargo?.DeliveryCompanyCode)), cancellationToken);
            var cityDescriptions = await _context.GetCityDescriptionsAsync(
                WmsDescriptionLookups.DistinctCodes(rows.Select(r => r.Shipping?.CityCode)), cancellationToken);
            var districtDescriptions = await _context.GetDistrictDescriptionsAsync(
                WmsDescriptionLookups.DistinctCodes(rows.Select(r => r.Shipping?.DistrictCode)), cancellationToken);

            var items = rows.Select(r => new WmsOrderListItem(
                    r.Order.Id,
                    r.Order.OrderNumber,
                    r.Order.DocumentNumber,
                    r.Order.OrderDate,
                    r.Order.OrderTime,
                    r.Order.OrderTypeCode,
                    orderTypeDescriptions.Describe(r.Order.OrderTypeCode),
                    r.Order.ProcessCode,
                    processDescriptions.Describe(r.Order.ProcessCode),
                    r.Order.StatusCode,
                    statusDescriptions.Describe(r.Order.StatusCode),
                    r.Order.StatusDate,
                    r.Order.IsCancelOrder,
                    r.CustomerId,
                    r.Order.CustomerTypeCode,
                    r.Order.CustomerCode,
                    r.CustomerName,
                    r.Shipping is null ? null : FullName(r.Shipping.FirstLastName, r.Shipping.FirstName, r.Shipping.LastName),
                    cityDescriptions.Describe(r.Shipping?.CityCode),
                    districtDescriptions.Describe(r.Shipping?.DistrictCode),
                    r.Order.ExtensionCode,
                    extensionNames.Describe(r.Order.ExtensionCode),
                    r.Order.SourceOrderKey,
                    r.Order.ExternalOrderId,
                    r.Order.SalesChannel,
                    r.Order.OfficeCode,
                    r.Order.WarehouseCode,
                    warehouseDescriptions.Describe(r.Order.WarehouseCode),
                    r.Order.StoreCode,
                    r.LineCount,
                    r.TotalQuantity,
                    r.TotalNetAmount,
                    r.Order.Doc_CurrencyCode,
                    r.PaymentMethodCode,
                    paymentMethodDescriptions.Describe(r.PaymentMethodCode),
                    r.Order.IsCashOnDelivery,
                    r.Cargo?.DeliveryCompanyCode,
                    deliveryCompanyDescriptions.Describe(r.Cargo?.DeliveryCompanyCode),
                    r.Cargo?.CargoTrackingNumber,
                    r.Order.CreatedDate,
                    r.Order.UpdatedDate))
                .ToList();

            return PagedResult<WmsOrderListItem>.Create(items, pageNumber, pageSize, totalCount);
        }

        private IQueryable<WmsOrder> ApplyFilters(IQueryable<WmsOrder> query, WmsOrderListRequest request)
        {
            if (request.StatusCode is { } statusCode)
                query = query.Where(o => o.StatusCode == statusCode);
            if (!string.IsNullOrWhiteSpace(request.ExtensionCode))
                query = query.Where(o => o.ExtensionCode == request.ExtensionCode);
            if (!string.IsNullOrWhiteSpace(request.ProcessCode))
                query = query.Where(o => o.ProcessCode == request.ProcessCode);
            if (request.OrderTypeCode is { } orderTypeCode)
                query = query.Where(o => o.OrderTypeCode == orderTypeCode);
            if (!string.IsNullOrWhiteSpace(request.OfficeCode))
                query = query.Where(o => o.OfficeCode == request.OfficeCode);
            if (!string.IsNullOrWhiteSpace(request.WarehouseCode))
                query = query.Where(o => o.WarehouseCode == request.WarehouseCode);
            if (!string.IsNullOrWhiteSpace(request.StoreCode))
                query = query.Where(o => o.StoreCode == request.StoreCode);
            if (request.CustomerTypeCode is { } customerTypeCode)
                query = query.Where(o => o.CustomerTypeCode == customerTypeCode);
            if (!string.IsNullOrWhiteSpace(request.CustomerCode))
                query = query.Where(o => o.CustomerCode == request.CustomerCode);
            if (request.IsCancelOrder is { } isCancelOrder)
                query = query.Where(o => o.IsCancelOrder == isCancelOrder);
            if (request.StartDate is { } startDate)
                query = query.Where(o => o.OrderDate >= startDate);
            if (request.EndDate is { } endDate)
                query = query.Where(o => o.OrderDate <= endDate);

            if (!string.IsNullOrWhiteSpace(request.ItemCode))
            {
                var itemCode = request.ItemCode.Trim();
                var lines = _context.Set<WmsOrderLine>();
                query = query.Where(o => lines.Any(l => l.OrderHeaderId == o.Id && l.ItemCode == itemCode));
            }

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                // Kolon collation'ı büyük/küçük harf duyarsız olduğu için ToLower kullanılmaz (index korunur).
                var term = request.SearchTerm.Trim();
                var customerDescs = _context.Set<WmsCustomerDesc>();
                var addresses = _context.Set<WmsOrderPostalAddress>();
                var cargos = _context.Set<WmsOrderCargo>();

                query = query.Where(o =>
                    o.OrderNumber.Contains(term) ||
                    o.DocumentNumber.Contains(term) ||
                    o.SourceOrderKey.Contains(term) ||
                    (o.ExternalOrderId != null && o.ExternalOrderId.Contains(term)) ||
                    (o.ExternalPackageId != null && o.ExternalPackageId.Contains(term)) ||
                    o.CustomerCode.Contains(term) ||
                    customerDescs.Any(d => d.CompanyId == o.CompanyId && d.CustomerTypeCode == o.CustomerTypeCode
                        && d.CustomerCode == o.CustomerCode && d.CustomerDescription.Contains(term)) ||
                    addresses.Any(a => a.OrderHeaderId == o.Id
                        && ((a.FirstLastName != null && a.FirstLastName.Contains(term)) || (a.Phone != null && a.Phone.Contains(term)))) ||
                    cargos.Any(c => c.OrderHeaderId == o.Id && c.CargoTrackingNumber == term));
            }

            return query;
        }

        private IQueryable<WmsOrder> ApplySorting(IQueryable<WmsOrder> query, WmsOrderListRequest request)
        {
            var descending = request.SortDescending;
            var lines = _context.Set<WmsOrderLine>();
            var lineCurrencies = _context.Set<WmsOrderLineCurrency>();

            IOrderedQueryable<WmsOrder> ordered = request.SortBy?.Trim().ToLowerInvariant() switch
            {
                "ordernumber" => query.OrderByDirection(o => o.OrderNumber, descending),
                "orderdate" => query.OrderByDirection(o => o.OrderDate, descending).ThenByDirection(o => o.OrderTime, descending),
                "statuscode" => query.OrderByDirection(o => o.StatusCode, descending),
                "customercode" => query.OrderByDirection(o => o.CustomerCode, descending),
                "extensioncode" => query.OrderByDirection(o => o.ExtensionCode, descending),
                "createddate" => query.OrderByDirection(o => o.CreatedDate, descending),
                "updateddate" => query.OrderByDirection(o => o.UpdatedDate, descending),
                "totalnetamount" => query.OrderByDirection(o => (from l in lines
                                                                 where l.OrderHeaderId == o.Id
                                                                 join c in lineCurrencies
                                                                     on new { LineId = l.Id, CurrencyCode = l.Doc_CurrencyCode }
                                                                     equals new { LineId = c.OrderLineId, c.CurrencyCode }
                                                                 select (decimal?)c.NetAmount).Sum() ?? 0m, descending),
                // Sıralama verilmezse en yeni sipariş başa gelir.
                _ => query.OrderByDescending(o => o.OrderDate).ThenByDescending(o => o.OrderTime)
            };

            // Aynı değere sahip kayıtlarda sayfalar arası kayma olmasın diye Id ile sabitlenir.
            return ordered.ThenBy(o => o.Id);
        }

        // ══════════════════════════════════════════════════════════════
        // Detay
        // ══════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<WmsOrderDetailResponse> GetDetailAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var order = await _context.Set<WmsOrder>().AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);
            if (order is null)
                throw WmsErrors.WmsOrderNotFound;

            var companyId = order.CompanyId;

            var lines = await _context.Set<WmsOrderLine>().AsNoTracking()
                .Where(l => l.OrderHeaderId == id)
                .OrderBy(l => l.SortOrder)
                .ToListAsync(cancellationToken);

            var orderLines = _context.Set<WmsOrderLine>();
            var lineCurrencies = await _context.Set<WmsOrderLineCurrency>().AsNoTracking()
                .Where(c => orderLines.Any(l => l.Id == c.OrderLineId && l.OrderHeaderId == id))
                .ToListAsync(cancellationToken);

            var addresses = await _context.Set<WmsOrderPostalAddress>().AsNoTracking()
                .Where(a => a.OrderHeaderId == id)
                .ToListAsync(cancellationToken);

            var payments = await _context.Set<WmsOrderPayment>().AsNoTracking()
                .Where(p => p.OrderHeaderId == id)
                .OrderBy(p => p.SortOrder)
                .ToListAsync(cancellationToken);

            var cargos = await _context.Set<WmsOrderCargo>().AsNoTracking()
                .Where(c => c.OrderHeaderId == id)
                .OrderByDescending(c => c.IsCurrent)
                .ThenByDescending(c => c.CreatedDate)
                .ToListAsync(cancellationToken);

            var customer = await GetCustomerSummaryAsync(order, cancellationToken);
            var invoices = await GetInvoicesAsync(order, cancellationToken);
            var claims = await GetClaimsAsync(order, cancellationToken);

            var itemCodes = WmsDescriptionLookups.DistinctCodes(lines.Select(l => l.ItemCode));
            var itemIds = await _context.Set<WmsItem>().AsNoTracking()
                .Where(i => i.CompanyId == companyId && itemCodes.Contains(i.ItemCode))
                .Select(i => new { i.ItemCode, i.Id })
                .ToListAsync(cancellationToken);
            var variants = await _context.Set<WmsItemVariant>().AsNoTracking()
                .Where(v => v.CompanyId == companyId && itemCodes.Contains(v.ItemCode) && v.ImageUrl != null)
                .OrderByDescending(v => v.IsActive)
                .Select(v => new { v.ItemCode, v.ColorCode, v.ItemDim1Code, v.ImageUrl })
                .ToListAsync(cancellationToken);
            var variantImages = variants.Select(v => (v.ItemCode, v.ColorCode, v.ItemDim1Code, v.ImageUrl)).ToList();

            var itemDescriptions = await _context.GetItemDescriptionsAsync(companyId, itemCodes, cancellationToken);
            var colorDescriptions = await _context.GetColorDescriptionsAsync(
                companyId, WmsDescriptionLookups.DistinctCodes(lines.Select(l => l.ColorCode)), cancellationToken);
            var itemDim1Descriptions = await _context.GetItemDim1DescriptionsAsync(
                companyId, WmsDescriptionLookups.DistinctCodes(lines.Select(l => l.ItemDim1Code)), cancellationToken);
            var statusDescriptions = await _context.GetOrderStatusDescriptionsAsync(cancellationToken);
            var paymentMethodDescriptions = await _context.GetPaymentMethodDescriptionsAsync(cancellationToken);
            var deliveryCompanyDescriptions = await _context.GetDeliveryCompanyDescriptionsAsync(
                companyId, WmsDescriptionLookups.DistinctCodes(cargos.Select(c => c.DeliveryCompanyCode)), cancellationToken);

            var header = await BuildHeaderAsync(order, statusDescriptions, cancellationToken);
            var geography = await _context.GetGeographyDescriptionsAsync(
                addresses.Select(a => a.CountryCode),
                addresses.Select(a => a.StateCode),
                addresses.Select(a => a.CityCode),
                addresses.Select(a => a.DistrictCode),
                addresses.Select(a => a.TaxOfficeCode),
                cancellationToken);

            var lineDetails = lines.Select(l => new WmsOrderLineDetail(
                    l.Id,
                    l.SortOrder,
                    itemIds.FirstOrDefault(i => string.Equals(i.ItemCode, l.ItemCode, StringComparison.OrdinalIgnoreCase))?.Id,
                    l.ItemCode,
                    itemDescriptions.Describe(l.ItemCode),
                    l.ColorCode,
                    colorDescriptions.Describe(l.ColorCode),
                    l.ItemDim1Code,
                    itemDim1Descriptions.Describe(l.ItemDim1Code),
                    FindImageUrl(variantImages, l),
                    l.UsedBarcode,
                    l.StockCode,
                    l.ExternalLineId,
                    l.ExternalProductId,
                    l.LineDescription,
                    l.Quantity,
                    l.CancelQuantity,
                    l.PickedQuantity,
                    l.ReturnedQuantity,
                    l.Quantity - l.CancelQuantity - l.PickedQuantity,
                    l.CancelDate,
                    l.CancelReason,
                    l.StatusCode,
                    statusDescriptions.Describe(l.StatusCode),
                    l.VatRate,
                    l.CommissionRate,
                    l.Price,
                    l.PriceCurrencyCode,
                    l.PriceExchangeRate,
                    l.Doc_CurrencyCode,
                    lineCurrencies.Where(c => c.OrderLineId == l.Id).Select(MapLineAmount).ToList()))
                .ToList();

            return new WmsOrderDetailResponse(
                header,
                customer,
                MapAddress(FindAddress(addresses, order.ShippingPostalAddressId, ShippingAddressType), geography),
                MapAddress(FindAddress(addresses, order.BillingPostalAddressId, BillingAddressType), geography),
                lineDetails,
                BuildTotals(order.Doc_CurrencyCode, lines, lineCurrencies),
                payments.Select(p => new WmsOrderPaymentDetail(
                        p.Id,
                        p.SortOrder,
                        p.PaymentMethodCode,
                        paymentMethodDescriptions.Describe(p.PaymentMethodCode),
                        p.CurrencyCode,
                        p.Amount,
                        p.InstallmentCount,
                        p.PaymentDate))
                    .ToList(),
                cargos.Select(c => new WmsOrderCargoDetail(
                        c.Id,
                        c.DeliveryCompanyCode,
                        deliveryCompanyDescriptions.Describe(c.DeliveryCompanyCode),
                        c.CargoTrackingNumber,
                        c.CargoTrackingLink,
                        c.CargoSenderNumber,
                        c.CargoDeci,
                        c.PackageCount,
                        c.DeliveryType,
                        c.IsFastDelivery,
                        c.EstimatedDeliveryStartDate,
                        c.EstimatedDeliveryEndDate,
                        c.ShippedDate,
                        c.DeliveredDate,
                        c.IsCurrent,
                        c.CreatedDate))
                    .ToList(),
                invoices,
                claims);
        }

        private async Task<WmsOrderHeaderDetail> BuildHeaderAsync(
            WmsOrder order,
            IReadOnlyDictionary<byte, string> statusDescriptions,
            CancellationToken cancellationToken)
        {
            var companyId = order.CompanyId;
            var orderTypeDescriptions = await _context.GetOrderTypeDescriptionsAsync(cancellationToken);
            var processDescriptions = await _context.GetProcessDescriptionsAsync(cancellationToken);
            var shipmentMethodDescriptions = await _context.GetShipmentMethodDescriptionsAsync(cancellationToken);
            var officeDescriptions = await _context.GetOfficeDescriptionsAsync(companyId, new[] { order.OfficeCode }, cancellationToken);
            var warehouseDescriptions = await _context.GetWarehouseDescriptionsAsync(companyId, new[] { order.WarehouseCode }, cancellationToken);
            var storeDescriptions = await _context.GetStoreDescriptionsAsync(
                companyId, WmsDescriptionLookups.DistinctCodes(new[] { order.StoreCode }), cancellationToken);
            var extensionNames = await _context.GetExtensionNamesAsync(new[] { order.ExtensionCode }, cancellationToken);
            var userNames = await _context.GetUserNamesAsync(new[] { order.CreatedUserId, order.LastUpdatedUserId }, cancellationToken);

            return new WmsOrderHeaderDetail(
                order.Id,
                order.CompanyId,
                order.OrderNumber,
                order.DocumentNumber,
                order.OrderDate,
                order.OrderTime,
                order.OrderTypeCode,
                orderTypeDescriptions.Describe(order.OrderTypeCode),
                order.ProcessCode,
                processDescriptions.Describe(order.ProcessCode),
                order.StatusCode,
                statusDescriptions.Describe(order.StatusCode),
                order.StatusDate,
                order.IsCancelOrder,
                order.Description,
                order.InternalDescription,
                order.IsCommercial,
                order.OfficeCode,
                officeDescriptions.Describe(order.OfficeCode),
                order.WarehouseCode,
                warehouseDescriptions.Describe(order.WarehouseCode),
                order.StoreCode,
                storeDescriptions.Describe(order.StoreCode),
                order.Doc_CurrencyCode,
                order.LocalCurrencyCode,
                order.ExchangeRate,
                order.IsVatIncluded,
                order.IsSalesViaInternet,
                order.IsCashOnDelivery,
                order.ShipmentMethodCode,
                shipmentMethodDescriptions.Describe(order.ShipmentMethodCode),
                order.ExtensionCode,
                extensionNames.Describe(order.ExtensionCode),
                order.CompanyExtensionId,
                order.SourceOrderKey,
                order.ExternalOrderId,
                order.ExternalPackageId,
                order.SalesChannel,
                order.SyncSource,
                order.SourceLastModifiedDate,
                order.LastSyncedDate,
                order.AgreedDeliveryDate,
                order.IsGiftBoxRequested,
                order.GiftMessage,
                order.CreatedUserId,
                userNames.Describe(order.CreatedUserId),
                order.LastUpdatedUserId,
                userNames.Describe(order.LastUpdatedUserId),
                order.CreatedDate,
                order.UpdatedDate);
        }

        /// <summary>Sipariş müşteri kartına (CompanyId, CustomerTypeCode, CustomerCode) ile bağlıdır; kart silinmişse null döner.</summary>
        private async Task<WmsOrderCustomerSummary?> GetCustomerSummaryAsync(WmsOrder order, CancellationToken cancellationToken)
        {
            var customer = await _context.Set<WmsCustomer>().AsNoTracking()
                .FirstOrDefaultAsync(c => c.CompanyId == order.CompanyId
                    && c.CustomerTypeCode == order.CustomerTypeCode
                    && c.CustomerCode == order.CustomerCode, cancellationToken);
            if (customer is null)
                return null;

            var customerName = await _context.Set<WmsCustomerDesc>().AsNoTracking()
                .Where(d => d.CompanyId == customer.CompanyId && d.CustomerTypeCode == customer.CustomerTypeCode
                    && d.CustomerCode == customer.CustomerCode && d.LangCode == Lang)
                .Select(d => d.CustomerDescription)
                .FirstOrDefaultAsync(cancellationToken);

            var communications = await _context.Set<WmsCustomerCommunication>().AsNoTracking()
                .Where(c => c.CompanyId == customer.CompanyId && c.CustomerTypeCode == customer.CustomerTypeCode
                    && c.CustomerCode == customer.CustomerCode
                    && (c.CommunicationTypeCode == EmailCommunicationType || c.CommunicationTypeCode == MobileCommunicationType))
                .OrderByDescending(c => c.UpdatedDate)
                .Select(c => new { c.CommunicationTypeCode, c.CommAddress })
                .ToListAsync(cancellationToken);

            var customerTypeDescriptions = await _context.GetCustomerTypeDescriptionsAsync(cancellationToken);
            var taxOfficeDescriptions = await _context.GetTaxOfficeDescriptionsAsync(
                WmsDescriptionLookups.DistinctCodes(new[] { customer.TaxOfficeCode }), cancellationToken);

            return new WmsOrderCustomerSummary(
                customer.Id,
                customer.CustomerTypeCode,
                customerTypeDescriptions.Describe(customer.CustomerTypeCode),
                customer.CustomerCode,
                customerName ?? customer.FirstLastName,
                customer.IsIndividualAcc,
                communications.FirstOrDefault(c => c.CommunicationTypeCode == EmailCommunicationType)?.CommAddress,
                communications.FirstOrDefault(c => c.CommunicationTypeCode == MobileCommunicationType)?.CommAddress,
                customer.TaxOfficeCode,
                taxOfficeDescriptions.Describe(customer.TaxOfficeCode),
                customer.TaxNumber,
                customer.IdentityNum);
        }

        /// <summary>Fatura başlığı siparişe değil satırlarına bağlıdır; satırlardan en az birini faturalayan belgeler döner.</summary>
        private async Task<List<WmsOrderInvoiceSummary>> GetInvoicesAsync(WmsOrder order, CancellationToken cancellationToken)
        {
            var orderLines = _context.Set<WmsOrderLine>();
            var invoiceLines = _context.Set<WmsInvoiceLine>();

            return await _context.Set<WmsInvoice>().AsNoTracking()
                .Where(i => i.CompanyId == order.CompanyId
                    && invoiceLines.Any(il => il.InvoiceHeaderId == i.Id
                        && orderLines.Any(ol => ol.Id == il.OrderLineId && ol.OrderHeaderId == order.Id)))
                .OrderBy(i => i.InvoiceDate)
                .ThenBy(i => i.InvoiceTime)
                .Select(i => new WmsOrderInvoiceSummary(
                    i.Id,
                    i.InvoiceNumber,
                    i.InvoiceDate,
                    i.ProcessCode,
                    i.IsReturn,
                    i.IsEInvoice,
                    i.EInvoiceNumber,
                    i.InvoiceLink,
                    i.IsCompleted))
                .ToListAsync(cancellationToken);
        }

        private async Task<List<WmsOrderClaimSummary>> GetClaimsAsync(WmsOrder order, CancellationToken cancellationToken)
        {
            var claimLines = _context.Set<WmsClaimLine>();
            var claims = await _context.Set<WmsClaim>().AsNoTracking()
                .Where(c => c.OrderHeaderId == order.Id)
                .OrderBy(c => c.ClaimDate)
                .Select(c => new
                {
                    Claim = c,
                    LineCount = claimLines.Count(l => l.ClaimId == c.Id),
                    TotalQuantity = claimLines.Where(l => l.ClaimId == c.Id).Sum(l => (int?)l.Quantity) ?? 0
                })
                .ToListAsync(cancellationToken);

            if (claims.Count == 0)
                return new List<WmsOrderClaimSummary>();

            var claimStatusDescriptions = await _context.GetClaimStatusDescriptionsAsync(cancellationToken);

            return claims.Select(c => new WmsOrderClaimSummary(
                    c.Claim.Id,
                    c.Claim.ExternalClaimId,
                    c.Claim.ClaimDate,
                    c.Claim.StatusCode,
                    claimStatusDescriptions.Describe(c.Claim.StatusCode),
                    c.LineCount,
                    c.TotalQuantity,
                    c.Claim.CargoTrackingNumber,
                    c.Claim.ReceivedDate))
                .ToList();
        }

        /// <summary>Toplamlar belge dövizindeki döviz satırlarından hesaplanır (Nebim Doc_ tutarları).</summary>
        private static WmsOrderTotals BuildTotals(string currencyCode, List<WmsOrderLine> lines, List<WmsOrderLineCurrency> lineCurrencies)
        {
            var documentAmounts = lines
                .Select(l => lineCurrencies.FirstOrDefault(c => c.OrderLineId == l.Id
                    && string.Equals(c.CurrencyCode, l.Doc_CurrencyCode, StringComparison.OrdinalIgnoreCase)))
                .Where(c => c is not null)
                .Select(c => c!)
                .ToList();

            return new WmsOrderTotals(
                currencyCode,
                lines.Count,
                lines.Sum(l => l.Quantity),
                lines.Sum(l => l.CancelQuantity),
                lines.Sum(l => l.PickedQuantity),
                lines.Sum(l => l.ReturnedQuantity),
                documentAmounts.Sum(c => c.AmountVI),
                documentAmounts.Sum(c => c.LDiscountVI + c.TDiscountVI),
                documentAmounts.Sum(c => c.TaxBase),
                documentAmounts.Sum(c => c.Vat),
                documentAmounts.Sum(c => c.NetAmount));
        }

        /// <summary>Başlıktaki adres Id'si esastır; boşsa aynı tipteki ilk adres kullanılır.</summary>
        private static WmsOrderPostalAddress? FindAddress(List<WmsOrderPostalAddress> addresses, Guid? addressId, byte addressTypeCode) =>
            (addressId is { } id ? addresses.FirstOrDefault(a => a.Id == id) : null)
            ?? addresses.FirstOrDefault(a => a.AddressTypeCode == addressTypeCode);

        /// <summary>Satırın renk/beden varyantındaki görsel; varyant boşsa ürünün herhangi bir görseline düşer.</summary>
        private static string? FindImageUrl(
            IEnumerable<(string ItemCode, string? ColorCode, string? ItemDim1Code, string? ImageUrl)> variants,
            WmsOrderLine line)
        {
            var itemVariants = variants
                .Where(v => string.Equals(v.ItemCode, line.ItemCode, StringComparison.OrdinalIgnoreCase))
                .ToList();

            return itemVariants.FirstOrDefault(v => WmsDescriptionLookups.SameCode(v.ColorCode, line.ColorCode)
                        && WmsDescriptionLookups.SameCode(v.ItemDim1Code, line.ItemDim1Code)).ImageUrl
                ?? itemVariants.FirstOrDefault(v => WmsDescriptionLookups.SameCode(v.ColorCode, line.ColorCode)).ImageUrl
                ?? itemVariants.FirstOrDefault().ImageUrl;
        }

        private static string? FullName(string? firstLastName, string? firstName, string? lastName)
        {
            if (!string.IsNullOrWhiteSpace(firstLastName))
                return firstLastName;

            var name = $"{firstName} {lastName}".Trim();
            return name.Length == 0 ? null : name;
        }

        private static WmsOrderAddressDetail? MapAddress(WmsOrderPostalAddress? address, WmsGeographyDescriptions geography) =>
            address is null
                ? null
                : new WmsOrderAddressDetail(
                    address.Id,
                    address.AddressTypeCode,
                    address.FirstName,
                    address.LastName,
                    address.FirstLastName,
                    address.CompanyName,
                    address.Phone,
                    address.Address,
                    address.CountryCode,
                    geography.Countries.Describe(address.CountryCode),
                    address.StateCode,
                    geography.States.Describe(address.StateCode),
                    address.CityCode,
                    geography.Cities.Describe(address.CityCode),
                    address.DistrictCode,
                    geography.Districts.Describe(address.DistrictCode),
                    address.QuarterName,
                    address.ZipCode,
                    address.TaxOfficeCode,
                    geography.TaxOffices.Describe(address.TaxOfficeCode),
                    address.TaxNumber,
                    address.IdentityNum);

        private static WmsOrderLineAmount MapLineAmount(WmsOrderLineCurrency c) =>
            new(c.CurrencyCode,
                c.ExchangeRate,
                c.RelationCurrencyCode,
                c.PriceVI,
                c.AmountVI,
                c.Price,
                c.Amount,
                c.LDiscount,
                c.LDiscountVI,
                c.TDiscount,
                c.TDiscountVI,
                c.TaxBase,
                c.Pct,
                c.Vat,
                c.VatDeduction,
                c.NetAmount);
    }
}
