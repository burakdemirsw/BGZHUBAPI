using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrderTracking.Application.DTOs.Return;
using OrderTracking.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Services.Return
{
    /// <inheritdoc />
    public sealed class WmsReturnClaimReportService(
        WmsHubDbContext context,
        WmsCompanyCatalog catalog,
        ICompanyAccessService companyAccessService,
        IOrderTrackingLinkService orderTrackingLinkService,
        IOrderTrackingOrderReader orderReader,
        ILogger<WmsReturnClaimReportService> logger) : IWmsReturnClaimReportService
    {
        private const string TurkeyTimeZoneId = "Europe/Istanbul";

        /// <summary>Aralık verilmezse son bu kadar gün (bugün dahil).</summary>
        private const int DefaultDays = 30;

        private const int MaxDays = 366;

        /// <summary>dbo.WmsReturnClaimStatus: 9 İptal.</summary>
        private const byte CancelledStatusCode = 9;

        /// <summary>Raporun günleri (Türkiye) ve bu günlerin UTC karşılığı; bitiş anı aralığa girmez.</summary>
        private sealed record ReportRange(DateTime Start, DateTime End, DateTime StartUtc, DateTime EndUtc);

        /// <inheritdoc />
        public async Task<WmsReturnClaimReportResponse> GetAsync(
            Guid userId,
            WmsReturnClaimReportRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            await companyAccessService.EnsureCanAccessCompanyAsync(userId, request.CompanyId, cancellationToken);

            var range = ResolveRange(request);
            var claimQuery = ClaimsIn(request.CompanyId, range);

            var claimRows = await claimQuery
                .Select(c => new { c.Id, c.OrderNumber, c.StatusCode, c.ClaimDate, c.DecidedDate, c.ReturnReasonCode, c.AfterReturnActionCode })
                .ToListAsync(cancellationToken);

            var lines = await context.Set<WmsReturnClaimLine>().AsNoTracking()
                .Where(l => claimQuery.Any(c => c.Id == l.ClaimHeaderId))
                .OrderByDescending(l => l.CreatedDate)
                .Select(l => new WmsReturnClaimReportLine(
                    l.ClaimHeaderId, l.ItemCode, l.ItemDim1Code, l.Barcode, l.ItemDescription, l.VariantDescription,
                    l.SourceImageUrl, l.Quantity, l.ReturnReasonCode))
                .ToListAsync(cancellationToken);

            var turkey = TimeZoneInfo.FindSystemTimeZoneById(TurkeyTimeZoneId);
            var claims = claimRows
                .Select(c => new WmsReturnClaimReportClaim(
                    c.Id, c.OrderNumber, c.StatusCode, c.ClaimDate,
                    TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(c.ClaimDate, DateTimeKind.Utc), turkey).Date,
                    c.DecidedDate, c.ReturnReasonCode, c.AfterReturnActionCode))
                .ToList();

            var names = await ReadNamesAsync(request.CompanyId, lines, cancellationToken);
            return WmsReturnClaimReportBuilder.Build(range.Start, range.End, claims, lines, names);
        }

        /// <inheritdoc />
        public async Task<WmsReturnClaimRateResponse> GetRateAsync(
            Guid userId,
            WmsReturnClaimReportRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            await companyAccessService.EnsureCanAccessCompanyAsync(userId, request.CompanyId, cancellationToken);

            var range = ResolveRange(request);
            var returnOrders = await ClaimsIn(request.CompanyId, range)
                .Where(c => c.StatusCode != CancelledStatusCode)
                .GroupBy(c => c.ExtensionCode)
                .Select(g => new { Code = g.Key, Count = g.Select(c => c.OrderNumber).Distinct().Count() })
                .ToListAsync(cancellationToken);

            var rows = new List<WmsReturnClaimRateRow>();
            foreach (var site in await orderTrackingLinkService.GetProvidersAsync(request.CompanyId, cancellationToken))
            {
                var returnCount = returnOrders
                    .Where(r => string.Equals(r.Code, site.Code, StringComparison.OrdinalIgnoreCase))
                    .Sum(r => r.Count);

                var (orderCount, error) = await CountOrdersAsync(request.CompanyId, site.ExtensionId, range, cancellationToken);
                rows.Add(new WmsReturnClaimRateRow(site.Name, orderCount, returnCount, error));
            }

            var counted = rows.Where(r => r.OrderCount is not null).ToList();
            var orders = counted.Sum(r => r.OrderCount!.Value);
            var returns = counted.Sum(r => r.ReturnOrderCount);

            return new WmsReturnClaimRateResponse(
                orders == 0 ? null : Math.Round(returns * 100d / orders, 2, MidpointRounding.AwayFromZero),
                orders,
                returns,
                rows);
        }

        /// <summary>Bir sitenin sipariş sayısı okunamazsa rapor bozulmaz; sebebi satırda döner.</summary>
        private async Task<(int? Count, string? Error)> CountOrdersAsync(
            Guid companyId,
            Guid extensionId,
            ReportRange range,
            CancellationToken cancellationToken)
        {
            try
            {
                var count = await orderReader.CountAsync(companyId, extensionId, range.StartUtc, range.EndUtc, cancellationToken);
                return count is null
                    ? (null, "Bu aralıktaki sipariş sayısı çok fazla; daha kısa bir aralık seçin.")
                    : (count, null);
            }
            catch (AppException ex)
            {
                return (null, ex.Message);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "İade oranı için sipariş sayısı okunamadı. CompanyId={CompanyId} ExtensionId={ExtensionId}", companyId, extensionId);
                return (null, "Siteden sipariş sayısı okunamadı.");
            }
        }

        private IQueryable<WmsReturnClaim> ClaimsIn(Guid companyId, ReportRange range) =>
            context.Set<WmsReturnClaim>().AsNoTracking()
                .Where(c => c.CompanyId == companyId && c.ClaimDate >= range.StartUtc && c.ClaimDate < range.EndUtc);

        /// <summary>Panel günleri Türkiye saatiyle seçer; kayıtlar UTC tutulur. Bitiş günü dahildir.</summary>
        private static ReportRange ResolveRange(WmsReturnClaimReportRequest request)
        {
            var turkey = TimeZoneInfo.FindSystemTimeZoneById(TurkeyTimeZoneId);
            var today = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, turkey).Date;
            var end = DateTime.SpecifyKind((request.EndDate ?? today).Date, DateTimeKind.Unspecified);
            var start = DateTime.SpecifyKind((request.StartDate ?? end.AddDays(1 - DefaultDays)).Date, DateTimeKind.Unspecified);

            if (start > end || (end - start).TotalDays + 1 > MaxDays)
                throw WmsErrors.ReturnClaimReportRangeInvalid(MaxDays);

            return new ReportRange(
                start, end, TimeZoneInfo.ConvertTimeToUtc(start, turkey), TimeZoneInfo.ConvertTimeToUtc(end.AddDays(1), turkey));
        }

        private async Task<WmsReturnClaimReportNames> ReadNamesAsync(
            Guid companyId,
            List<WmsReturnClaimReportLine> lines,
            CancellationToken cancellationToken)
        {
            var reasons = await context.Set<WmsReturnClaimReason>().AsNoTracking()
                .Where(r => r.CompanyId == companyId)
                .ToDictionaryAsync(r => r.ReturnCode, r => r.ReturnReasonDescription, StringComparer.OrdinalIgnoreCase, cancellationToken);

            var actions = await context.Set<WmsAfterReturnClaimAction>().AsNoTracking()
                .ToDictionaryAsync(a => a.ActionCode, a => a.ActionDescription, StringComparer.OrdinalIgnoreCase, cancellationToken);

            // Adı siparişten yazılmamış (eski) satırların adı, ürün WMS'e aktarılmışsa katalogdan okunur.
            var unnamedCodes = lines
                .Where(l => l.ItemDescription is null && l.ItemCode is not null)
                .Select(l => l.ItemCode!)
                .Distinct()
                .ToList();

            var items = unnamedCodes.Count == 0 || !catalog.Has(companyId)
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : await catalog.Set<WmsItemDescription>(companyId)
                    .Where(d => d.CompanyId == companyId && d.LangCode == WmsDefaults.LangCode && unnamedCodes.Contains(d.ItemCode))
                    .ToDictionaryAsync(d => d.ItemCode, d => d.ItemDescription, StringComparer.OrdinalIgnoreCase, cancellationToken);

            return new WmsReturnClaimReportNames(reasons, actions, items);
        }
    }
}
