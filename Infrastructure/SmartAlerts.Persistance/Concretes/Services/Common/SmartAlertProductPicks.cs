using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Domain.Exceptions;

namespace SmartAlerts.Persistance.Concretes.Services.Common;

/// <summary>Seçimdeki bir kalem: ürün bütün varyasyonlarıyla (<see cref="VariantId"/> null) ya da ürünün tek bir varyasyonu.</summary>
internal readonly record struct SmartAlertProductPick(Guid ProductId, Guid? VariantId);

/// <summary>Ürün grubunun ve otomasyonun ürün seçimi: istekten doğrulanır, yanıtta ürün / varyasyon bilgileriyle yazılır.</summary>
internal static class SmartAlertProductPicks
{
    /// <summary>
    /// İstekteki seçim: bütün varyasyonlarıyla seçilen ürünler ve tek tek seçilen varyasyonlar. Ürünü bütünüyle seçili olan
    /// varyasyon yok sayılır. Başka şirketin ya da artık olmayan ürün / varyasyon seçilmişse hata verir.
    /// </summary>
    public static async Task<List<SmartAlertProductPick>> ValidateAsync(
        ISmartAlertProductRepository repository, Guid companyId, IEnumerable<Guid>? productIds, IEnumerable<Guid>? variantIds,
        CancellationToken cancellationToken)
    {
        var products = (productIds ?? []).Distinct().ToList();
        var variants = (variantIds ?? []).Distinct().ToList();
        if (products.Count > 0 && (await repository.GetSummariesAsync(companyId, products, cancellationToken)).Count != products.Count)
            throw SmartAlertErrors.ProductNotFound;

        var variantRows = variants.Count == 0 ? [] : await repository.GetVariantSummariesAsync(companyId, variants, cancellationToken);
        if (variantRows.Count != variants.Count)
            throw SmartAlertErrors.ProductNotFound;

        var whole = products.ToHashSet();
        return products.Select(id => new SmartAlertProductPick(id, null))
            .Concat(variantRows.Where(v => !whole.Contains(v.ProductId)).Select(v => new SmartAlertProductPick(v.ProductId, v.Id)))
            .ToList();
    }

    /// <summary>Seçimin ekrandaki hâli: ürün adına, sonra varyasyonun sitedeki sırasına göre. Artık olmayan kayıt atlanır.</summary>
    public static async Task<List<SmartAlertProductResponse>> DescribeAsync(
        ISmartAlertProductRepository repository, Guid companyId, IReadOnlyCollection<SmartAlertProductPick> picks,
        IReadOnlyDictionary<Guid, string> siteNames, CancellationToken cancellationToken)
    {
        if (picks.Count == 0)
            return [];

        var products = (await repository.GetSummariesAsync(companyId, picks.Select(p => p.ProductId).Distinct().ToList(), cancellationToken))
            .ToDictionary(p => p.Id);
        var variantIds = picks.Select(p => p.VariantId).OfType<Guid>().Distinct().ToList();
        var variants = variantIds.Count == 0
            ? new Dictionary<Guid, SmartAlertProductVariantSummary>()
            : (await repository.GetVariantSummariesAsync(companyId, variantIds, cancellationToken)).ToDictionary(v => v.Id);

        return picks
            .Where(p => products.ContainsKey(p.ProductId) && (p.VariantId is not { } id || variants.ContainsKey(id)))
            .Select(p =>
            {
                var product = products[p.ProductId];
                var variant = p.VariantId is { } id ? variants[id] : null;
                return (Product: product, Variant: variant, Response: Map(product, variant, siteNames.GetValueOrDefault(product.CompanyExtensionId)));
            })
            .OrderBy(x => x.Product.Name)
            .ThenBy(x => x.Product.Id)
            .ThenBy(x => x.Variant?.SortOrder ?? -1)
            .Select(x => x.Response)
            .ToList();
    }

    /// <summary>Ürün ya da varyasyonu: varyasyonda stok kodu, stok ve satış durumu varyasyonundur.</summary>
    public static SmartAlertProductResponse Map(SmartAlertProductSummary product, SmartAlertProductVariantSummary? variant, string? sourceName)
        => variant is null
            ? new(product.Id, product.Name, product.StockCode, sourceName, product.StockQuantity, product.IsActive, product.IsRemoved)
            : new(product.Id, product.Name, variant.StockCode ?? product.StockCode, sourceName, variant.StockQuantity,
                product.IsActive && variant.IsActive, product.IsRemoved || variant.IsRemoved, variant.Id, variant.Label);
}
