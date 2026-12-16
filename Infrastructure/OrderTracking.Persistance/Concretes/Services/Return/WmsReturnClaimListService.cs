using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using OrderTracking.Application.DTOs.Return;
using OrderTracking.Application.Services;
using Wms.Application.DTOs.Common;
using Wms.Domain.Entities;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Services.Return
{
    /// <inheritdoc />
    public sealed class WmsReturnClaimListService(
        WmsHubDbContext context,
        ICompanyAccessService companyAccessService) : IWmsReturnClaimListService
    {
        private const string TurkeyTimeZoneId = "Europe/Istanbul";

        /// <inheritdoc />
        public async Task<PagedResult<WmsReturnClaimRowResponse>> GetPagedAsync(
            Guid userId,
            WmsReturnClaimListRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            await companyAccessService.EnsureCanAccessCompanyAsync(userId, request.CompanyId, cancellationToken);

            var pageNumber = WmsPagination.NormalizePageNumber(request.PageNumber);
            var pageSize = WmsPagination.NormalizePageSize(request.PageSize);
            var photos = context.Set<WmsReturnClaimPhoto>().AsNoTracking();
            var query = Filter(
                context.Set<WmsReturnClaim>().AsNoTracking().Where(c => c.CompanyId == request.CompanyId), request, photos);

            var totalCount = await query.CountAsync(cancellationToken);
            var rows = await query
                .OrderByDescending(c => c.CreatedDate)
                .ThenByDescending(c => c.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(c => new WmsReturnClaimRowResponse(
                    c.Id,
                    c.CompanyId,
                    c.ClaimNumber,
                    c.OrderNumber,
                    c.ExtensionCode,
                    c.ClaimDate,
                    c.StatusCode,
                    c.ReturnReasonCode,
                    c.AfterReturnActionCode,
                    c.CustomerDescription,
                    c.CargoReferenceId,
                    c.CargoTrackingNumber,
                    photos.Where(p => p.ClaimHeaderId == c.Id)
                        .OrderBy(p => p.SortOrder)
                        .Select(p => p.Url)
                        .ToList()))
                .ToListAsync(cancellationToken);

            return PagedResult<WmsReturnClaimRowResponse>.Create(rows, pageNumber, pageSize, totalCount);
        }

        private static IQueryable<WmsReturnClaim> Filter(
            IQueryable<WmsReturnClaim> query,
            WmsReturnClaimListRequest request,
            IQueryable<WmsReturnClaimPhoto> photos)
        {
            var search = request.SearchTerm?.Trim();
            if (!string.IsNullOrEmpty(search))
            {
                query = query.Where(c => c.ClaimNumber.Contains(search)
                    || c.OrderNumber.Contains(search)
                    || (c.CustomerDescription != null && c.CustomerDescription.Contains(search))
                    || (c.CargoTrackingNumber != null && c.CargoTrackingNumber.Contains(search)));
            }

            if (request.StatusCode is { } statusCode)
                query = query.Where(c => c.StatusCode == statusCode);

            var reasonCode = request.ReturnReasonCode?.Trim();
            if (!string.IsNullOrEmpty(reasonCode))
                query = query.Where(c => c.ReturnReasonCode == reasonCode);

            var actionCode = request.AfterReturnActionCode?.Trim();
            if (!string.IsNullOrEmpty(actionCode))
                query = query.Where(c => c.AfterReturnActionCode == actionCode);

            var (startUtc, endUtc) = ResolveRange(request.StartDate, request.EndDate);
            if (startUtc is { } start)
                query = query.Where(c => c.ClaimDate >= start);
            if (endUtc is { } end)
                query = query.Where(c => c.ClaimDate < end);

            if (request.HasPhoto is { } hasPhoto)
            {
                query = hasPhoto
                    ? query.Where(c => photos.Any(p => p.ClaimHeaderId == c.Id))
                    : query.Where(c => !photos.Any(p => p.ClaimHeaderId == c.Id));
            }

            return query;
        }

        /// <summary>Panel günleri Türkiye saatiyle seçer, talepler UTC tutulur; bitiş günü aralığa girer.</summary>
        private static (DateTime? StartUtc, DateTime? EndUtc) ResolveRange(DateTime? startDate, DateTime? endDate)
        {
            if (startDate is { } from && endDate is { } to && from.Date > to.Date)
                throw WmsErrors.ReturnClaimListRangeInvalid;

            var turkey = TimeZoneInfo.FindSystemTimeZoneById(TurkeyTimeZoneId);
            DateTime? ToUtc(DateTime? day, int addDays) => day is { } value
                ? TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(value.Date.AddDays(addDays), DateTimeKind.Unspecified), turkey)
                : null;

            return (ToUtc(startDate, 0), ToUtc(endDate, 1));
        }
    }
}
