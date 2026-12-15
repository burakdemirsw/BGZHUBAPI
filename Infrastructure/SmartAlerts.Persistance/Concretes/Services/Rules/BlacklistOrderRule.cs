using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Application.Services;
using SmartAlerts.Domain.Constants;
using SmartAlerts.Persistance.Concretes.Services.Common;

namespace SmartAlerts.Persistance.Concretes.Services.Rules;

/// <summary>
/// Kara listedeki müşteriden sipariş: sipariş başına bir uyarı. Müşteri sipariş okunurken tanınır (SmartAlertOrderReader).
/// Sipariş kargoya verilince, iptal edilince, müşteri listeden çıkarılınca ya da sipariş <see cref="WatchPeriod"/>'dan eskiyince
/// uyarı sona erer.
/// </summary>
public sealed class BlacklistOrderRule(ISmartAlertOrderRepository orderRepository) : ISmartAlertRule
{
    /// <summary>
    /// Sipariş en çok bu kadar izlenir: kargo durumunu bildirmeyen kanalda uyarı sonsuza dek sürmesin, kanal ilk kez okunurken de
    /// eski siparişler için uyarı açılmasın.
    /// </summary>
    private static readonly TimeSpan WatchPeriod = TimeSpan.FromDays(7);

    public string Code => SmartAlertCodes.Rules.BlacklistOrder;

    public async Task<SmartAlertRuleResult> EvaluateAsync(SmartAlertRuleContext context, CancellationToken cancellationToken = default)
    {
        var sources = context.Sources.ToDictionary(s => s.CompanyExtensionId);
        var orders = await orderRepository.GetBlacklistOrdersAsync(context.CompanyId, context.Now - WatchPeriod, cancellationToken);
        var findings = orders
            .Where(o => sources.ContainsKey(o.CompanyExtensionId))
            .Select(o => ToFinding(o, sources[o.CompanyExtensionId]))
            .ToList();

        // Siparişleri okunamayan kanalın uyarısı sona ermez: siparişin kargoya verildiği bilinmiyor.
        var freshIds = context.Sources.Where(s => s.AreOrdersFresh).Select(s => s.CompanyExtensionId).ToHashSet();
        return new SmartAlertRuleResult(findings, SmartAlertSubjects.CanResolveIn(freshIds));
    }

    public SmartAlertNotificationText Describe(IReadOnlyList<SmartAlertFinding> findings)
        => SmartAlertNotificationTexts.Build(findings, "Kara listedeki müşteriden sipariş", "sipariş kara listedeki müşterilerden geldi");

    private static SmartAlertFinding ToFinding(SmartAlertBlacklistOrder order, SmartAlertSourceState source)
    {
        var detail = $"Sipariş no: {order.OrderNumber} · {source.Name} · {SmartAlertText.DateTime(order.OrderDate)}.";
        if (!string.IsNullOrWhiteSpace(order.Note))
            detail += $" Not: {order.Note.Trim()}";

        return new SmartAlertFinding(SmartAlertSubjects.Order(order.OrderId), order.CustomerName, detail, order.CompanyExtensionId);
    }
}
