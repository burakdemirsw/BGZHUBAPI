using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.Repositories;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.ProductAlert;

/// <summary>Haber beklenen ürünün dizindeki güncel bilgisi; adresler mağazanın alan adıyla tamamlanmıştır.</summary>
public sealed record StorefrontProductAlertCatalogInfo(
    string? ProductUrl, string? ImageUrl, decimal TotalStock, decimal? MinPrice, string? CurrencyCode, bool IsActive);

/// <summary>Haber Bekleyenler'in listesi ve raporu için ürünlerin dizindeki bilgisi (adres, görsel, stok, fiyat).</summary>
public class StorefrontProductAlertCatalogReader(
    IStorefrontRepository<StorefrontCatalogProduct> productRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository)
{
    /// <summary>Anahtar (eklenti, sitedeki ürün numarası); dizinde olmayan ürün sözlükte yer almaz.</summary>
    public async Task<Dictionary<(Guid, string), StorefrontProductAlertCatalogInfo>> GetAsync(
        Guid companyId, IEnumerable<string> productIds, CancellationToken cancellationToken)
    {
        var ids = productIds.Distinct().ToList();
        if (ids.Count == 0)
            return [];

        var products = await productRepository
            .GetWhere(p => p.CompanyId == companyId && ids.Contains(p.ExternalProductId), tracking: false)
            .Select(p => new { p.CompanyExtensionId, p.ExternalProductId, p.ProductUrl, p.ImageUrl, p.TotalStock, p.MinPrice, p.CurrencyCode, p.IsActive })
            .ToListAsync(cancellationToken);
        var domains = (await widgetRepository
                .GetWhere(w => w.CompanyId == companyId, tracking: false)
                .Select(w => new { w.CompanyExtensionId, w.AllowedDomains })
                .ToListAsync(cancellationToken))
            .ToLookup(w => w.CompanyExtensionId, w => w.AllowedDomains);

        return products
            .GroupBy(p => (p.CompanyExtensionId, p.ExternalProductId))
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var product = g.First();
                    var allowedDomains = domains[product.CompanyExtensionId].FirstOrDefault();
                    return new StorefrontProductAlertCatalogInfo(
                        StorefrontDomainRules.ResolveSiteUrl(product.ProductUrl, allowedDomains),
                        StorefrontDomainRules.ResolveSiteUrl(product.ImageUrl, allowedDomains),
                        product.TotalStock,
                        product.MinPrice,
                        product.CurrencyCode,
                        product.IsActive);
                });
    }
}
