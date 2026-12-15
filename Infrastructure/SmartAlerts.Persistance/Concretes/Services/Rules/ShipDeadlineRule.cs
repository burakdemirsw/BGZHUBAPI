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
/// Kargoya verme süresi doluyor: kanal başına tek uyarı. Uyarı sürerken süresi yaklaşan yeni siparişler eklenirse yeniden
/// bildirilir, ama en erken sınırın yarısı kadar saat sonra. Yalnız seçilen ürünler izleniyorsa o ürünlerden birini içeren
/// siparişlere bakılır.
/// </summary>
public sealed class ShipDeadlineRule(ISmartAlertOrderRepository orderRepository) : ISmartAlertRule
{
    private const string Topic = "ship";

    /// <summary>Süresi bu kadardan uzun zaman önce geçmiş sipariş yazılmaz; çoğu kanalda takılı kalmış kayıttır.</summary>
    private static readonly TimeSpan OverdueLimit = TimeSpan.FromDays(2);

    /// <summary>Metne yazılan en fazla sipariş numarası.</summary>
    private const int MaxOrderNumbers = 3;

    public string Code => SmartAlertCodes.Rules.ShipDeadline;

    public async Task<SmartAlertRuleResult> EvaluateAsync(SmartAlertRuleContext context, CancellationToken cancellationToken = default)
    {
        var hours = context.Value(SmartAlertRuleCatalog.Keys.Hours);
        var sources = context.Sources.Where(s => s is { HasShipDeadline: true, AreOrdersFresh: true }).ToList();
        var productIds = context.Products.OnlySelected ? context.Products.SelectedIds.ToList() : null;
        var findings = new List<SmartAlertFinding>();
        foreach (var source in sources)
        {
            var orders = await orderRepository.GetWaitingOrdersAsync(
                source.CompanyExtensionId, context.Now - OverdueLimit, context.Now.AddHours(hours), productIds, cancellationToken);
            if (orders.Count > 0)
                findings.Add(ToFinding(source, orders, hours, context.Now));
        }

        return new SmartAlertRuleResult(findings, SmartAlertSubjects.CanResolveIn(sources.Select(s => s.CompanyExtensionId).ToHashSet()));
    }

    public SmartAlertNotificationText Describe(IReadOnlyList<SmartAlertFinding> findings)
        => SmartAlertNotificationTexts.Build(findings, "Kargoya verme süresi doluyor", "kanalda kargoya verme süresi doluyor");

    private static SmartAlertFinding ToFinding(SmartAlertSourceState source, List<SmartAlertWaitingOrder> orders, int hours, DateTime now)
    {
        var overdue = orders.Count(o => o.ShipByDate < now);
        var upcoming = orders.Where(o => o.ShipByDate >= now).ToList();
        var parts = new List<string>();
        if (upcoming.Count > 0)
            parts.Add($"{SmartAlertText.Count(upcoming.Count)} siparişin süresi {hours} saat içinde doluyor, ilki {SmartAlertText.DateTime(upcoming[0].ShipByDate)}.");
        if (overdue > 0)
            parts.Add($"{SmartAlertText.Count(overdue)} siparişin süresi geçti.");

        var numbers = string.Join(", ", orders.Take(MaxOrderNumbers).Select(o => o.OrderNumber));
        parts.Add(orders.Count > MaxOrderNumbers ? $"Sipariş no: {numbers}…" : $"Sipariş no: {numbers}.");

        // Siparişin uyarıya girdiği an: süresi sınıra girdiğinde ya da bize sonradan ulaştığında.
        var latestEntry = orders.Max(o => Max(o.ShipByDate.AddHours(-hours), o.FirstSeenDate));
        return new SmartAlertFinding(
            SmartAlertSubjects.Channel(Topic, source.CompanyExtensionId),
            source.Name,
            string.Join(" ", parts),
            source.CompanyExtensionId,
            Renotify: new SmartAlertRenotify(latestEntry, TimeSpan.FromHours(hours / 2d)));
    }

    private static DateTime Max(DateTime left, DateTime right) => left > right ? left : right;
}
