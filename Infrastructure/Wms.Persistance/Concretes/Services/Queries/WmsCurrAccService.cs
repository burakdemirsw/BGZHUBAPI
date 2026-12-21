using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Common;
using Wms.Application.DTOs.CurrAcc;
using Wms.Application.DTOs.Order;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Queries
{
    /// <summary>
    /// Cari hesap liste/detay ekranlarının okuma servisi. Cari kart kod anahtarıyla
    /// (CompanyId, CurrAccTypeCode, CurrAccCode) açıklama, iletişim, adres, öznitelik ve sipariş tablolarına
    /// bağlandığı için <see cref="WmsDbContext"/> üzerinden salt okunur sorgu yapar; kayıt yazmaz.
    /// Son siparişler sipariş listesiyle aynı şekilde dönsün diye <see cref="IWmsOrderService"/> kullanılır.
    /// </summary>
    public sealed class WmsCurrAccService : IWmsCurrAccService
    {
        private const string Lang = WmsDefaults.LangCode;
        private const byte ShippingAddressType = (byte)WmsAddressType.Shipping;
        private const byte EmailCommunicationType = (byte)WmsCommunicationTypeCode.Email;
        private const byte MobileCommunicationType = (byte)WmsCommunicationTypeCode.Mobile;
        private const int RecentOrderCount = 10;

        private readonly WmsDbContext _context;
        private readonly IWmsOrderService _orderService;

        public WmsCurrAccService(WmsDbContext context, IWmsOrderService orderService)
        {
            _context = context;
            _orderService = orderService;
        }

        // ══════════════════════════════════════════════════════════════
        // Liste
        // ══════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<PagedResult<WmsCurrAccListItem>> GetListAsync(WmsCurrAccListRequest request, CancellationToken cancellationToken = default)
        {
            var pageNumber = WmsPagination.NormalizePageNumber(request.PageNumber);
            var pageSize = WmsPagination.NormalizePageSize(request.PageSize);

            var query = ApplyFilters(
                _context.Set<WmsCurrAcc>().AsNoTracking().Where(c => c.CompanyId == request.CompanyId),
                request);

            var totalCount = await query.CountAsync(cancellationToken);

            var currAccDescs = _context.Set<WmsCurrAccDesc>();
            var communications = _context.Set<WmsCurrAccCommunication>();
            var addresses = _context.Set<WmsCurrAccPostalAddress>();
            var defaults = _context.Set<WmsCurrAccDefault>();
            var orders = _context.Set<WmsOrder>();

            var rows = await ApplySorting(query, request)
                .Page(pageNumber, pageSize)
                .Select(c => new
                {
                    CurrAcc = c,
                    CurrAccName = currAccDescs
                        .Where(d => d.CompanyId == c.CompanyId && d.CurrAccTypeCode == c.CurrAccTypeCode && d.CurrAccCode == c.CurrAccCode && d.LangCode == Lang)
                        .Select(d => d.CurrAccDescription)
                        .FirstOrDefault(),
                    Email = communications
                        .Where(m => m.CompanyId == c.CompanyId && m.CurrAccTypeCode == c.CurrAccTypeCode && m.CurrAccCode == c.CurrAccCode && m.CommunicationTypeCode == EmailCommunicationType)
                        .OrderByDescending(m => m.UpdatedDate)
                        .Select(m => m.CommAddress)
                        .FirstOrDefault(),
                    Mobile = communications
                        .Where(m => m.CompanyId == c.CompanyId && m.CurrAccTypeCode == c.CurrAccTypeCode && m.CurrAccCode == c.CurrAccCode && m.CommunicationTypeCode == MobileCommunicationType)
                        .OrderByDescending(m => m.UpdatedDate)
                        .Select(m => m.CommAddress)
                        .FirstOrDefault(),
                    // Varsayılan teslimat adresi esastır; tanımlı değilse en son güncellenen teslimat adresine düşülür.
                    CityCode = addresses
                        .Where(a => a.CompanyId == c.CompanyId && a.CurrAccTypeCode == c.CurrAccTypeCode && a.CurrAccCode == c.CurrAccCode && a.AddressTypeCode == ShippingAddressType)
                        .OrderByDescending(a => defaults.Any(d => d.CompanyId == c.CompanyId && d.CurrAccTypeCode == c.CurrAccTypeCode
                            && d.CurrAccCode == c.CurrAccCode && d.ShippingAddressId == a.Id))
                        .ThenByDescending(a => a.UpdatedDate)
                        .Select(a => a.CityCode)
                        .FirstOrDefault(),
                    OrderCount = orders.Count(o => o.CompanyId == c.CompanyId && o.CurrAccTypeCode == c.CurrAccTypeCode
                        && o.CurrAccCode == c.CurrAccCode && !o.IsCancelOrder),
                    LastOrderDate = orders
                        .Where(o => o.CompanyId == c.CompanyId && o.CurrAccTypeCode == c.CurrAccTypeCode && o.CurrAccCode == c.CurrAccCode)
                        .Max(o => (DateOnly?)o.OrderDate)
                })
                .ToListAsync(cancellationToken);

            var currAccTypeDescriptions = await _context.GetCurrAccTypeDescriptionsAsync(cancellationToken);
            var cityDescriptions = await _context.GetCityDescriptionsAsync(
                WmsDescriptionLookups.DistinctCodes(rows.Select(r => r.CityCode)), cancellationToken);

            var items = rows.Select(r => new WmsCurrAccListItem(
                    r.CurrAcc.Id,
                    r.CurrAcc.CurrAccTypeCode,
                    currAccTypeDescriptions.Describe(r.CurrAcc.CurrAccTypeCode),
                    r.CurrAcc.CurrAccCode,
                    r.CurrAccName ?? r.CurrAcc.FirstLastName,
                    r.CurrAcc.FirstName,
                    r.CurrAcc.LastName,
                    r.CurrAcc.IsIndividualAcc,
                    r.CurrAcc.TaxNumber,
                    r.CurrAcc.IdentityNum,
                    r.Email,
                    r.Mobile,
                    cityDescriptions.Describe(r.CityCode),
                    r.CurrAcc.OfficeCode,
                    r.CurrAcc.SourceProvider,
                    r.CurrAcc.ExternalCurrAccId,
                    r.CurrAcc.IsActive,
                    r.OrderCount,
                    r.LastOrderDate,
                    r.CurrAcc.CreatedDate,
                    r.CurrAcc.UpdatedDate))
                .ToList();

            return PagedResult<WmsCurrAccListItem>.Create(items, pageNumber, pageSize, totalCount);
        }

        private IQueryable<WmsCurrAcc> ApplyFilters(IQueryable<WmsCurrAcc> query, WmsCurrAccListRequest request)
        {
            if (request.CurrAccTypeCode is { } currAccTypeCode)
                query = query.Where(c => c.CurrAccTypeCode == currAccTypeCode);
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
                var currAccDescs = _context.Set<WmsCurrAccDesc>();
                var communications = _context.Set<WmsCurrAccCommunication>();

                query = query.Where(c =>
                    c.CurrAccCode.Contains(term) ||
                    (c.FirstLastName != null && c.FirstLastName.Contains(term)) ||
                    (c.TaxNumber != null && c.TaxNumber.Contains(term)) ||
                    (c.IdentityNum != null && c.IdentityNum.Contains(term)) ||
                    (c.ExternalCurrAccId != null && c.ExternalCurrAccId.Contains(term)) ||
                    currAccDescs.Any(d => d.CompanyId == c.CompanyId && d.CurrAccTypeCode == c.CurrAccTypeCode
                        && d.CurrAccCode == c.CurrAccCode && d.CurrAccDescription.Contains(term)) ||
                    communications.Any(m => m.CompanyId == c.CompanyId && m.CurrAccTypeCode == c.CurrAccTypeCode
                        && m.CurrAccCode == c.CurrAccCode && m.CommAddress.Contains(term)));
            }

            return query;
        }

        private IQueryable<WmsCurrAcc> ApplySorting(IQueryable<WmsCurrAcc> query, WmsCurrAccListRequest request)
        {
            var descending = request.SortDescending;
            var currAccDescs = _context.Set<WmsCurrAccDesc>();
            var orders = _context.Set<WmsOrder>();

            IOrderedQueryable<WmsCurrAcc> ordered = request.SortBy?.Trim().ToLowerInvariant() switch
            {
                "curracccode" => query.OrderByDirection(c => c.CurrAccCode, descending),
                "curracctypecode" => query.OrderByDirection(c => c.CurrAccTypeCode, descending),
                "curraccname" => query.OrderByDirection(c => currAccDescs
                    .Where(d => d.CompanyId == c.CompanyId && d.CurrAccTypeCode == c.CurrAccTypeCode && d.CurrAccCode == c.CurrAccCode && d.LangCode == Lang)
                    .Select(d => d.CurrAccDescription)
                    .FirstOrDefault() ?? c.FirstLastName, descending),
                "ordercount" => query.OrderByDirection(c => orders.Count(o => o.CompanyId == c.CompanyId
                    && o.CurrAccTypeCode == c.CurrAccTypeCode && o.CurrAccCode == c.CurrAccCode && !o.IsCancelOrder), descending),
                "lastorderdate" => query.OrderByDirection(c => orders
                    .Where(o => o.CompanyId == c.CompanyId && o.CurrAccTypeCode == c.CurrAccTypeCode && o.CurrAccCode == c.CurrAccCode)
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
        public async Task<WmsCurrAccDetailResponse> GetDetailAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var currAcc = await _context.Set<WmsCurrAcc>().AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
            if (currAcc is null)
                throw WmsErrors.WmsCurrAccNotFound;

            var companyId = currAcc.CompanyId;
            var typeCode = currAcc.CurrAccTypeCode;
            var code = currAcc.CurrAccCode;

            var currAccName = await _context.Set<WmsCurrAccDesc>().AsNoTracking()
                .Where(d => d.CompanyId == companyId && d.CurrAccTypeCode == typeCode && d.CurrAccCode == code && d.LangCode == Lang)
                .Select(d => d.CurrAccDescription)
                .FirstOrDefaultAsync(cancellationToken);

            var defaults = await _context.Set<WmsCurrAccDefault>().AsNoTracking()
                .FirstOrDefaultAsync(d => d.CompanyId == companyId && d.CurrAccTypeCode == typeCode && d.CurrAccCode == code, cancellationToken);

            var communications = await _context.Set<WmsCurrAccCommunication>().AsNoTracking()
                .Where(c => c.CompanyId == companyId && c.CurrAccTypeCode == typeCode && c.CurrAccCode == code)
                .OrderBy(c => c.CommunicationTypeCode)
                .ThenByDescending(c => c.UpdatedDate)
                .ToListAsync(cancellationToken);

            var addresses = await _context.Set<WmsCurrAccPostalAddress>().AsNoTracking()
                .Where(a => a.CompanyId == companyId && a.CurrAccTypeCode == typeCode && a.CurrAccCode == code)
                .OrderBy(a => a.AddressTypeCode)
                .ThenByDescending(a => a.UpdatedDate)
                .ToListAsync(cancellationToken);

            var attributes = await GetAttributesAsync(currAcc, cancellationToken);
            var orderStats = await GetOrderStatsAsync(currAcc, cancellationToken);
            var recentOrders = await _orderService.GetListAsync(
                new WmsOrderListRequest(companyId, PageSize: RecentOrderCount, CurrAccTypeCode: typeCode, CurrAccCode: code),
                cancellationToken);

            var communicationTypeDescriptions = await _context.GetCommunicationTypeDescriptionsAsync(cancellationToken);
            var geography = await _context.GetGeographyDescriptionsAsync(
                addresses.Select(a => a.CountryCode),
                addresses.Select(a => a.StateCode),
                addresses.Select(a => a.CityCode),
                addresses.Select(a => a.DistrictCode),
                addresses.Select(a => a.TaxOfficeCode).Append(currAcc.TaxOfficeCode),
                cancellationToken);

            var card = await BuildCardAsync(currAcc, currAccName, geography, cancellationToken);
            var defaultCommunicationIds = new[]
            {
                defaults?.CommunicationId,
                defaults?.PersonalMobileId,
                defaults?.EArchiveEMailCommunicationId,
                defaults?.EArchiveMobileCommunicationId
            };

            return new WmsCurrAccDetailResponse(
                card,
                communications.Select(c => new WmsCurrAccCommunicationDetail(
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
                addresses.Select(a => new WmsCurrAccPostalAddressDetail(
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

        private async Task<WmsCurrAccCardDetail> BuildCardAsync(
            WmsCurrAcc currAcc,
            string? currAccName,
            WmsGeographyDescriptions geography,
            CancellationToken cancellationToken)
        {
            var currAccTypeDescriptions = await _context.GetCurrAccTypeDescriptionsAsync(cancellationToken);
            var officeDescriptions = await _context.GetOfficeDescriptionsAsync(currAcc.CompanyId, new[] { currAcc.OfficeCode }, cancellationToken);
            var currencyDescriptions = await _context.GetCurrencyDescriptionsAsync(new[] { currAcc.CurrencyCode }, cancellationToken);
            var userNames = await _context.GetUserNamesAsync(new[] { currAcc.CreatedUserId, currAcc.LastUpdatedUserId }, cancellationToken);

            return new WmsCurrAccCardDetail(
                currAcc.Id,
                currAcc.CompanyId,
                currAcc.CurrAccTypeCode,
                currAccTypeDescriptions.Describe(currAcc.CurrAccTypeCode),
                currAcc.CurrAccCode,
                currAccName ?? currAcc.FirstLastName,
                currAcc.FirstName,
                currAcc.LastName,
                currAcc.FirstLastName,
                currAcc.IsIndividualAcc,
                currAcc.TaxOfficeCode,
                geography.TaxOffices.Describe(currAcc.TaxOfficeCode),
                currAcc.TaxNumber,
                currAcc.IdentityNum,
                currAcc.IsSubjectToEInvoice,
                currAcc.IsSubjectToEShipment,
                currAcc.MersisNum,
                currAcc.IsVIP,
                currAcc.IBAN,
                currAcc.OfficeCode,
                officeDescriptions.Describe(currAcc.OfficeCode),
                currAcc.DataLanguageCode,
                currAcc.CurrencyCode,
                currencyDescriptions.Describe(currAcc.CurrencyCode),
                currAcc.IsSendAdvertSMS,
                currAcc.IsSendAdvertMail,
                currAcc.SourceProvider,
                currAcc.ExternalCurrAccId,
                currAcc.IsActive,
                currAcc.CreatedUserId,
                userNames.Describe(currAcc.CreatedUserId),
                currAcc.LastUpdatedUserId,
                userNames.Describe(currAcc.LastUpdatedUserId),
                currAcc.CreatedDate,
                currAcc.UpdatedDate);
        }

        private async Task<List<WmsCurrAccAttributeDetail>> GetAttributesAsync(WmsCurrAcc currAcc, CancellationToken cancellationToken)
        {
            var attributes = await _context.Set<WmsCurrAccAttributeAssignment>().AsNoTracking()
                .Where(a => a.CompanyId == currAcc.CompanyId && a.CurrAccTypeCode == currAcc.CurrAccTypeCode && a.CurrAccCode == currAcc.CurrAccCode)
                .OrderBy(a => a.AttributeTypeCode)
                .ToListAsync(cancellationToken);
            if (attributes.Count == 0)
                return new List<WmsCurrAccAttributeDetail>();

            var typeCodes = WmsDescriptionLookups.DistinctCodes(attributes.Select(a => a.AttributeTypeCode));
            var typeDescriptions = await _context.Set<WmsCurrAccAttributeTypeDesc>().AsNoTracking()
                .Where(d => d.CompanyId == currAcc.CompanyId && d.CurrAccTypeCode == currAcc.CurrAccTypeCode
                    && d.LangCode == Lang && typeCodes.Contains(d.AttributeTypeCode))
                .Select(d => new { d.AttributeTypeCode, d.AttributeTypeDescription })
                .ToListAsync(cancellationToken);

            return attributes.Select(a => new WmsCurrAccAttributeDetail(
                    a.Id,
                    a.AttributeTypeCode,
                    typeDescriptions.FirstOrDefault(d => string.Equals(d.AttributeTypeCode, a.AttributeTypeCode, StringComparison.OrdinalIgnoreCase))?.AttributeTypeDescription,
                    a.AttributeCode,
                    a.AttributeValue))
                .ToList();
        }

        /// <summary>Sipariş sayıları ve tarihleri SQL'de toplanır; tutar iptal olmayan siparişlerin belge dövizine göre kırılır.</summary>
        private async Task<WmsCurrAccOrderStats> GetOrderStatsAsync(WmsCurrAcc currAcc, CancellationToken cancellationToken)
        {
            var currAccOrders = _context.Set<WmsOrder>().AsNoTracking()
                .Where(o => o.CompanyId == currAcc.CompanyId && o.CurrAccTypeCode == currAcc.CurrAccTypeCode && o.CurrAccCode == currAcc.CurrAccCode);

            var summary = await currAccOrders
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
            var totals = await (from o in currAccOrders
                                where !o.IsCancelOrder
                                join l in lines on o.Id equals l.OrderHeaderId
                                join c in lineCurrencies
                                    on new { LineId = l.Id, CurrencyCode = l.Doc_CurrencyCode }
                                    equals new { LineId = c.OrderLineId, c.CurrencyCode }
                                group c by c.CurrencyCode into g
                                select new WmsCurrencyAmount(g.Key, g.Sum(x => x.NetAmount)))
                .ToListAsync(cancellationToken);

            return new WmsCurrAccOrderStats(
                summary?.OrderCount ?? 0,
                summary?.CancelledOrderCount ?? 0,
                summary?.FirstOrderDate,
                summary?.LastOrderDate,
                totals);
        }
    }
}
