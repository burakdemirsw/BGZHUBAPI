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
/// Bir ürünün iadesi arttı: Sipariş Takip &amp; İade'deki iade taleplerinin adedi, ürünün aynı sürede satılan adedine göre çok.
/// Bedenleri ayrı barkod taşıyan ürün, sitedeki ürünle eşleştiyse tek konu sayılır.
/// </summary>
public sealed class ReturnRateRule(
    ISmartAlertReferenceRepository referenceRepository,
    ISmartAlertOrderRepository orderRepository,
    ISmartAlertProductRepository productRepository) : ISmartAlertRule
{
    private const string BarcodeTopic = "barcode";

    /// <summary>Bu kadar günün satışı bilinmeden oran hesaplanmaz; az satış iadeyi olduğundan yüksek gösterir.</summary>
    private const int MinCoveredDays = 7;

    public string Code => SmartAlertCodes.Rules.ReturnRate;

    public async Task<SmartAlertRuleResult> EvaluateAsync(SmartAlertRuleContext context, CancellationToken cancellationToken = default)
    {
        // İade edilen ürünün hangi kanaldan satıldığı bilinmez; oran bütün kanalların siparişi biliniyorsa hesaplanır.
        if (context.Sources.Count == 0 || context.Sources.Any(s => s.OrdersCoveredFrom is null || !s.AreOrdersFresh))
            return SmartAlertRuleResult.Undecided;

        var coveredFrom = context.Sources.Max(s => s.OrdersCoveredFrom!.Value);
        var requested = context.Now.AddDays(-context.Value(SmartAlertRuleCatalog.Keys.Days));
        var since = requested > coveredFrom ? requested : coveredFrom;
        var days = (int)Math.Round((context.Now - since).TotalDays);
        if (days < MinCoveredDays)
            return SmartAlertRuleResult.Undecided;

        var returns = await referenceRepository.GetReturnLinesAsync(context.CompanyId, since, cancellationToken);
        var findings = returns.Count == 0 ? [] : await FindAsync(context, returns, since, days, cancellationToken);
        return new SmartAlertRuleResult(findings, (_, _) => true);
    }

    public SmartAlertNotificationText Describe(IReadOnlyList<SmartAlertFinding> findings)
        => SmartAlertNotificationTexts.Build(findings, "Bir ürünün iadesi arttı", "ürünün iadesi arttı");

    private async Task<List<SmartAlertFinding>> FindAsync(
        SmartAlertRuleContext context, List<SmartAlertReturnLine> returns, DateTime since, int days, CancellationToken cancellationToken)
    {
        var barcodes = returns.Select(r => r.Barcode).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var sales = await orderRepository.GetBarcodeSalesAsync(context.CompanyId, barcodes, since, cancellationToken);
        var productByBarcode = sales
            .Where(s => s.ProductId is not null)
            .GroupBy(s => s.Barcode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().ProductId!.Value, StringComparer.OrdinalIgnoreCase);
        var soldByBarcode = sales
            .GroupBy(s => s.Barcode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(s => s.Quantity), StringComparer.OrdinalIgnoreCase);

        // Ürünün satışı, iade edilmeyen bedenleriyle birlikte sayılır.
        var soldByProduct = await orderRepository.GetSoldQuantitiesAsync(context.CompanyId, since, cancellationToken);
        var products = await productRepository.GetByIdsAsync(productByBarcode.Values.Distinct().ToList(), cancellationToken);

        var minReturns = context.Value(SmartAlertRuleCatalog.Keys.MinReturns);
        var minPercent = context.Value(SmartAlertRuleCatalog.Keys.Percent);
        return returns
            .GroupBy(r => productByBarcode.TryGetValue(r.Barcode, out var productId) && products.ContainsKey(productId)
                ? SmartAlertSubjects.Product(productId)
                : $"{BarcodeTopic}:{r.Barcode.ToUpperInvariant()}")
            .Select(g =>
            {
                var first = g.First();
                var product = productByBarcode.TryGetValue(first.Barcode, out var productId) ? products.GetValueOrDefault(productId) : null;
                var sold = product is null ? soldByBarcode.GetValueOrDefault(first.Barcode) : soldByProduct.GetValueOrDefault(product.Id);
                return (Subject: g.Key, Product: product, Lines: g.ToList(), Returned: g.Sum(r => r.Quantity), Sold: sold);
            })
            .Where(x => context.Products.Covers(x.Product?.Id) && x.Returned >= minReturns && x.Sold > 0 && x.Returned * 100 >= minPercent * x.Sold)
            .OrderByDescending(x => x.Returned)
            .Select(x => new SmartAlertFinding(
                x.Subject,
                x.Product?.Name ?? x.Lines.Select(l => l.ProductName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))?.Trim() ?? x.Lines[0].Barcode,
                $"Son {days} günde {SmartAlertText.Count(x.Sold)} adet satıldı, {SmartAlertText.Count(x.Returned)} adet iade edildi "
                    + $"(%{SmartAlertText.Count((int)Math.Floor(x.Returned * 100d / x.Sold))})." + ReasonText(x.Lines),
                LinkUrl: x.Product?.ProductUrl))
            .ToList();
    }

    private static string ReasonText(List<SmartAlertReturnLine> lines)
    {
        var reason = lines
            .Where(l => !string.IsNullOrWhiteSpace(l.ReasonName))
            .GroupBy(l => l.ReasonName!.Trim(), StringComparer.Create(SmartAlertText.TurkishCulture, ignoreCase: true))
            .MaxBy(g => g.Sum(l => l.Quantity));
        return reason is null ? string.Empty : $" En sık neden: {reason.Key}.";
    }
}
