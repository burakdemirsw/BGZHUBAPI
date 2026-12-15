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

/// <summary>Çok satan ürün tükendi: son günlerde çok satılan ya da şirketin elle eklediği ürünün sitedeki stoğu sıfır.</summary>
public sealed class BestSellerOutRule(
    ISmartAlertOrderRepository orderRepository,
    ISmartAlertProductRepository productRepository) : ISmartAlertRule
{
    public string Code => SmartAlertCodes.Rules.BestSellerOut;

    public async Task<SmartAlertRuleResult> EvaluateAsync(SmartAlertRuleContext context, CancellationToken cancellationToken = default)
    {
        var freshSites = SmartAlertSubjects.FreshSites(context);
        if (freshSites.Count == 0 || SmartAlertSales.IsIncomplete(context))
            return SmartAlertRuleResult.Undecided;

        var days = context.Value(SmartAlertRuleCatalog.Keys.Days);
        var sold = await SmartAlertSales.GetWatchedProductsAsync(orderRepository, context, days, cancellationToken);
        var products = await productRepository.GetByIdsAsync(sold.Keys.ToList(), cancellationToken);

        var findings = products.Values
            .Where(p => freshSites.Contains(p.CompanyExtensionId) && p is { StockQuantity: <= 0, SellsWithoutStock: false })
            .OrderByDescending(p => sold[p.Id])
            .Select(p => new SmartAlertFinding(
                SmartAlertSubjects.Product(p.Id),
                p.Name,
                (sold[p.Id] > 0 ? $"Stok bitti. Son {days} günde {SmartAlertText.Count(sold[p.Id])} adet satıldı." : $"Stok bitti. Son {days} günde satışı yok.")
                    + (p.IsActive ? string.Empty : " Ürün sitede satışa kapalı."),
                p.CompanyExtensionId,
                p.ProductUrl))
            .ToList();

        return new SmartAlertRuleResult(findings, SmartAlertSubjects.CanResolveIn(freshSites));
    }

    public SmartAlertNotificationText Describe(IReadOnlyList<SmartAlertFinding> findings)
        => SmartAlertNotificationTexts.Build(findings, "Çok satan ürün tükendi", "çok satan ürün tükendi");
}

/// <summary>
/// Çok satan ürün bitmek üzere: stok, günlük ortalama satışla sınırdaki günden az yetiyor. Elle eklenen ürün satılmadıysa
/// hızı hesaplanamaz, uyarı gelmez.
/// </summary>
public sealed class BestSellerLowRule(
    ISmartAlertOrderRepository orderRepository,
    ISmartAlertProductRepository productRepository) : ISmartAlertRule
{
    /// <summary>Satış hızı en az bu kadar günün siparişi bilinmeden hesaplanmaz.</summary>
    private const double MinCoveredDays = 3;

    /// <summary>
    /// Açık uyarı, stok sınırın bu katına çıkmadan kapanmaz; satış hızı sınırda oynarken aynı ürün için uyarı açılıp kapanmasın.
    /// </summary>
    private const double ResolveMargin = 1.5;

    public string Code => SmartAlertCodes.Rules.BestSellerLow;

    public async Task<SmartAlertRuleResult> EvaluateAsync(SmartAlertRuleContext context, CancellationToken cancellationToken = default)
    {
        var freshSites = SmartAlertSubjects.FreshSites(context);
        var days = context.Value(SmartAlertRuleCatalog.Keys.Days);
        var coveredDays = Math.Min(days, SmartAlertSales.CoveredDays(context));
        if (freshSites.Count == 0 || coveredDays < MinCoveredDays || SmartAlertSales.IsIncomplete(context))
            return SmartAlertRuleResult.Undecided;

        var sold = (await SmartAlertSales.GetWatchedProductsAsync(orderRepository, context, days, cancellationToken))
            .Where(s => s.Value > 0)
            .ToDictionary();
        var products = await productRepository.GetByIdsAsync(sold.Keys.ToList(), cancellationToken);
        var daysLeftLimit = context.Value(SmartAlertRuleCatalog.Keys.DaysLeft);
        var rows = products.Values
            .Where(p => freshSites.Contains(p.CompanyExtensionId) && p is { IsActive: true, StockQuantity: > 0, SellsWithoutStock: false })
            .Select(p =>
            {
                var dailySales = sold[p.Id] / coveredDays;
                return (Product: p, DailySales: dailySales, DaysLeft: p.StockQuantity / dailySales);
            })
            .ToList();

        var findings = rows
            .Where(r => r.DaysLeft <= daysLeftLimit)
            .OrderBy(r => r.DaysLeft)
            .Select(r => new SmartAlertFinding(
                SmartAlertSubjects.Product(r.Product.Id),
                r.Product.Name,
                $"Stokta {SmartAlertText.Count(r.Product.StockQuantity)} adet kaldı, günde ortalama {SmartAlertText.Decimal(r.DailySales)} adet satılıyor. "
                    + (r.DaysLeft < 1 ? "Bugün bitebilir." : $"Yaklaşık {SmartAlertText.Count((int)Math.Floor(r.DaysLeft))} gün yeter."),
                r.Product.CompanyExtensionId,
                r.Product.ProductUrl))
            .ToList();

        var borderline = rows
            .Where(r => r.DaysLeft <= daysLeftLimit * ResolveMargin)
            .Select(r => SmartAlertSubjects.Product(r.Product.Id))
            .ToHashSet();
        var canResolve = SmartAlertSubjects.CanResolveIn(freshSites);
        return new SmartAlertRuleResult(findings, (subject, sourceId) => canResolve(subject, sourceId) && !borderline.Contains(subject));
    }

    public SmartAlertNotificationText Describe(IReadOnlyList<SmartAlertFinding> findings)
        => SmartAlertNotificationTexts.Build(findings, "Çok satan ürün bitmek üzere", "çok satan ürün bitmek üzere");
}
