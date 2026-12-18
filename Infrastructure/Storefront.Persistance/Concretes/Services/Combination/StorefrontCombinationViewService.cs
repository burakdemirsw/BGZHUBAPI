using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Checkout;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Combination;

/// <inheritdoc />
public class StorefrontCombinationViewService(
    IStorefrontProductService productService,
    IStorefrontCombinationService combinationService,
    IStorefrontProductPairService productPairService,
    StorefrontAssistantMessageWriter messageWriter,
    StorefrontOrderGatewayResolver gatewayResolver) : IStorefrontCombinationViewService
{
    /// <summary>Ürün sayfasındaki "Kombinini Gör"e basan ziyaretçinin sohbete yazılan isteği.</summary>
    private const string PageRequestText = "Bu ürünle neler kombinlenir?";
    private const string CombinationText = "Bu ürün için hazırladığımız kombin:";
    private const string PairsText = "Bu ürünle birlikte en çok tercih edilenler:";
    private const string AddToCartText = "Beğendiğinizi aşağıdan sepetinize ekleyebilirsiniz.";

    /// <inheritdoc />
    public bool IsEnabled(StorefrontWidget widget)
        => widget.IsCombinePageToolEnabled && (widget.IsProductPairingEnabled || widget.IsCombinationEnabled);

    /// <inheritdoc />
    public async Task<bool> CanOfferAsync(StorefrontWidget widget, string productId, CancellationToken cancellationToken = default)
        => widget.IsCombinePageToolEnabled && await productPairService.HasSuggestionsAsync(widget, productId, cancellationToken);

    /// <inheritdoc />
    public async Task<StorefrontActionResult> HandleAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled(widget))
            throw StorefrontErrors.CombinationUnavailable;
        if (string.IsNullOrWhiteSpace(request.ProductId))
            throw StorefrontErrors.ProductNotFound;
        if (request.IsProductPage && widget.IsCombineContactRequired)
            StorefrontPhoneRequestRules.EnsureContact(session);

        var product = await productService.GetProductAsync(widget, request.ProductId.Trim(), cancellationToken);
        if (product is not { IsActive: true })
            throw StorefrontErrors.ProductNotFound;

        var (isCombination, products) = await SuggestAsync(widget, session.Id, product.ExternalProductId, cancellationToken);

        // İstek ürünüyle birlikte yazılır: ziyaretçi Sohbetler'de adı, telefonu ve baktığı ürünle görünür.
        var visitorMessage = request.IsProductPage
            ? await messageWriter.AddVisitorAsync(session, PageRequestText,
                [StorefrontProductCards.CreatePageView(product.ExternalProductId, product.Name, product.ImageUrl, product.ProductUrl, widget.AllowedDomains)])
            : null;
        var canOrder = await gatewayResolver.FindForOrderingAsync(widget, cancellationToken) is not null;
        var text = isCombination ? CombinationText : PairsText;
        return new StorefrontActionResult(
            canOrder ? $"{text} {AddToCartText}" : text,
            new StorefrontCombinationCard(product.ExternalProductId, product.Name, isCombination, products),
            visitorMessage);
    }

    /// <inheritdoc />
    public async Task<StorefrontCombinationCard> FindPageAsync(
        StorefrontWidget widget, Guid? sessionId, string? productId, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled(widget))
            throw StorefrontErrors.CombinationUnavailable;
        if (string.IsNullOrWhiteSpace(productId))
            throw StorefrontErrors.ProductNotFound;

        var product = await productService.GetProductAsync(widget, productId.Trim(), cancellationToken);
        if (product is not { IsActive: true })
            throw StorefrontErrors.ProductNotFound;

        // Oturum yoksa sepet de yoktur.
        var (isCombination, products) = await SuggestAsync(widget, sessionId ?? Guid.Empty, product.ExternalProductId, cancellationToken);
        return new StorefrontCombinationCard(product.ExternalProductId, product.Name, isCombination, products);
    }

    /// <summary>
    /// Önce mağazanın kendi kombini; yoksa siparişlerde birlikte alınanlar. Sepettekiler önerilmez. İkisi de yoksa STOREFRONT_273.
    /// </summary>
    private async Task<(bool IsCombination, IReadOnlyList<StorefrontProductCard> Products)> SuggestAsync(
        StorefrontWidget widget, Guid sessionId, string productId, CancellationToken cancellationToken)
    {
        var products = await combinationService.SuggestAsync(widget, sessionId, productId, cancellationToken);
        var isCombination = products.Count > 0;
        if (!isCombination)
            products = await productPairService.SuggestAsync(widget, sessionId, productId, cancellationToken);
        if (products.Count == 0)
            throw StorefrontErrors.CombinationNotFound;
        return (isCombination, products);
    }
}
