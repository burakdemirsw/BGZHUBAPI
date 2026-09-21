using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Common;
using Wms.Application.DTOs.Customer;
using Wms.Application.DTOs.Order;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Queries
{
    /// <summary>
    /// Müşteri liste/detay ekranlarının okuma servisi. Müşteri kartı kod anahtarıyla
    /// (CompanyId, CustomerTypeCode, CustomerCode) açıklama, iletişim, adres, öznitelik ve sipariş tablolarına
    /// bağlandığı için <see cref="WmsDbContext"/> üzerinden salt okunur sorgu yapar; kayıt yazmaz.
    /// Son siparişler sipariş listesiyle aynı şekilde dönsün diye <see cref="IWmsOrderQueryService"/> kullanılır.
    /// </summary>
    public sealed class WmsCustomerQueryService : IWmsCustomerQueryService
    {
        private const string Lang = WmsDefaults.LangCode;
        private const byte ShippingAddressType = (byte)WmsAddressType.Shipping;
        private const byte EmailCommunicationType = (byte)WmsCommunicationType.Email;
        private const byte MobileCommunicationType = (byte)WmsCommunicationType.Mobile;
        private const int RecentOrderCount = 10;

        private readonly WmsDbContext _context;
        private readonly IWmsOrderQueryService _orderQueryService;

        public WmsCustomerQueryService(WmsDbContext context, IWmsOrderQueryService orderQueryService)
        {
            _context = context;
            _orderQueryService = orderQueryService;
        }

        // ══════════════════════════════════════════════════════════════
        // Liste
        // ══════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<PagedResult<WmsCustomerListItem>> GetListAsync(WmsCustomerListRequest request, CancellationToken cancellationToken = default)
        {
            var pageNumber = WmsPagination.NormalizePageNumber(request.PageNumber);
            var pageSize = WmsPagination.NormalizePageSize(request.PageSize);

            var query = ApplyFilters(
                _context.Set<WmsCustomer>().AsNoTracking().Where(c => c.CompanyId == request.CompanyId),
                request);

            var totalCount = await query.CountAsync(cancellationToken);

            var customerDescs = _context.Set<WmsCustomerDesc>();
            var communications = _context.Set<WmsCustomerCommunication>();
            var addresses = _context.Set<WmsCustomerAddress>();
            var defaults = _context.Set<WmsCustomerDefault>();
            var orders = _context.Set<WmsOrder>();

            var rows = await ApplySorting(query, request)
                .Page(pageNumber, pageSize)
                .Select(c => new
                {
                    Customer = c,
                    CustomerName = customerDescs
                        .Where(d => d.CompanyId == c.CompanyId && d.CustomerTypeCode == c.CustomerTypeCode && d.CustomerCode == c.CustomerCode && d.LangCode == Lang)
                        .Select(d => d.CustomerDescription)
                        .FirstOrDefault(),
                    Email = communications
                        .Where(m => m.CompanyId == c.CompanyId && m.CustomerTypeCode == c.CustomerTypeCode && m.CustomerCode == c.CustomerCode && m.CommunicationTypeCode == EmailCommunicationType)
                        .OrderByDescending(m => m.UpdatedDate)
                        .Select(m => m.CommAddress)
                        .FirstOrDefault(),
                    Mobile = communications
                        .Where(m => m.CompanyId == c.CompanyId && m.CustomerTypeCode == c.CustomerTypeCode && m.CustomerCode == c.CustomerCode && m.CommunicationTypeCode == MobileCommunicationType)
                        .OrderByDescending(m => m.UpdatedDate)
                        .Select(m => m.CommAddress)
                        .FirstOrDefault(),
                    // Varsayılan teslimat adresi esastır; tanımlı değilse en son güncellenen teslimat adresine düşülür.
                    CityCode = addresses
                        .Where(a => a.CompanyId == c.CompanyId && a.CustomerTypeCode == c.CustomerTypeCode && a.CustomerCode == c.CustomerCode && a.AddressTypeCode == ShippingAddressType)
                        .OrderByDescending(a => defaults.Any(d => d.CompanyId == c.CompanyId && d.CustomerTypeCode == c.CustomerTypeCode
                            && d.CustomerCode == c.CustomerCode && d.ShippingAddressId == a.Id))
                        .ThenByDescending(a => a.UpdatedDate)
                        .Select(a => a.CityCode)
                        .FirstOrDefault(),
                    OrderCount = orders.Count(o => o.CompanyId == c.CompanyId && o.CustomerTypeCode == c.CustomerTypeCode
                        && o.CustomerCode == c.CustomerCode && !o.IsCancelOrder),
                    LastOrderDate = orders
                        .Where(o => o.CompanyId == c.CompanyId && o.CustomerTypeCode == c.CustomerTypeCode && o.CustomerCode == c.CustomerCode)
                        .Max(o => (DateOnly?)o.OrderDate)
                })
                .ToListAsync(cancellationToken);

            var customerTypeDescriptions = await _context.GetCustomerTypeDescriptionsAsync(cancellationToken);
            var cityDescriptions = await _context.GetCityDescriptionsAsync(
                WmsDescriptionLookups.DistinctCodes(rows.Select(r => r.CityCode)), cancellationToken);

            var items = rows.Select(r => new WmsCustomerListItem(
                    r.Customer.Id,
                    r.Customer.CustomerTypeCode,
                    customerTypeDescriptions.Describe(r.Customer.CustomerTypeCode),
                    r.Customer.CustomerCode,
                    r.CustomerName ?? r.Customer.FirstLastName,
                    r.Customer.FirstName,
                    r.Customer.LastName,
                    r.Customer.IsIndividualAcc,
                    r.Customer.TaxNumber,
                    r.Customer.IdentityNum,
                    r.Email,
                    r.Mobile,
                    cityDescriptions.Describe(r.CityCode),
                    r.Customer.OfficeCode,
                    r.Customer.SourceProvider,
                    r.Customer.ExternalCustomerId,
                    r.Customer.IsActive,
                    r.OrderCount,
                    r.LastOrderDate,
                    r.Customer.CreatedDate,
                    r.Customer.UpdatedDate))
                .ToList();

            return PagedResult<WmsCustomerListItem>.Create(items, pageNumber, pageSize, totalCount);
        }

        private IQueryable<WmsCustomer> ApplyFilters(IQueryable<WmsCustomer> query, WmsCustomerListRequest request)
        {
            if (request.CustomerTypeCode is { } customerTypeCode)
                query = query.Where(c => c.CustomerTypeCode == customerTypeCode);
            if (!string.IsNullOrWhiteSpace(request.SourceProvider))
                query = query.Where(c => c.SourceProvider == request.SourceProvider);
            if (request.IsActive is { } isActive)
                query = query.Where(c => c.IsActive == isActive);
            if (request.IsIndividualAcc is { } isIndividualAcc)
                query = query.Where(c => c.IsIndividualAcc == isIndividualAcc);

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                // Kolon collation'ı büyük/küçük harf duyarsız olduğu için ToLower kullanılmaz (index korunur).
                var term = request.SearchTerm.Trim();
                var customerDescs = _context.Set<WmsCustomerDesc>();
                var communications = _context.Set<WmsCustomerCommunication>();

                query = query.Where(c =>
                    c.CustomerCode.Contains(term) ||
                    (c.FirstLastName != null && c.FirstLastName.Contains(term)) ||
                    (c.TaxNumber != null && c.TaxNumber.Contains(term)) ||
                    (c.IdentityNum != null && c.IdentityNum.Contains(term)) ||
                    (c.ExternalCustomerId != null && c.ExternalCustomerId.Contains(term)) ||
                    customerDescs.Any(d => d.CompanyId == c.CompanyId && d.CustomerTypeCode == c.CustomerTypeCode
                        && d.CustomerCode == c.CustomerCode && d.CustomerDescription.Contains(term)) ||
                    communications.Any(m => m.CompanyId == c.CompanyId && m.CustomerTypeCode == c.CustomerTypeCode
                        && m.CustomerCode == c.CustomerCode && m.CommAddress.Contains(term)));
            }

            return query;
        }

        private IQueryable<WmsCustomer> ApplySorting(IQueryable<WmsCustomer> query, WmsCustomerListRequest request)
        {
            var descending = request.SortDescending;
            var customerDescs = _context.Set<WmsCustomerDesc>();
            var orders = _context.Set<WmsOrder>();

            IOrderedQueryable<WmsCustomer> ordered = request.SortBy?.Trim().ToLowerInvariant() switch
            {
                "customercode" => query.OrderByDirection(c => c.CustomerCode, descending),
                "customertypecode" => query.OrderByDirection(c => c.CustomerTypeCode, descending),
                "customername" => query.OrderByDirection(c => customerDescs
                    .Where(d => d.CompanyId == c.CompanyId && d.CustomerTypeCode == c.CustomerTypeCode && d.CustomerCode == c.CustomerCode && d.LangCode == Lang)
                    .Select(d => d.CustomerDescription)
                    .FirstOrDefault() ?? c.FirstLastName, descending),
                "ordercount" => query.OrderByDirection(c => orders.Count(o => o.CompanyId == c.CompanyId
                    && o.CustomerTypeCode == c.CustomerTypeCode && o.CustomerCode == c.CustomerCode && !o.IsCancelOrder), descending),
                "lastorderdate" => query.OrderByDirection(c => orders
                    .Where(o => o.CompanyId == c.CompanyId && o.CustomerTypeCode == c.CustomerTypeCode && o.CustomerCode == c.CustomerCode)
                    .Max(o => (DateOnly?)o.OrderDate), descending),
                "createddate" => query.OrderByDirection(c => c.CreatedDate, descending),
                "updateddate" => query.OrderByDirection(c => c.UpdatedDate, descending),
                // Sıralama verilmezse en yeni kart başa gelir.
                _ => query.OrderByDescending(c => c.CreatedDate)
            };

            return ordered.ThenBy(c => c.Id);
        }

        // ══════════════════════════════════════════════════════════════
        // Detay
        // ══════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<WmsCustomerDetailResponse> GetDetailAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var customer = await _context.Set<WmsCustomer>().AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
            if (customer is null)
                throw WmsErrors.WmsCustomerNotFound;

            var companyId = customer.CompanyId;
            var typeCode = customer.CustomerTypeCode;
            var code = customer.CustomerCode;

            var customerName = await _context.Set<WmsCustomerDesc>().AsNoTracking()
                .Where(d => d.CompanyId == companyId && d.CustomerTypeCode == typeCode && d.CustomerCode == code && d.LangCode == Lang)
                .Select(d => d.CustomerDescription)
                .FirstOrDefaultAsync(cancellationToken);

            var defaults = await _context.Set<WmsCustomerDefault>().AsNoTracking()
                .FirstOrDefaultAsync(d => d.CompanyId == companyId && d.CustomerTypeCode == typeCode && d.CustomerCode == code, cancellationToken);

            var communications = await _context.Set<WmsCustomerCommunication>().AsNoTracking()
                .Where(c => c.CompanyId == companyId && c.CustomerTypeCode == typeCode && c.CustomerCode == code)
                .OrderBy(c => c.CommunicationTypeCode)
                .ThenByDescending(c => c.UpdatedDate)
                .ToListAsync(cancellationToken);

            var addresses = await _context.Set<WmsCustomerAddress>().AsNoTracking()
                .Where(a => a.CompanyId == companyId && a.CustomerTypeCode == typeCode && a.CustomerCode == code)
                .OrderBy(a => a.AddressTypeCode)
                .ThenByDescending(a => a.UpdatedDate)
                .ToListAsync(cancellationToken);

            var attributes = await GetAttributesAsync(customer, cancellationToken);
            var orderStats = await GetOrderStatsAsync(customer, cancellationToken);
            var recentOrders = await _orderQueryService.GetListAsync(
                new WmsOrderListRequest(companyId, PageSize: RecentOrderCount, CustomerTypeCode: typeCode, CustomerCode: code),
                cancellationToken);

            var communicationTypeDescriptions = await _context.GetCommunicationTypeDescriptionsAsync(cancellationToken);
            var geography = await _context.GetGeographyDescriptionsAsync(
                addresses.Select(a => a.CountryCode),
                addresses.Select(a => a.StateCode),
                addresses.Select(a => a.CityCode),
                addresses.Select(a => a.DistrictCode),
                addresses.Select(a => a.TaxOfficeCode).Append(customer.TaxOfficeCode),
                cancellationToken);

            var card = await BuildCardAsync(customer, customerName, geography, cancellationToken);
            var defaultCommunicationIds = new[]
            {
                defaults?.CommunicationId,
                defaults?.PersonalMobileId,
                defaults?.EArchiveEMailCommunicationId,
                defaults?.EArchiveMobileCommunicationId
            };

            return new WmsCustomerDetailResponse(
                card,
                communications.Select(c => new WmsCustomerCommunicationDetail(
                        c.Id,
                        c.CommunicationTypeCode,
                        communicationTypeDescriptions.Describe(c.CommunicationTypeCode),
                        c.CommAddress,
                        c.CanSendAdvert,
                        c.IsConfirmed,
                        defaultCommunicationIds.Contains(c.Id),
                        c.CreatedDate,
                        c.UpdatedDate))
                    .ToList(),
                addresses.Select(a => new WmsCustomerAddressDetail(
                        a.Id,
                        a.AddressTypeCode,
                        a.ExternalAddressId,
                        a.RecipientFirstName,
                        a.RecipientLastName,
                        a.RecipientCompanyName,
                        a.RecipientPhone,
                        a.Address,
                        a.CountryCode,
                        geography.Countries.Describe(a.CountryCode),
                        a.StateCode,
                        geography.States.Describe(a.StateCode),
                        a.CityCode,
                        geography.Cities.Describe(a.CityCode),
                        a.DistrictCode,
                        geography.Districts.Describe(a.DistrictCode),
                        a.QuarterName,
                        a.ZipCode,
                        a.TaxOfficeCode,
                        geography.TaxOffices.Describe(a.TaxOfficeCode),
                        a.TaxNumber,
                        defaults?.ShippingAddressId == a.Id,
                        defaults?.BillingAddressId == a.Id,
                        a.CreatedDate,
                        a.UpdatedDate))
                    .ToList(),
                attributes,
                orderStats,
                recentOrders.Items);
        }

        private async Task<WmsCustomerCardDetail> BuildCardAsync(
            WmsCustomer customer,
            string? customerName,
            WmsGeographyDescriptions geography,
            CancellationToken cancellationToken)
        {
            var customerTypeDescriptions = await _context.GetCustomerTypeDescriptionsAsync(cancellationToken);
            var officeDescriptions = await _context.GetOfficeDescriptionsAsync(customer.CompanyId, new[] { customer.OfficeCode }, cancellationToken);
            var currencyDescriptions = await _context.GetCurrencyDescriptionsAsync(new[] { customer.CurrencyCode }, cancellationToken);
            var userNames = await _context.GetUserNamesAsync(new[] { customer.CreatedUserId, customer.LastUpdatedUserId }, cancellationToken);

            return new WmsCustomerCardDetail(
                customer.Id,
                customer.CompanyId,
                customer.CustomerTypeCode,
                customerTypeDescriptions.Describe(customer.CustomerTypeCode),
                customer.CustomerCode,
                customerName ?? customer.FirstLastName,
                customer.FirstName,
                customer.LastName,
                customer.FirstLastName,
                customer.IsIndividualAcc,
                customer.TaxOfficeCode,
                geography.TaxOffices.Describe(customer.TaxOfficeCode),
                customer.TaxNumber,
                customer.IdentityNum,
                customer.IsSubjectToEInvoice,
                customer.OfficeCode,
                officeDescriptions.Describe(customer.OfficeCode),
                customer.DataLanguageCode,
                customer.CurrencyCode,
                currencyDescriptions.Describe(customer.CurrencyCode),
                customer.IsSendAdvertSMS,
                customer.IsSendAdvertMail,
                customer.SourceProvider,
                customer.ExternalCustomerId,
                customer.IsActive,
                customer.CreatedUserId,
                userNames.Describe(customer.CreatedUserId),
                customer.LastUpdatedUserId,
                userNames.Describe(customer.LastUpdatedUserId),
                customer.CreatedDate,
                customer.UpdatedDate);
        }

        private async Task<List<WmsCustomerAttributeDetail>> GetAttributesAsync(WmsCustomer customer, CancellationToken cancellationToken)
        {
            var attributes = await _context.Set<WmsCustomerAttribute>().AsNoTracking()
                .Where(a => a.CompanyId == customer.CompanyId && a.CustomerTypeCode == customer.CustomerTypeCode && a.CustomerCode == customer.CustomerCode)
                .OrderBy(a => a.AttributeTypeCode)
                .ToListAsync(cancellationToken);
            if (attributes.Count == 0)
                return new List<WmsCustomerAttributeDetail>();

            var typeCodes = WmsDescriptionLookups.DistinctCodes(attributes.Select(a => a.AttributeTypeCode));
            var typeDescriptions = await _context.Set<WmsCustomerAttributeTypeDesc>().AsNoTracking()
                .Where(d => d.CompanyId == customer.CompanyId && d.CustomerTypeCode == customer.CustomerTypeCode
                    && d.LangCode == Lang && typeCodes.Contains(d.AttributeTypeCode))
                .Select(d => new { d.AttributeTypeCode, d.AttributeTypeDescription })
                .ToListAsync(cancellationToken);

            return attributes.Select(a => new WmsCustomerAttributeDetail(
                    a.Id,
                    a.AttributeTypeCode,
                    typeDescriptions.FirstOrDefault(d => string.Equals(d.AttributeTypeCode, a.AttributeTypeCode, StringComparison.OrdinalIgnoreCase))?.AttributeTypeDescription,
                    a.AttributeCode,
                    a.AttributeValue))
                .ToList();
        }

        /// <summary>Sipariş sayıları ve tarihleri SQL'de toplanır; tutar iptal olmayan siparişlerin belge dövizine göre kırılır.</summary>
        private async Task<WmsCustomerOrderStats> GetOrderStatsAsync(WmsCustomer customer, CancellationToken cancellationToken)
        {
            var customerOrders = _context.Set<WmsOrder>().AsNoTracking()
                .Where(o => o.CompanyId == customer.CompanyId && o.CustomerTypeCode == customer.CustomerTypeCode && o.CustomerCode == customer.CustomerCode);

            var summary = await customerOrders
                .GroupBy(o => 1)
                .Select(g => new
                {
                    OrderCount = g.Count(o => !o.IsCancelOrder),
                    CancelledOrderCount = g.Count(o => o.IsCancelOrder),
                    FirstOrderDate = g.Min(o => (DateOnly?)o.OrderDate),
                    LastOrderDate = g.Max(o => (DateOnly?)o.OrderDate)
                })
                .FirstOrDefaultAsync(cancellationToken);

            var lines = _context.Set<WmsOrderLine>();
            var lineCurrencies = _context.Set<WmsOrderLineCurrency>();
            var totals = await (from o in customerOrders
                                where !o.IsCancelOrder
                                join l in lines on o.Id equals l.OrderHeaderId
                                join c in lineCurrencies
                                    on new { LineId = l.Id, CurrencyCode = l.Doc_CurrencyCode }
                                    equals new { LineId = c.OrderLineId, c.CurrencyCode }
                                group c by c.CurrencyCode into g
                                select new WmsCurrencyAmount(g.Key, g.Sum(x => x.NetAmount)))
                .ToListAsync(cancellationToken);

            return new WmsCustomerOrderStats(
                summary?.OrderCount ?? 0,
                summary?.CancelledOrderCount ?? 0,
                summary?.FirstOrderDate,
                summary?.LastOrderDate,
                totals);
        }
    }
}
