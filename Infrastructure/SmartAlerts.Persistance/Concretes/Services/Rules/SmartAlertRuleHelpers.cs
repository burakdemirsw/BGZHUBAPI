using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;

namespace SmartAlerts.Persistance.Concretes.Services.Rules;

/// <summary>Uyarı konularının anahtarları ve kanala göre "düzeldi" kararı.</summary>
internal static class SmartAlertSubjects
{
    public static string Product(Guid productId) => $"product:{productId:N}";

    public static string Channel(string topic, Guid companyExtensionId) => $"{topic}:{companyExtensionId:N}";

    /// <summary>Stok ve fiyatı yakın zamanda okunan siteler.</summary>
    public static HashSet<Guid> FreshSites(SmartAlertRuleContext context)
        => context.Sources.Where(s => s is { HasProducts: true, AreProductsFresh: true }).Select(s => s.CompanyExtensionId).ToHashSet();

    /// <summary>Yalnız verilen kanalların uyarısına "düzeldi" denir.</summary>
    public static Func<string, Guid?, bool> CanResolveIn(IReadOnlySet<Guid> sourceIds)
        => (_, sourceId) => sourceId is { } id && sourceIds.Contains(id);
}

/// <summary>Kuralların ortak satış hesapları.</summary>
internal static class SmartAlertSales
{
    /// <summary>Son <paramref name="days"/> günde şirketin "en az satış" sınırını geçen ürünler ve satılan adetleri.</summary>
    public static async Task<Dictionary<Guid, int>> GetBestSellersAsync(
        ISmartAlertOrderRepository orderRepository, SmartAlertRuleContext context, int days, CancellationToken cancellationToken)
    {
        var minSales = context.Value(SmartAlertRuleCatalog.Keys.MinSales);
        var sold = await orderRepository.GetSoldQuantitiesAsync(context.CompanyId, context.Now.AddDays(-days), cancellationToken);
        return sold.Where(s => s.Value >= minSales).ToDictionary();
    }

    /// <summary>En eski siparişi bilinen kanala göre kaç günlük satış biliniyor.</summary>
    public static double CoveredDays(SmartAlertRuleContext context)
        => context.Sources.Min(s => s.OrdersCoveredFrom) is { } coveredFrom ? (context.Now - coveredFrom).TotalDays : 0;
}
