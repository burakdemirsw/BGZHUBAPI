using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Persistance.Concretes.Services.Common;
using SmartAlerts.Persistance.Concretes.Services.Triggers;

namespace SmartAlerts.Persistance.Concretes.Services.Evaluation;

/// <summary>
/// Zamanlanmış iş olmadan süre dolumu: haber olaylarının (ör. sipariş iptal edildi) uyarısı ömrü dolunca, bitiş tarihi geçen
/// otomasyonun uyarıları otomasyonla birlikte sona erer; eski siparişler ve sona ermiş eski uyarılar silinir. Liste açılırken ve
/// bildirim işlenirken çağrılır.
/// </summary>
public sealed class SmartAlertExpiry(
    ISmartAlertRepository<SmartAlert> alertRepository,
    ISmartAlertRepository<SmartAlertAutomation> automationRepository,
    ISmartAlertOrderRepository orderRepository)
{
    /// <summary>Siparişler en uzun ömürlü sipariş uyarısından uzun saklanır (iptal ve kargo durumu buna göre anlaşılır).</summary>
    private static readonly TimeSpan OrderRetention = TimeSpan.FromDays(30);

    private static readonly TimeSpan ResolvedAlertRetention = TimeSpan.FromDays(180);

    /// <summary>Eski kayıtların silinme aralığı (şirket başına).</summary>
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(1);

    private static readonly ConcurrentDictionary<Guid, DateTime> LastCleanup = new();

    /// <summary>Aynı ömürlü olaylar tek sorguda kapatılır.</summary>
    private static readonly IReadOnlyList<(TimeSpan Lifetime, List<string> Codes)> Lifetimes = SmartAlertTriggerCatalog.All
        .Select(t => t.Definition)
        .Where(d => d.Lifetime is not null)
        .GroupBy(d => d.Lifetime!.Value)
        .Select(g => (g.Key, g.Select(d => d.Code).ToList()))
        .ToList();

    /// <summary>Ömrü dolan uyarıları ve bitiş tarihi geçen otomasyonların süren uyarılarını sona erdirir.</summary>
    internal async Task ResolveExpiredAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        foreach (var (lifetime, codes) in Lifetimes)
        {
            var before = now - lifetime;
            await alertRepository.GetWhere(a => a.CompanyId == companyId && a.ResolvedDate == null && codes.Contains(a.RuleCode) && a.UpdatedDate < before)
                .ExecuteUpdateAsync(u => u
                    .SetProperty(a => a.ResolvedDate, (DateTime?)now)
                    .SetProperty(a => a.UpdatedDate, now), cancellationToken);
        }

        var today = SmartAlertTime.Today();
        var endedIds = automationRepository.GetWhere(a => a.CompanyId == companyId && a.EndDate < today, tracking: false).Select(a => (Guid?)a.Id);
        await alertRepository.GetWhere(a => a.CompanyId == companyId && a.ResolvedDate == null && endedIds.Contains(a.AutomationId))
            .ExecuteUpdateAsync(u => u
                .SetProperty(a => a.ResolvedDate, (DateTime?)now)
                .SetProperty(a => a.UpdatedDate, now), cancellationToken);
    }

    /// <summary>Eski siparişleri ve sona ermiş eski uyarıları siler; şirket başına saatte en çok bir kez çalışır.</summary>
    internal async Task CleanupAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        if (LastCleanup.TryGetValue(companyId, out var last) && last > now - CleanupInterval)
            return;

        LastCleanup[companyId] = now;
        await orderRepository.DeleteOlderThanAsync(companyId, now - OrderRetention, cancellationToken);
        var resolvedBefore = now - ResolvedAlertRetention;
        await alertRepository.GetWhere(a => a.CompanyId == companyId && a.ResolvedDate < resolvedBefore).ExecuteDeleteAsync(cancellationToken);
    }
}
