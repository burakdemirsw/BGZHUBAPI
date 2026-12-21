using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.ProductAlert;
using Rules = Storefront.Persistance.Concretes.Services.ProductAlert.StorefrontProductAlertRules;

namespace Storefront.Persistance.Concretes.Services.StockAlert;

/// <inheritdoc />
public class StorefrontStockAlertService(
    IStorefrontRepository<StorefrontStockAlert> alertRepository,
    IStorefrontProductService productService,
    StorefrontAssistantMessageWriter messageWriter) : IStorefrontStockAlertService
{
    private const int MaxCardVariants = 30;
    private const int MaxVariantLabelLength = 200;
    /// <summary>Ürün sayfasındaki "Gelince Haber Ver"e basan ziyaretçinin sohbete yazılan isteği.</summary>
    private const string PageRequestText = "Bu ürün gelince haber almak istiyorum.";

    /// <inheritdoc />
    public bool IsEnabled(StorefrontWidget widget)
        => widget.IsStockAlertEnabled && Rules.Channel(widget) is not null;

    /// <inheritdoc />
    public StorefrontStockAlertCard? CreateCard(StorefrontWidget widget, StorefrontChatSession session, StorefrontCatalogProductModel product)
        => CreateCard(widget, product, Rules.CardPhone(widget, session));

    private static StorefrontStockAlertCard? CreateCard(StorefrontWidget widget, StorefrontCatalogProductModel product, string? phone)
    {
        var variants = product.ActiveVariants
            .Where(v => !v.IsAvailable)
            .Take(MaxCardVariants)
            .Select(v => new StorefrontStockAlertCardVariant(v.ExternalVariantId, v.Label))
            .ToList();
        return variants.Count == 0
            ? null
            : ToCard(widget, product, variants, new StorefrontAlertContact(phone, null), isRegistered: false);
    }

    /// <summary>Ürün sayfasında "Gelince Haber Ver" düğmesi var: özellik ve düğmesi açık.</summary>
    private bool ShowsPageButton(StorefrontWidget widget) => widget.IsStockAlertPageButtonEnabled && IsEnabled(widget);

    /// <inheritdoc />
    public async Task<StorefrontActionResult> RegisterAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled(widget))
            throw StorefrontErrors.StockAlertUnavailable;
        if (string.IsNullOrWhiteSpace(request.ProductId))
            throw StorefrontErrors.ProductNotFound;
        if (request.IsProductPage)
            return await StartFromPageAsync(widget, session, request.ProductId, cancellationToken);

        var card = await RegisterVariantAsync(widget, session, request.ProductId, request.VariantId, request.Phone, request.Email, cancellationToken);
        var by = card.MaskedEmail is null ? "SMS ile" : "e-postayla";
        return new StorefrontActionResult(
            $"Kaydettim. Ürün yeniden satışa girince size {by} haber vereceğiz. Beklerken stoktaki benzer ürünleri görmek isterseniz buradan yazabilirsiniz.",
            card);
    }

    /// <inheritdoc />
    public async Task<StorefrontStockAlertCard?> FindPageFormAsync(
        StorefrontWidget widget, StorefrontChatSession? session, string? productId, CancellationToken cancellationToken = default)
    {
        var id = productId?.Trim();
        if (!ShowsPageButton(widget) || string.IsNullOrEmpty(id))
            return null;

        var product = await productService.GetProductAsync(widget, id, cancellationToken);
        return product is { IsActive: true }
            ? CreateCard(widget, product, Rules.CardPhone(widget, session))
            : null;
    }

    /// <inheritdoc />
    public async Task<StorefrontStockAlertCard> RegisterPageAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? productId, string? variantId, string? phone, string? email,
        CancellationToken cancellationToken = default)
    {
        if (!ShowsPageButton(widget))
            throw StorefrontErrors.StockAlertUnavailable;
        if (widget.IsStockAlertContactRequired)
            StorefrontPhoneRequestRules.EnsureContact(session);
        if (string.IsNullOrWhiteSpace(productId))
            throw StorefrontErrors.ProductNotFound;

        return await RegisterVariantAsync(widget, session, productId.Trim(), variantId, phone, email, cancellationToken);
    }

    /// <summary>
    /// Seçilen tükenen seçeneği kaydeder ve onay kartını döner. Haber e-postayla gidecekse yazılan adrese, SMS ile gidecekse oturumdaki
    /// numaraya, oturumda yoksa yazılan numaraya gider (StorefrontProductAlertRules.ResolveContact).
    /// </summary>
    private async Task<StorefrontStockAlertCard> RegisterVariantAsync(
        StorefrontWidget widget, StorefrontChatSession session, string productId, string? variantId, string? requestPhone, string? requestEmail,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(variantId))
            throw StorefrontErrors.VariantRequired;

        var contact = Rules.ResolveContact(widget, session, requestPhone, requestEmail);
        var product = await productService.GetProductAsync(widget, productId, cancellationToken);
        if (product is not { IsActive: true })
            throw StorefrontErrors.ProductNotFound;

        var id = variantId.Trim();
        var variant = product.ActiveVariants.FirstOrDefault(v => v.ExternalVariantId == id)
            ?? throw StorefrontErrors.VariantRequired;
        if (variant.IsAvailable)
            throw StorefrontErrors.StockAlertAlreadyInStock;

        await SaveAsync(widget, session, product, variant, contact, cancellationToken);

        var label = string.IsNullOrWhiteSpace(variant.Label) ? null : variant.Label;
        return ToCard(widget, product, [new StorefrontStockAlertCardVariant(id, label ?? string.Empty)], contact, isRegistered: true);
    }

    /// <summary>
    /// "Gelince Haber Ver": ziyaretçinin isteği, baktığı ürünle birlikte sohbete yazılır ve tükenen seçeneklerin kartı gösterilir.
    /// Seçmeden giden ziyaretçi de adı, telefonu ve ürünüyle Sohbetler'de görünür. Mağaza ad ve telefon istemiyorsa
    /// (IsStockAlertContactRequired kapalı) kart doğrudan gelir, haberin gideceği telefonu ya da e-postayı kart sorar.
    /// </summary>
    private async Task<StorefrontActionResult> StartFromPageAsync(
        StorefrontWidget widget, StorefrontChatSession session, string productId, CancellationToken cancellationToken)
    {
        if (widget.IsStockAlertContactRequired)
            StorefrontPhoneRequestRules.EnsureContact(session);

        var product = await productService.GetProductAsync(widget, productId, cancellationToken);
        if (product is not { IsActive: true })
            throw StorefrontErrors.ProductNotFound;
        var card = CreateCard(widget, session, product) ?? throw StorefrontErrors.StockAlertAlreadyInStock;

        var request = await messageWriter.AddVisitorAsync(session, PageRequestText,
            [StorefrontProductCards.CreatePageView(product.ExternalProductId, product.Name, product.ImageUrl, product.ProductUrl, widget.AllowedDomains)]);
        var by = Rules.ChannelPhrase(widget);
        var text = card.Variants.Count == 1
            ? $"Aşağıdaki düğmeye basın; ürün yeniden satışa girince size {by} haber verelim."
            : $"Beklediğiniz seçeneği seçin; yeniden satışa girince size {by} haber verelim.";
        return new StorefrontActionResult(text, card, request);
    }

    private async Task SaveAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCatalogProductModel product, StorefrontCatalogVariantModel variant,
        StorefrontAlertContact contact, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var waiting = await alertRepository
            .GetWhere(a => a.CompanyExtensionId == widget.CompanyExtensionId && a.Phone == contact.Phone && a.Email == contact.Email
                && a.StatusCode == StorefrontCodes.ProductAlertStatuses.Waiting)
            .ToListAsync(cancellationToken);

        var existing = waiting.FirstOrDefault(a => a.ExternalProductId == product.ExternalProductId && a.ExternalVariantId == variant.ExternalVariantId);
        if (existing is not null)
        {
            existing.ExpireDate = now + Rules.WaitingPeriod;
            existing.UpdatedDate = now;
        }
        else
        {
            if (waiting.Count(a => a.ExpireDate > now) >= Rules.MaxWaitingPerPhone)
                throw StorefrontErrors.StockAlertLimitReached(Rules.MaxWaitingPerPhone);

            await alertRepository.AddAsync(new StorefrontStockAlert
            {
                Id = Guid.NewGuid(),
                CompanyId = widget.CompanyId,
                CompanyExtensionId = widget.CompanyExtensionId,
                SessionId = session.Id,
                Phone = contact.Phone,
                Email = contact.Email,
                ExternalProductId = product.ExternalProductId,
                ExternalVariantId = variant.ExternalVariantId,
                ProductName = Rules.Truncate(product.Name, Rules.MaxProductNameLength),
                VariantLabel = string.IsNullOrWhiteSpace(variant.Label) ? null : Rules.Truncate(variant.Label, MaxVariantLabelLength),
                StatusCode = StorefrontCodes.ProductAlertStatuses.Waiting,
                // Ürün şimdi siteden okundu: haber ancak ürün bundan sonra güncellenince doğar.
                CheckedDate = now,
                ExpireDate = now + Rules.WaitingPeriod,
                CreatedDate = now,
                UpdatedDate = now,
            });
        }

        await alertRepository.SaveChangesAsync();
    }

    /// <summary>Kayıttan önce contact yalnız oturumdaki numarayı taşır; kayıttan sonra haberin gideceği yerdir.</summary>
    private static StorefrontStockAlertCard ToCard(
        StorefrontWidget widget, StorefrontCatalogProductModel product, IReadOnlyList<StorefrontStockAlertCardVariant> variants,
        StorefrontAlertContact contact, bool isRegistered)
        => new(
            product.ExternalProductId,
            product.Name,
            StorefrontDomainRules.ResolveSiteUrl(product.ImageUrl, widget.AllowedDomains),
            StorefrontDomainRules.ResolveSiteUrl(product.ProductUrl, widget.AllowedDomains),
            variants,
            Rules.MaskPhone(contact.Phone),
            isRegistered,
            Rules.CardChannel(widget),
            Rules.MaskEmail(contact.Email));
}
