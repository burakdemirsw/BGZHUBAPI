using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Application.Services;
using SmartAlerts.Domain.Constants;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Persistance.Concretes.Services.Common;

namespace SmartAlerts.Persistance.Concretes.Services.Rules;

/// <summary>Fiyat hatası olabilir: ürünün sitedeki fiyatı birkaç gün içinde sınırdaki orandan çok düştü.</summary>
public sealed class PriceDropRule(ISmartAlertProductRepository productRepository) : ISmartAlertRule
{
    /// <summary>Bu kadar gündür düşük duran fiyat artık hata değil kampanyadır; uyarı kendiliğinden kapanır.</summary>
    private static readonly TimeSpan AlertLifetime = TimeSpan.FromDays(7);

    public string Code => SmartAlertCodes.Rules.PriceDrop;

    public async Task<SmartAlertRuleResult> EvaluateAsync(SmartAlertRuleContext context, CancellationToken cancellationToken = default)
    {
        var freshSites = SmartAlertSubjects.FreshSites(context);
        if (freshSites.Count == 0)
            return SmartAlertRuleResult.Undecided;

        var limit = context.Value(SmartAlertRuleCatalog.Keys.Percent);
        var products = await productRepository.GetCheapenedAsync(context.CompanyId, context.Now - AlertLifetime, cancellationToken);
        var findings = products
            .Where(p => freshSites.Contains(p.CompanyExtensionId) && context.Products.Covers(p.Id))
            .Select(p => (Product: p, Percent: DropPercent(p)))
            .Where(x => x.Percent >= limit)
            .OrderByDescending(x => x.Percent)
            .Select(x => new SmartAlertFinding(
                SmartAlertSubjects.Product(x.Product.Id),
                x.Product.Name,
                $"Fiyat {SmartAlertText.Money(x.Product.ReferencePrice!.Value, x.Product.CurrencyCode)} iken "
                    + $"{SmartAlertText.Money(x.Product.Price!.Value, x.Product.CurrencyCode)} oldu (%{SmartAlertText.Count((int)Math.Floor(x.Percent))} düşüş).",
                x.Product.CompanyExtensionId,
                x.Product.ProductUrl))
            .ToList();

        return new SmartAlertRuleResult(findings, SmartAlertSubjects.CanResolveIn(freshSites));
    }

    public SmartAlertNotificationText Describe(IReadOnlyList<SmartAlertFinding> findings)
        => SmartAlertNotificationTexts.Build(findings, "Fiyat hatası olabilir", "ürünün fiyatı birden düştü");

    private static decimal DropPercent(SmartAlertProduct product)
        => product is { Price: { } price, ReferencePrice: > 0 and { } reference } ? (reference - price) / reference * 100 : 0;
}
