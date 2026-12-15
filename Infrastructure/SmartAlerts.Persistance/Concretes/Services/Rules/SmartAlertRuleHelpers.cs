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

    public static string Order(Guid orderId) => $"order:{orderId:N}";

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
    /// <summary>
    /// Stoğu izlenecek ürünler ve son <paramref name="days"/> günde satılan adetleri: şirketin "en az satış" sınırını geçenler ve
    /// elle ekledikleri (satılmadıysa 0). Yalnız eklenenler seçildiyse sınıra bakılmaz.
    /// </summary>
    public static async Task<Dictionary<Guid, int>> GetWatchedProductsAsync(
        ISmartAlertOrderRepository orderRepository, SmartAlertRuleContext context, int days, CancellationToken cancellationToken)
    {
        var sold = await orderRepository.GetSoldQuantitiesAsync(context.CompanyId, context.Now.AddDays(-days), cancellationToken);
        var minSales = context.Value(SmartAlertRuleCatalog.Keys.MinSales);
        var watched = context.Products.OnlySelected ? [] : sold.Where(s => s.Value >= minSales).ToDictionary();
        foreach (var productId in context.Products.SelectedIds)
            watched[productId] = sold.GetValueOrDefault(productId);

        return watched;
    }

    /// <summary>Bir kanalın geçmiş siparişleri hâlâ okunuyor: satış adetleri eksik, çok satanlar henüz bilinmiyor.</summary>
    public static bool IsIncomplete(SmartAlertRuleContext context) => context.Sources.Any(s => s.IsCatchingUp);

    /// <summary>
    /// En eski siparişi bilinen kanala göre kaç günlük satış biliniyor. Siparişleri güncel olmayan (ilk okuması süren, okunamayan)
    /// kanalın aradaki günleri eksiktir, sayılmaz.
    /// </summary>
    public static double CoveredDays(SmartAlertRuleContext context)
        => context.Sources.Where(s => s.AreOrdersFresh).Min(s => s.OrdersCoveredFrom) is { } coveredFrom ? (context.Now - coveredFrom).TotalDays : 0;
}
