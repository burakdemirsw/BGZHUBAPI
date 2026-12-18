using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Checkout;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.Geography;

namespace Storefront.Persistance.Concretes.Services.Delivery;

/// <inheritdoc />
public class StorefrontDeliveryEstimateService(
    IStorefrontProductService productService,
    IStorefrontRepository<StorefrontCatalogProduct> catalogRepository,
    StorefrontAssistantMessageWriter messageWriter,
    StorefrontOrderGatewayResolver gatewayResolver) : IStorefrontDeliveryEstimateService
{
    /// <summary>Ürün sayfasındaki "Ne Zaman Gelir?"e basan ziyaretçinin sohbete yazılan isteği.</summary>
    private const string PageRequestText = "Bu ürün ne zaman elime ulaşır?";
    private const string FormText = "Ürünün gönderileceği ili seçin; bugün sipariş verirseniz ne zaman elinizde olacağını söyleyeyim.";
    private const string AddToCartText = "Beğendiyseniz aşağıdaki karttan sepetinize ekleyebilirsiniz.";

    /// <inheritdoc />
    public bool IsEnabled(StorefrontWidget widget) => StorefrontDeliveryEstimateRules.IsUsable(widget);

    /// <inheritdoc />
    public bool ShowsPageButton(StorefrontWidget widget) => StorefrontDeliveryEstimateRules.ShowsPageButton(widget);

    /// <inheritdoc />
    public StorefrontDeliveryEstimate? Estimate(StorefrontWidget widget, string city)
    {
        if (!IsEnabled(widget))
            throw StorefrontErrors.DeliveryEstimateUnavailable;
        if (StorefrontProvinces.Find(city)?.Name is not { } name)
            return null;

        var today = DateOnly.FromDateTime(StorefrontWorkingHours.ToTurkeyTime(DateTime.UtcNow));
        var (earliest, latest) = StorefrontDeliveryEstimateRules.Estimate(StorefrontDeliveryEstimateRules.GetSettings(widget), name, today);
        return new StorefrontDeliveryEstimate(name, earliest, latest,
            StorefrontDeliveryCalendar.RangeText(earliest, latest), StorefrontDeliveryCalendar.OccasionNote(today, latest));
    }

    /// <inheritdoc />
    public StorefrontDeliveryFormCard CreateForm(StorefrontWidget widget, StorefrontCatalogProductModel product)
        => new(product.ExternalProductId, product.Name, StorefrontDomainRules.ResolveSiteUrl(product.ImageUrl, widget.AllowedDomains));

    /// <inheritdoc />
    public async Task<StorefrontDeliveryFormCard?> FindPageFormAsync(StorefrontWidget widget, string? productId, CancellationToken cancellationToken = default)
        => ShowsPageButton(widget) && await FindPageProductAsync(widget, productId, cancellationToken) is { } product
            ? new StorefrontDeliveryFormCard(product.Id, product.Name, StorefrontDomainRules.ResolveSiteUrl(product.ImageUrl, widget.AllowedDomains))
            : null;

    /// <inheritdoc />
    public async Task<StorefrontDeliveryEstimateCard> EstimatePageAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? productId, string city, CancellationToken cancellationToken = default)
    {
        if (!ShowsPageButton(widget))
            throw StorefrontErrors.DeliveryEstimateUnavailable;
        if (StorefrontDeliveryEstimateRules.IsContactRequired(widget))
            StorefrontPhoneRequestRules.EnsureContact(session);

        var product = await FindPageProductAsync(widget, productId, cancellationToken) ?? throw StorefrontErrors.ProductNotFound;
        var estimate = Estimate(widget, city) ?? throw StorefrontErrors.DeliveryCityInvalid;
        // Pencerede sepete eklenmez: müşteri ürünü sayfanın kendi düğmesiyle ekler.
        return ToCard(product.Id, product.Name, estimate, null);
    }

    /// <summary>Ürün sayfasının stoktaki ürünü (düğme yalnız stoktaki üründe çıkar); yalnız ürün dizinine bakılır.</summary>
    private async Task<PageProduct?> FindPageProductAsync(StorefrontWidget widget, string? productId, CancellationToken cancellationToken)
    {
        var id = productId?.Trim();
        if (string.IsNullOrEmpty(id))
            return null;

        return await catalogRepository
            .GetWhere(p => p.CompanyExtensionId == widget.CompanyExtensionId && p.ExternalProductId == id && p.IsActive && p.TotalStock > 0,
                tracking: false)
            .Select(p => new PageProduct(id, p.Name, p.ImageUrl))
            .FirstOrDefaultAsync(cancellationToken);
    }

    private sealed record PageProduct(string Id, string Name, string? ImageUrl);

    /// <inheritdoc />
    public async Task<StorefrontActionResult> HandleAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled(widget))
            throw StorefrontErrors.DeliveryEstimateUnavailable;
        if (string.IsNullOrWhiteSpace(request.ProductId))
            throw StorefrontErrors.ProductNotFound;
        if (request.IsProductPage && StorefrontDeliveryEstimateRules.IsContactRequired(widget))
            StorefrontPhoneRequestRules.EnsureContact(session);

        var product = await productService.GetProductAsync(widget, request.ProductId.Trim(), cancellationToken);
        if (product is not { IsActive: true })
            throw StorefrontErrors.ProductNotFound;

        if (request.IsProductPage)
        {
            // Formu doldurmadan giden ziyaretçi de adı, telefonu ve ürünüyle Sohbetler'de görünür.
            var pageRequest = await messageWriter.AddVisitorAsync(session, PageRequestText,
                [StorefrontProductCards.CreatePageView(product.ExternalProductId, product.Name, product.ImageUrl, product.ProductUrl, widget.AllowedDomains)]);
            return new StorefrontActionResult(FormText, CreateForm(widget, product), pageRequest);
        }

        if (string.IsNullOrWhiteSpace(request.City))
            return new StorefrontActionResult(FormText, CreateForm(widget, product));

        var estimate = Estimate(widget, request.City) ?? throw StorefrontErrors.DeliveryCityInvalid;
        var productCard = StorefrontProductCards.Create(product, widget.AllowedDomains);
        var canAdd = productCard is { IsInStock: true } && await gatewayResolver.FindForOrderingAsync(widget, cancellationToken) is not null;

        // Seçilen il ziyaretçinin ağzından yazılır: asistan sonraki soruda ili bilir, temsilci görür.
        var choice = await messageWriter.AddVisitorAsync(session, $"Teslimat ilim: {estimate.City}.", []);
        string?[] sentences = [$"{estimate.City} için tahmini teslim: {estimate.RangeText}.", estimate.OccasionNote, canAdd ? AddToCartText : null];
        return new StorefrontActionResult(
            string.Join(' ', sentences.Where(s => s is not null)),
            ToCard(product.ExternalProductId, product.Name, estimate, productCard),
            choice);
    }

    /// <summary>Tahmini teslim kartı; ürünün "Sepete ekle" seçenekleriyle (asistanın aracı da kullanır).</summary>
    internal static StorefrontDeliveryEstimateCard ToCard(string productId, string productName, StorefrontDeliveryEstimate estimate, StorefrontProductCard? product)
        => new(productId, productName, estimate.City, estimate.EarliestDate, estimate.LatestDate, estimate.RangeText, estimate.OccasionNote, product);
}
