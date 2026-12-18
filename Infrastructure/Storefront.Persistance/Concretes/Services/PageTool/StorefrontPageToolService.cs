using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.PageTool;

/// <inheritdoc />
public sealed class StorefrontPageToolService(
    IStorefrontRepository<StorefrontCatalogProduct> productRepository,
    IStorefrontSizeAdviceService sizeAdviceService,
    IStorefrontStockAlertService stockAlertService,
    IStorefrontTryOnService tryOnService,
    IStorefrontDeliveryEstimateService deliveryEstimateService,
    IStorefrontCombinationViewService combinationViewService) : IStorefrontPageToolService
{
    /// <inheritdoc />
    public async Task<bool> HasAnyAsync(StorefrontWidget widget, CancellationToken cancellationToken = default)
        => sizeAdviceService.ShowsPageButton(widget) || ShowsStockAlert(widget) || deliveryEstimateService.ShowsPageButton(widget)
           || combinationViewService.IsEnabled(widget)
           || (widget.IsTryOnPageButtonEnabled && await tryOnService.IsEnabledAsync(widget, cancellationToken));

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> FindToolsAsync(StorefrontWidget widget, string? productId, CancellationToken cancellationToken = default)
    {
        var id = productId?.Trim();
        if (string.IsNullOrEmpty(id))
            return [];

        var product = await productRepository
            .GetWhere(p => p.CompanyExtensionId == widget.CompanyExtensionId && p.ExternalProductId == id && p.IsActive, tracking: false)
            .Select(p => new { p.Name, p.Category, p.SearchText, p.TotalStock })
            .FirstOrDefaultAsync(cancellationToken);
        if (product is null)
            return [];

        // Her araç sayfada kendi düğmesidir; düğmesi kapatılan araç (Bedenimi Bul, Gelince Haber Ver, Ne Zaman Gelir?, Üzerimde Gör)
        // sohbette kalır.
        var tools = new List<string>();
        if (sizeAdviceService.ShowsPageButton(widget) && sizeAdviceService.CanAdvise(product.Name, product.Category, product.SearchText))
            tools.Add(StorefrontCodes.PageTools.Size);
        if (ShowsStockAlert(widget))
            tools.Add(StorefrontCodes.PageTools.StockAlert);
        // Teslim tarihi ve kombin, hemen alınabilecek ürünü sepete götürmek içindir. Teslim tarihi düğmesiz de sohbette sorulur.
        if (product.TotalStock > 0 && deliveryEstimateService.ShowsPageButton(widget))
            tools.Add(StorefrontCodes.PageTools.Delivery);
        if (product.TotalStock > 0 && await combinationViewService.CanOfferAsync(widget, id, cancellationToken))
            tools.Add(StorefrontCodes.PageTools.Combine);
        // Günlük görsel sınırı satın alınamayan üründe harcanmaz.
        if (product.TotalStock > 0 && widget.IsTryOnPageButtonEnabled
            && await tryOnService.CanOfferAsync(widget, product.Name, product.Category, cancellationToken))
            tools.Add(StorefrontCodes.PageTools.TryOn);
        return tools;
    }

    private bool ShowsStockAlert(StorefrontWidget widget)
        => widget.IsStockAlertPageButtonEnabled && stockAlertService.IsEnabled(widget);
}
