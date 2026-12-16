#nullable enable
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.Repositories;
using OrderTracking.Application.Services;
using OrderTracking.Domain.Entities;
using Wms.Domain.Exceptions;

namespace OrderTracking.Persistance.Concretes.Services
{
    /// <inheritdoc />
    public class OrderTrackingUsageService : IOrderTrackingUsageService
    {
        private const int MaxDays = 366;

        /// <summary>Alan adının en uzun hâli (DNS) ve kolonun uzunluğu.</summary>
        private const int MaxHostLength = 253;

        private const string TurkeyTimeZoneId = "Europe/Istanbul";

        private readonly IOrderTrackingUsageEventRepository _eventRepository;
        private readonly IOrderTrackingLinkService _linkService;
        private readonly ICompanyAccessService _companyAccessService;

        public OrderTrackingUsageService(
            IOrderTrackingUsageEventRepository eventRepository,
            IOrderTrackingLinkService linkService,
            ICompanyAccessService companyAccessService)
        {
            _eventRepository = eventRepository;
            _linkService = linkService;
            _companyAccessService = companyAccessService;
        }

        /// <summary>İşlemin yapıldığı site ve sayfaya nereden gelindiği.</summary>
        private sealed record UsageOrigin(Guid CompanyId, Guid ExtensionId, string Source);

        /// <inheritdoc />
        public async Task RecordAsync(OrderTrackingUsageRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            if (request.VisitorId == Guid.Empty || !OrderTrackingUsageCodes.EventTypes.All.Contains(request.EventType))
                return;
            if (await ResolveOriginAsync(request, cancellationToken) is not { } origin)
                return;

            var now = DateTime.UtcNow;
            await _eventRepository.AddAsync(new OrderTrackingUsageEvent
            {
                Id = Guid.NewGuid(),
                CompanyId = origin.CompanyId,
                ExtensionId = origin.ExtensionId,
                VisitorId = request.VisitorId,
                EventType = request.EventType,
                Source = origin.Source,
                ReferrerHost = NormalizeHost(request.ReferrerHost),
                CreatedDate = now,
                UpdatedDate = now
            });
            await _eventRepository.SaveChangesAsync();
        }

        /// <inheritdoc />
        public async Task<OrderTrackingUsageStatsResponse> GetStatsAsync(
            Guid userId,
            OrderTrackingUsageStatsRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            await _companyAccessService.EnsureCanAccessCompanyAsync(userId, request.CompanyId, cancellationToken);

            var (from, to, days) = ResolvePeriod(request);
            var events = _eventRepository.GetWhere(
                x => x.CompanyId == request.CompanyId && x.CreatedDate >= from && x.CreatedDate < to, tracking: false);

            var rows = await events
                .GroupBy(x => x.EventType)
                .Select(g => new
                {
                    EventType = g.Key,
                    // Hem panelden hem bağlantıdan gelen müşteri bir kez sayılır; kaynakların toplamı alınmaz.
                    VisitorCount = g.Select(x => x.VisitorId).Distinct().Count(),
                    EventCount = g.Count(),
                    LastEventDate = g.Max(x => x.CreatedDate)
                })
                .ToListAsync(cancellationToken);

            var sourceRows = await events
                .GroupBy(x => new { x.EventType, x.Source })
                .Select(g => new
                {
                    g.Key.EventType,
                    g.Key.Source,
                    VisitorCount = g.Select(x => x.VisitorId).Distinct().Count(),
                    EventCount = g.Count()
                })
                .ToListAsync(cancellationToken);

            var items = OrderTrackingUsageCodes.EventTypes.All
                .Select(eventType =>
                {
                    var row = rows.FirstOrDefault(r => r.EventType == eventType);
                    var sources = sourceRows
                        .Where(s => s.EventType == eventType)
                        .OrderByDescending(s => s.EventCount)
                        .Select(s => new OrderTrackingUsageSourceResponse(s.Source, s.VisitorCount, s.EventCount))
                        .ToList();
                    return new OrderTrackingUsageItemResponse(
                        eventType, row?.VisitorCount ?? 0, row?.EventCount ?? 0, row?.LastEventDate, sources);
                })
                .ToList();

            return new OrderTrackingUsageStatsResponse(days, items);
        }

        /// <summary>
        /// Uç herkese açık olduğu için istekteki şirket / site doğrulanır: yalnız şirketin uygulamada kullandığı site
        /// kaydedilir, yoksa null.
        /// </summary>
        private async Task<UsageOrigin?> ResolveOriginAsync(
            OrderTrackingUsageRequest request,
            CancellationToken cancellationToken)
        {
            if (!string.IsNullOrWhiteSpace(request.Token))
            {
                var link = await _linkService.ResolveAsync(request.Token, cancellationToken);
                return new UsageOrigin(link.CompanyId, link.ExtensionId, OrderTrackingUsageCodes.Sources.Link);
            }

            if (request.CompanyId is not { } companyId || request.ExtensionId is not { } extensionId)
                return null;

            var sites = await _linkService.GetProvidersAsync(companyId, cancellationToken);
            return sites.Any(s => s.ExtensionId == extensionId)
                ? new UsageOrigin(companyId, extensionId, OrderTrackingUsageCodes.Sources.Panel)
                : null;
        }

        /// <summary>Uç herkese açık: geçerli bir alan adı değilse boş kaydedilir.</summary>
        private static string? NormalizeHost(string? host)
        {
            var value = host?.Trim().ToLowerInvariant();
            return value is { Length: > 0 and <= MaxHostLength } && Uri.CheckHostName(value) == UriHostNameType.Dns
                ? value
                : null;
        }

        /// <summary>
        /// İstekteki Türkiye günlerinin UTC aralığı (bitiş günü dahil, To hariç) ve gün sayısı. Tarih verilmezse bugünle
        /// birlikte son Days gün.
        /// </summary>
        private static (DateTime From, DateTime To, int Days) ResolvePeriod(OrderTrackingUsageStatsRequest request)
        {
            var turkey = TimeZoneInfo.FindSystemTimeZoneById(TurkeyTimeZoneId);
            var today = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, turkey).Date;
            var end = DateTime.SpecifyKind((request.EndDate ?? today).Date, DateTimeKind.Unspecified);
            var start = DateTime.SpecifyKind(
                request.StartDate?.Date ?? end.AddDays(1 - Math.Clamp(request.Days, 1, MaxDays)), DateTimeKind.Unspecified);
            var days = (end - start).Days + 1;
            if (days < 1 || days > MaxDays)
                throw WmsErrors.OrderTrackingUsageRangeInvalid(MaxDays);

            return (TimeZoneInfo.ConvertTimeToUtc(start, turkey), TimeZoneInfo.ConvertTimeToUtc(end.AddDays(1), turkey), days);
        }
    }
}
