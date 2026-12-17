using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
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
    public async Task<StorefrontActionResult> HandleAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled(widget))
            throw StorefrontErrors.DeliveryEstimateUnavailable;
        if (string.IsNullOrWhiteSpace(request.ProductId))
            throw StorefrontErrors.ProductNotFound;
        if (request.IsProductPage)
            StorefrontPhoneRequestRules.EnsureContact(session);

        var product = await productService.GetProductAsync(widget, request.ProductId.Trim(), cancellationToken);
        if (product is not { IsActive: true })
            throw StorefrontErrors.ProductNotFound;

        if (request.IsProductPage)
        {
            // Formu doldurmadan giden ziyaretçi de adı, telefonu ve ürünüyle Sohbetler'de görünür.
            var pageRequest = await messageWriter.AddVisitorAsync(session, PageRequestText,
                [StorefrontProductCards.CreatePageView(product.ExternalProductId, product.Name, product.ImageUrl, product.ProductUrl, widget.AllowedDomains)]);
            return new StorefrontActionResult(FormText, ToForm(widget, product), pageRequest);
        }

        if (string.IsNullOrWhiteSpace(request.City))
            return new StorefrontActionResult(FormText, ToForm(widget, product));

        var city = StorefrontProvinces.Find(request.City)?.Name ?? throw StorefrontErrors.DeliveryCityInvalid;
        var today = DateOnly.FromDateTime(StorefrontWorkingHours.ToTurkeyTime(DateTime.UtcNow));
        var (earliest, latest) = StorefrontDeliveryEstimateRules.Estimate(StorefrontDeliveryEstimateRules.GetSettings(widget), city, today);
        var range = StorefrontDeliveryCalendar.RangeText(earliest, latest);
        var note = StorefrontDeliveryCalendar.OccasionNote(today, latest);
        var productCard = StorefrontProductCards.Create(product, widget.AllowedDomains);
        var canAdd = productCard is { IsInStock: true } && await gatewayResolver.FindForOrderingAsync(widget, cancellationToken) is not null;

        // Seçilen il ziyaretçinin ağzından yazılır: asistan sonraki soruda ili bilir, temsilci görür.
        var choice = await messageWriter.AddVisitorAsync(session, $"Teslimat ilim: {city}.", []);
        string?[] sentences = [$"{city} için tahmini teslim: {range}.", note, canAdd ? AddToCartText : null];
        return new StorefrontActionResult(
            string.Join(' ', sentences.Where(s => s is not null)),
            new StorefrontDeliveryEstimateCard(product.ExternalProductId, product.Name, city, earliest, latest, range, note, productCard),
            choice);
    }

    private static StorefrontDeliveryFormCard ToForm(StorefrontWidget widget, StorefrontCatalogProductModel product)
        => new(product.ExternalProductId, product.Name, StorefrontDomainRules.ResolveSiteUrl(product.ImageUrl, widget.AllowedDomains));
}
