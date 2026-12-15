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
    /// <inheritdoc />
    public async Task<SmartAlertOrderState?> SaveAsync(SmartAlertOrder order, CancellationToken cancellationToken = default)
    {
        var current = await context.Set<SmartAlertOrder>()
            .Include(o => o.Lines)
            .FirstOrDefaultAsync(o => o.CompanyExtensionId == order.CompanyExtensionId && o.SourceOrderKey == order.SourceOrderKey, cancellationToken);

        try
        {
            if (current is null)
            {
                context.Add(order);
                await context.SaveChangesAsync(cancellationToken);
                return null;
            }

            var before = new SmartAlertOrderState(current.StatusCode, current.CancelledDate);
            var cancelledDate = CancelledDateOf(current, order);
            if (current.StatusCode != order.StatusCode || current.OrderDate != order.OrderDate || current.CancelledDate != cancelledDate
                || current.OrderNumber != order.OrderNumber)
            {
                current.StatusCode = order.StatusCode;
                current.CancelledDate = cancelledDate;
                current.OrderDate = order.OrderDate;
                current.OrderNumber = order.OrderNumber;
                current.UpdatedDate = DateTime.UtcNow;
            }

            UpdateLines(current, order);
            await context.SaveChangesAsync(cancellationToken);

            // Çağıran kayıtlı siparişin kimliğiyle çalışır (uyarının konusu).
            order.Id = current.Id;
            order.CancelledDate = current.CancelledDate;
            return before;
        }
        finally
        {
            // Yazılamayan sipariş bağlamda kalıp sonraki kayıtları bozmasın.
            context.ChangeTracker.Clear();
        }
    }

    /// <inheritdoc />
    public Task DeleteOlderThanAsync(Guid companyId, DateTime orderDate, CancellationToken cancellationToken = default)
        => context.Set<SmartAlertOrder>()
            .Where(o => o.CompanyId == companyId && o.OrderDate < orderDate)
            .ExecuteDeleteAsync(cancellationToken);

    /// <summary>
    /// Var olan siparişin iptal anı: iptal sürüyorsa ilk fark edilen an korunur, satıştaki sipariş iptal edilince okuma anı yazılır.
    /// Satışa sayılmayan durumdan (tamamlanmamış sepet, silinen sipariş) iptale dönen sipariş "iptal edildi" sayılmaz; iptal geri
    /// alınınca boşalır.
    /// </summary>
    private static DateTime? CancelledDateOf(SmartAlertOrder current, SmartAlertOrder order)
    {
        if (order.StatusCode != SmartAlertCodes.OrderStatuses.Cancelled)
            return null;

        return current.StatusCode == SmartAlertCodes.OrderStatuses.Cancelled ? current.CancelledDate : order.CancelledDate;
    }

    /// <summary>Satırlar değiştiyse yenileriyle değiştirilir; satırın ürün eşleşmesi gelen satırdan alınır.</summary>
    private void UpdateLines(SmartAlertOrder current, SmartAlertOrder order)
    {
        if (LineSignatures(current).SequenceEqual(LineSignatures(order)))
            return;

        context.RemoveRange(current.Lines.ToList());
        foreach (var line in order.Lines.ToList())
        {
            line.OrderId = current.Id;
            line.Order = current;
            context.Add(line);
        }
    }

    private static IEnumerable<(string?, string?, string?, Guid?, int, int)> LineSignatures(SmartAlertOrder order)
        => order.Lines.Select(l => (l.ExternalProductId, l.Barcode, l.StockCode, l.ProductId, l.Quantity, l.CancelledQuantity)).Order();
}
