using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.ProductAlert;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;
using Statuses = Storefront.Domain.Constants.StorefrontCodes.ProductAlertStatuses;

namespace Storefront.Persistance.Concretes.Services.ProductAlert;

/// <inheritdoc />
/// <remarks>
/// İki türün dönemle ilgili istekleri (dönemde bırakılan, haberi dönemde ya da siparişin sayılabileceği süre içinde giden, bugün
/// bekleyen) küçük satırlar olarak okunur, sayılar bellekte çıkarılır. Sipariş, haberin istendiği ve SMS'in gittiği telefonla eşleşen sohbetlere
/// bakılarak bulunur: sohbette verilen sipariş (<see cref="StorefrontOrder"/>) ya da sitede verilip sohbete bağlanan sipariş
/// (<see cref="StorefrontAttributedOrder"/>, telefon ya da üyelik aynı). Sitede verilip hiçbir sohbetle eşleşmeyen sipariş görülmez.
/// </remarks>
public class StorefrontProductAlertReportService(
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontRepository<StorefrontStockAlert> stockAlertRepository,
    IStorefrontRepository<StorefrontPriceAlert> priceAlertRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontOrder> orderRepository,
    IStorefrontRepository<StorefrontAttributedOrder> attributedRepository,
    StorefrontProductAlertCatalogReader catalogReader) : IStorefrontProductAlertReportService
{
    /// <summary>Dönem verilmezse bugünle birlikte son bu kadar gün.</summary>
    private const int DefaultDays = 30;
    private const int MaxDays = 366;
    private const int TopProductCount = 10;
    /// <summary>Haber SMS'inden sonra bu kadar gün içinde verilen sipariş SMS'e sayılır (sohbetle sipariş eşleşmesinin süresi).</summary>
    private static readonly int OrderWindowDays = StorefrontAttributionCodes.WindowDays;

    /// <inheritdoc />
    public async Task<StorefrontProductAlertReportResponse> GetReportAsync(
        Guid userId, StorefrontProductAlertReportRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;
        var (start, end) = ResolveRange(request.StartDate, request.EndDate);
        var period = StorefrontPanelPeriod.Create(start, end);
        var range = new Range(period.From!.Value, period.To!.Value);
        var smsFrom = range.From.AddDays(-OrderWindowDays);

        var alerts = (await ReadAsync(stockAlertRepository, StorefrontProductAlertTypes.Stock, companyId, range, smsFrom, cancellationToken))
            .Concat(await ReadAsync(priceAlertRepository, StorefrontProductAlertTypes.Price, companyId, range, smsFrom, cancellationToken))
            .ToList();
        var requested = alerts.Where(a => range.Contains(a.CreatedDate)).ToList();
        var sent = alerts.Where(a => a.IsSent && range.Contains(a.SentDate!.Value)).ToList();
        var waiting = alerts.Where(a => a.IsWaiting).ToList();
        var orders = await ReadOrdersAfterSmsAsync(
            companyId, range, alerts.Where(a => a.IsSent && a.SentDate >= smsFrom && a.SentDate < range.To).ToList(), cancellationToken);

        var totals = new StorefrontProductAlertReportTotals(
            requested.Count,
            requested.Select(a => a.Contact).Distinct().Count(),
            sent.Count,
            sent.Count == 0 ? null : (long)Math.Round(sent.Average(a => (a.SentDate!.Value - a.CreatedDate).TotalSeconds)),
            orders.Count,
            orders.Sum(o => o.Amount),
            waiting.Count,
            waiting.Select(a => a.ProductKey).Distinct().Count());

        var types = new[] { StorefrontProductAlertTypes.Stock, StorefrontProductAlertTypes.Price }
            .Select(type => new StorefrontProductAlertReportType(
                type,
                requested.Count(a => a.Type == type),
                sent.Count(a => a.Type == type),
                orders.Count(o => o.Type == type),
                orders.Where(o => o.Type == type).Sum(o => o.Amount),
                waiting.Count(a => a.Type == type)))
            .ToList();

        var statuses = new StorefrontProductAlertReportStatuses(
            requested.Count(a => a.IsWaiting),
            requested.Count(a => a.StatusCode == Statuses.Sent),
            requested.Count(a => a.StatusCode == Statuses.Failed),
            requested.Count(a => a.StatusCode == Statuses.Expired));

        var requestsByDay = requested.CountBy(a => TurkeyDay(a.CreatedDate)).ToDictionary();
        var sentByDay = sent.CountBy(a => TurkeyDay(a.SentDate!.Value)).ToDictionary();
        var days = Enumerable.Range(0, (end - start).Days + 1)
            .Select(i => start.AddDays(i))
            .Select(day => new StorefrontProductAlertReportDay(day, requestsByDay.GetValueOrDefault(day), sentByDay.GetValueOrDefault(day)))
            .ToList();

        return new StorefrontProductAlertReportResponse(
            start, end, OrderWindowDays, totals, types, statuses, days, await ReadTopProductsAsync(companyId, requested, cancellationToken));
    }

    /// <summary>Raporun ilgilendiği istekler: dönemde bırakılan, SMS'i siparişin sayılabileceği süre içinde giden ve bugün bekleyen.</summary>
    private static async Task<List<AlertRow>> ReadAsync<TAlert>(
        IStorefrontRepository<TAlert> repository, string type, Guid companyId, Range range, DateTime smsFrom, CancellationToken cancellationToken)
        where TAlert : StorefrontProductAlert
        => await repository
            .GetWhere(a => a.CompanyId == companyId
                && ((a.CreatedDate >= range.From && a.CreatedDate < range.To)
                    || (a.SentDate != null && a.SentDate >= smsFrom && a.SentDate < range.To)
                    || a.StatusCode == Statuses.Waiting
                    || a.StatusCode == Statuses.Sending),
                tracking: false)
            .Select(a => new AlertRow(
                type, a.CompanyExtensionId, a.ExternalProductId, a.ProductName, a.Phone, a.Email, a.SessionId, a.StatusCode, a.CreatedDate, a.SentDate))
            .ToListAsync(cancellationToken);

    /// <summary>
    /// Haberi (SMS ya da e-posta) giden müşterinin, haberden sonraki <see cref="OrderWindowDays"/> günde verdiği ve günü dönemde olan
    /// siparişleri. Müşteri haberi istediği sohbetten, SMS'te ayrıca telefonundan tanınır: SMS'in gittiği numarayla yazdığı (ya da
    /// doğruladığı) sohbetlerin siparişleri. Sipariş, ondan önceki son haberin türüne yazılır.
    /// </summary>
    private async Task<List<OrderRow>> ReadOrdersAfterSmsAsync(
        Guid companyId, Range range, List<AlertRow> smsAlerts, CancellationToken cancellationToken)
    {
        if (smsAlerts.Count == 0)
            return [];

        var phones = smsAlerts.Where(a => a.Phone != null).Select(a => a.Phone!).Distinct().ToList();
        var sessionPhones = (await sessionRepository
                .GetWhere(s => s.CompanyId == companyId
                    && ((s.VisitorPhone != null && phones.Contains(s.VisitorPhone))
                        || (s.VerifiedPhone != null && phones.Contains(s.VerifiedPhone))),
                    tracking: false)
                .Select(s => new { s.Id, s.VisitorPhone, s.VerifiedPhone })
                .ToListAsync(cancellationToken))
            .SelectMany(s => new[] { (s.Id, Phone: s.VisitorPhone), (s.Id, Phone: s.VerifiedPhone) })
            .Where(s => s.Phone is not null && phones.Contains(s.Phone))
            .Concat(smsAlerts.Select(a => (Id: a.SessionId, Phone: (string?)a.Contact)))
            .Distinct()
            .ToLookup(s => s.Id, s => s.Phone!);
        var sessionIds = sessionPhones.Select(g => g.Key).ToList();

        var excluded = StorefrontAttributionCodes.ExcludedTicimaxStatuses.ToList();
        var siteOrders = await attributedRepository
            .GetWhere(a => a.CompanyId == companyId
                && a.CreatedDate >= range.From && a.CreatedDate < range.To
                && sessionIds.Contains(a.SessionId)
                && (a.ExternalStatusCode == null || !excluded.Contains(a.ExternalStatusCode.Value)),
                tracking: false)
            .Select(a => new { a.OrderNumber, a.SessionId, a.CreatedDate, Amount = a.Amount ?? 0 })
            .ToListAsync(cancellationToken);
        var chatOrders = await orderRepository
            .GetWhere(o => o.CompanyId == companyId
                && o.CreatedDate >= range.From && o.CreatedDate < range.To
                && sessionIds.Contains(o.SessionId)
                && (o.StatusCode == StorefrontCodes.OrderStatuses.Sent || o.StatusCode == StorefrontCodes.OrderStatuses.Sending),
                tracking: false)
            .Select(o => new { o.Id, o.SessionId, o.CreatedDate, Amount = o.GrandTotal })
            .ToListAsync(cancellationToken);

        var smsByPhone = smsAlerts.ToLookup(a => a.Contact);
        return siteOrders
            .DistinctBy(o => o.OrderNumber, StringComparer.OrdinalIgnoreCase)
            .Select(o => (o.SessionId, o.CreatedDate, o.Amount))
            .Concat(chatOrders.Select(o => (o.SessionId, o.CreatedDate, o.Amount)))
            .Select(o =>
            {
                var alert = sessionPhones[o.SessionId]
                    .SelectMany(phone => smsByPhone[phone])
                    .Where(a => a.SentDate <= o.CreatedDate && o.CreatedDate < a.SentDate!.Value.AddDays(OrderWindowDays))
                    .MaxBy(a => a.SentDate);
                return alert is null ? null : new OrderRow(alert.Type, o.Amount);
            })
            .OfType<OrderRow>()
            .ToList();
    }

    /// <summary>Dönemde en çok istenen ürünler; ad son istekteki addır, adres ve görsel dizinden okunur.</summary>
    private async Task<List<StorefrontProductAlertReportProduct>> ReadTopProductsAsync(
        Guid companyId, List<AlertRow> requested, CancellationToken cancellationToken)
    {
        var top = requested
            .GroupBy(a => a.ProductKey)
            .Select(g => new
            {
                g.Key,
                ProductName = g.MaxBy(a => a.CreatedDate)!.ProductName,
                Requests = g.Count(),
                People = g.Select(a => a.Contact).Distinct().Count(),
                Sent = g.Count(a => a.StatusCode == Statuses.Sent),
                Waiting = g.Count(a => a.IsWaiting),
                LastRequestDate = g.Max(a => a.CreatedDate),
            })
            .OrderByDescending(p => p.Requests)
            .ThenByDescending(p => p.People)
            .ThenByDescending(p => p.LastRequestDate)
            .Take(TopProductCount)
            .ToList();

        var catalog = await catalogReader.GetAsync(companyId, top.Select(p => p.Key.ExternalProductId), cancellationToken);
        return top
            .Select(p =>
            {
                var product = catalog.GetValueOrDefault((p.Key.CompanyExtensionId, p.Key.ExternalProductId));
                return new StorefrontProductAlertReportProduct(
                    p.Key.Type, p.ProductName, product?.ProductUrl, product?.ImageUrl, p.Requests, p.People, p.Sent, p.Waiting);
            })
            .ToList();
    }

    private static DateTime TurkeyDay(DateTime utc) => StorefrontWorkingHours.ToTurkeyTime(utc).Date;

    private static (DateTime Start, DateTime End) ResolveRange(DateTime? startDate, DateTime? endDate)
    {
        var end = (endDate ?? StorefrontPanelPeriod.Today(DateTime.UtcNow)).Date;
        var start = (startDate ?? end.AddDays(1 - DefaultDays)).Date;
        if (start > end || (end - start).Days + 1 > MaxDays)
            throw StorefrontErrors.ReportRangeInvalid(MaxDays);
        return (start, end);
    }

    /// <summary>Dönemin UTC aralığı: From dahil, To hariç.</summary>
    private readonly record struct Range(DateTime From, DateTime To)
    {
        public bool Contains(DateTime value) => value >= From && value < To;
    }

    private sealed record AlertRow(
        string Type,
        Guid CompanyExtensionId,
        string ExternalProductId,
        string ProductName,
        string? Phone,
        string? Email,
        Guid SessionId,
        byte StatusCode,
        DateTime CreatedDate,
        DateTime? SentDate)
    {
        /// <summary>SMS'i o an gönderilen istek de henüz haber almamış sayılır.</summary>
        public bool IsWaiting => StatusCode is Statuses.Waiting or Statuses.Sending;
        public bool IsSent => StatusCode == Statuses.Sent && SentDate is not null;
        /// <summary>İsteyen kişi: numarası ya da adresi.</summary>
        public string Contact => Phone ?? Email ?? string.Empty;
        public (string Type, Guid CompanyExtensionId, string ExternalProductId) ProductKey => (Type, CompanyExtensionId, ExternalProductId);
    }

    private sealed record OrderRow(string Type, decimal Amount);
}
