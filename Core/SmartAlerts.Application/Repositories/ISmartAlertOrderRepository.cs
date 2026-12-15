using System;
using System.Threading;
using System.Threading.Tasks;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Domain.Entities;

namespace SmartAlerts.Application.Repositories;

/// <summary>Sitenin bildirdiği siparişlerin son durumu (dbo.SmartAlertOrders, dbo.SmartAlertOrderLines).</summary>
public interface ISmartAlertOrderRepository
{
    /// <summary>
    /// Siparişi yazar: yeni sipariş eklenir, var olanın durumu ve satırları güncellenir. Gelen siparişte
    /// <see cref="SmartAlertOrder.CancelledDate"/> doluysa sipariş iptal edilmiştir; iptal sürüyorsa ilk fark edilen an korunur.
    /// Siparişin önceki durumunu döner; sipariş ilk kez geldiyse null.
    /// </summary>
    Task<SmartAlertOrderState?> SaveAsync(SmartAlertOrder order, CancellationToken cancellationToken = default);

    Task DeleteOlderThanAsync(Guid companyId, DateTime orderDate, CancellationToken cancellationToken = default);
}
