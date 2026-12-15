using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Domain.Constants;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Persistance.Context;

namespace SmartAlerts.Persistance.Concretes.Repositories;

/// <inheritdoc />
public class SmartAlertOrderRepository(SmartAlertsDbContext context) : ISmartAlertOrderRepository
{
    private const int MinutesPerDay = 24 * 60;

    /// <inheritdoc />
    public async Task SavePageAsync(Guid companyExtensionId, IReadOnlyList<SmartAlertOrder> orders, CancellationToken cancellationToken = default)
    {
        if (orders.Count == 0)
            return;

        // Okuma sürerken gelen sipariş sayfaları kaydırabilir; aynı sipariş sayfada iki kez gelirse sonuncusu geçer.
        var incoming = orders
            .GroupBy(o => o.SourceOrderKey, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);
        var keys = incoming.Keys.ToList();
        var existing = await context.Set<SmartAlertOrder>()
            .Include(o => o.Lines)
            .Where(o => o.CompanyExtensionId == companyExtensionId && keys.Contains(o.SourceOrderKey))
            .ToListAsync(cancellationToken);

        foreach (var current in existing)
        {
            if (!incoming.Remove(current.SourceOrderKey, out var order))
                continue;

            // Kara liste eşleşmesi de yenilenir: listeye sonradan eklenen müşterinin son siparişleri örtüşme payında tanınır.
            if (current.StatusCode != order.StatusCode || current.ShipByDate != order.ShipByDate || current.OrderDate != order.OrderDate
                || current.BlacklistCustomerId != order.BlacklistCustomerId)
            {
                current.StatusCode = order.StatusCode;
                current.ShipByDate = order.ShipByDate;
                current.OrderDate = order.OrderDate;
                current.BlacklistCustomerId = order.BlacklistCustomerId;
                current.UpdatedDate = DateTime.UtcNow;
            }

            UpdateLines(current, order);
        }

        context.AddRange(incoming.Values);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            // Yazılamayan sayfa bağlamda kalıp okuma durumunun yazılmasını bozmasın.
            context.ChangeTracker.Clear();
        }
    }

    /// <inheritdoc />
    public async Task MarkMissingAsShippedAsync(Guid companyExtensionId, IReadOnlySet<string> seenOrderKeys, CancellationToken cancellationToken = default)
    {
        var waiting = await context.Set<SmartAlertOrder>().AsNoTracking()
            .Where(o => o.CompanyExtensionId == companyExtensionId && o.StatusCode == SmartAlertCodes.OrderStatuses.Waiting)
            .Select(o => new { o.Id, o.SourceOrderKey })
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        foreach (var ids in waiting.Where(o => !seenOrderKeys.Contains(o.SourceOrderKey)).Select(o => o.Id).Chunk(SmartAlertBatch.Size))
        {
            await context.Set<SmartAlertOrder>()
                .Where(o => ids.Contains(o.Id))
                .ExecuteUpdateAsync(u => u
                    .SetProperty(o => o.StatusCode, SmartAlertCodes.OrderStatuses.Shipped)
                    .SetProperty(o => o.UpdatedDate, now), cancellationToken);
        }
    }

    /// <inheritdoc />
    public Task DeleteOlderThanAsync(Guid companyId, DateTime orderDate, CancellationToken cancellationToken = default)
        => context.Set<SmartAlertOrder>()
            .Where(o => o.CompanyId == companyId && o.OrderDate < orderDate)
            .ExecuteDeleteAsync(cancellationToken);

    /// <inheritdoc />
    public Task<Dictionary<Guid, int>> GetSoldQuantitiesAsync(Guid companyId, DateTime since, CancellationToken cancellationToken = default)
        => SoldLines(companyId, since)
            .Where(l => l.ProductId != null)
            .GroupBy(l => l.ProductId!.Value)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(l => l.Quantity - l.CancelledQuantity) })
            .ToDictionaryAsync(x => x.ProductId, x => x.Quantity, cancellationToken);

    /// <inheritdoc />
    public async Task<List<SmartAlertBarcodeSale>> GetBarcodeSalesAsync(
        Guid companyId, IReadOnlyCollection<string> barcodes, DateTime since, CancellationToken cancellationToken = default)
    {
        var rows = await SoldLines(companyId, since)
            .Where(l => l.Barcode != null && barcodes.Contains(l.Barcode))
            .GroupBy(l => new { l.Barcode, l.ProductId })
            .Select(g => new { g.Key.Barcode, g.Key.ProductId, Quantity = g.Sum(l => l.Quantity - l.CancelledQuantity) })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new SmartAlertBarcodeSale(r.Barcode!, r.ProductId, r.Quantity)).ToList();
    }

    /// <inheritdoc />
    public Task<List<SmartAlertWaitingOrder>> GetWaitingOrdersAsync(
        Guid companyExtensionId, DateTime shipByFrom, DateTime shipByTo, IReadOnlyCollection<Guid>? productIds = null,
        CancellationToken cancellationToken = default)
    {
        var orders = context.Set<SmartAlertOrder>().AsNoTracking()
            .Where(o => o.CompanyExtensionId == companyExtensionId
                        && o.StatusCode == SmartAlertCodes.OrderStatuses.Waiting
                        && o.ShipByDate >= shipByFrom && o.ShipByDate <= shipByTo);

        if (productIds is not null)
            orders = orders.Where(o => o.Lines.Any(l => l.ProductId != null && l.Quantity > l.CancelledQuantity && productIds.Contains(l.ProductId.Value)));

        return orders
            .OrderBy(o => o.ShipByDate)
            .Select(o => new SmartAlertWaitingOrder(o.OrderNumber, o.ShipByDate!.Value, o.CreatedDate))
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public Task<List<SmartAlertBlacklistOrder>> GetBlacklistOrdersAsync(Guid companyId, DateTime since, CancellationToken cancellationToken = default)
        => (from order in context.Set<SmartAlertOrder>().AsNoTracking()
            join customer in context.Set<SmartAlertBlacklistCustomer>().AsNoTracking() on order.BlacklistCustomerId equals (Guid?)customer.Id
            where order.CompanyId == companyId && order.OrderDate >= since
                  && order.StatusCode != SmartAlertCodes.OrderStatuses.Shipped
                  && order.StatusCode != SmartAlertCodes.OrderStatuses.Cancelled
            orderby order.OrderDate descending
            select new SmartAlertBlacklistOrder(order.Id, order.CompanyExtensionId, order.OrderNumber, order.OrderDate, customer.FullName, customer.Note))
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public Task<DateTime?> GetLastOrderDateAsync(Guid companyExtensionId, CancellationToken cancellationToken = default)
        => context.Set<SmartAlertOrder>().AsNoTracking()
            .Where(o => o.CompanyExtensionId == companyExtensionId)
            .MaxAsync(o => (DateTime?)o.OrderDate, cancellationToken);

    /// <inheritdoc />
    public Task<int> CountOrdersInDailyWindowAsync(
        Guid companyExtensionId, DateTime asOf, int windowMinutes, int days, CancellationToken cancellationToken = default)
    {
        // Siparişin asOf'a uzaklığının gün içindeki kısmı aralıktan kısaysa sipariş o günün aynı saatlerindedir. Bölünen
        // sipariş birden çok satırdır, numarasıyla bir kez sayılır.
        var from = asOf.AddDays(-days).AddMinutes(-windowMinutes);
        var to = asOf.AddMinutes(-windowMinutes);
        return context.Set<SmartAlertOrder>().AsNoTracking()
            .Where(o => o.CompanyExtensionId == companyExtensionId && o.OrderDate > from && o.OrderDate <= to
                        && EF.Functions.DateDiffMinute(o.OrderDate, asOf) % MinutesPerDay < windowMinutes)
            .Select(o => o.OrderNumber)
            .Distinct()
            .CountAsync(cancellationToken);
    }

    /// <inheritdoc />
    public Task<List<SmartAlertUnmatchedLine>> GetUnmatchedLinesAsync(Guid companyId, DateTime since, CancellationToken cancellationToken = default)
        => context.Set<SmartAlertOrderLine>().AsNoTracking()
            .Where(l => l.CompanyId == companyId && l.ProductId == null && l.Order.OrderDate >= since)
            .Select(l => new SmartAlertUnmatchedLine(l.Id, l.Order.CompanyExtensionId, l.ExternalProductId, l.Barcode, l.StockCode))
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task SetLineProductsAsync(IReadOnlyDictionary<Guid, Guid> productIdsByLineId, CancellationToken cancellationToken = default)
    {
        foreach (var group in productIdsByLineId.GroupBy(x => x.Value, x => x.Key))
        {
            var productId = group.Key;
            foreach (var lineIds in group.Chunk(SmartAlertBatch.Size))
            {
                await context.Set<SmartAlertOrderLine>()
                    .Where(l => lineIds.Contains(l.Id))
                    .ExecuteUpdateAsync(u => u.SetProperty(l => l.ProductId, productId), cancellationToken);
            }
        }
    }

    private IQueryable<SmartAlertOrderLine> SoldLines(Guid companyId, DateTime since)
        => context.Set<SmartAlertOrderLine>().AsNoTracking()
            .Where(l => l.CompanyId == companyId && l.Order.OrderDate >= since
                        && l.Order.StatusCode != SmartAlertCodes.OrderStatuses.Cancelled);

    /// <summary>Satırlar değiştiyse yenileriyle değiştirilir; aynı ürünün bulunmuş eşleşmesi korunur.</summary>
    private void UpdateLines(SmartAlertOrder current, SmartAlertOrder order)
    {
        if (LineSignatures(current).SequenceEqual(LineSignatures(order)))
            return;

        var productIds = current.Lines
            .Where(l => l.ProductId is not null)
            .GroupBy(ProductSignature)
            .ToDictionary(g => g.Key, g => g.First().ProductId);

        context.RemoveRange(current.Lines.ToList());
        foreach (var line in order.Lines.ToList())
        {
            line.OrderId = current.Id;
            line.Order = current;
            line.ProductId = productIds.GetValueOrDefault(ProductSignature(line));
            context.Add(line);
        }
    }

    private static (string?, string?, string?) ProductSignature(SmartAlertOrderLine line) => (line.ExternalProductId, line.Barcode, line.StockCode);

    private static IEnumerable<((string?, string?, string?) Product, int Quantity, int Cancelled)> LineSignatures(SmartAlertOrder order)
        => order.Lines.Select(l => (ProductSignature(l), l.Quantity, l.CancelledQuantity)).Order();
}
