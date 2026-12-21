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
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.ProductAlert;
using Rules = Storefront.Persistance.Concretes.Services.ProductAlert.StorefrontProductAlertRules;
using Statuses = Storefront.Domain.Constants.StorefrontCodes.ProductAlertStatuses;

namespace Storefront.Persistance.Concretes.Services.PriceAlert;

/// <inheritdoc />
public class StorefrontPriceAlertService(
    IStorefrontRepository<StorefrontPriceAlert> alertRepository,
    IStorefrontProductService productService) : IStorefrontPriceAlertService
{
    /// <inheritdoc />
    public bool IsEnabled(StorefrontWidget widget)
        => widget.IsPriceAlertEnabled && Rules.Channel(widget) is not null;

    /// <inheritdoc />
    public StorefrontPriceAlertCard? CreateCard(StorefrontWidget widget, StorefrontChatSession session, StorefrontCatalogProductModel product)
        => StorefrontPriceRules.Current(product) is { } price
            ? ToCard(widget, product, price, new StorefrontAlertContact(Rules.CardPhone(widget, session), null), isRegistered: false)
            : null;

    /// <inheritdoc />
    public async Task<StorefrontActionResult> RegisterAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled(widget))
            throw StorefrontErrors.StockAlertUnavailable;
        if (string.IsNullOrWhiteSpace(request.ProductId))
            throw StorefrontErrors.ProductNotFound;

        var contact = Rules.ResolveContact(widget, session, request.Phone, request.Email);
        var product = await productService.GetProductAsync(widget, request.ProductId, cancellationToken);
        if (product is not { IsActive: true })
            throw StorefrontErrors.ProductNotFound;
        if (StorefrontPriceRules.Current(product) is not { } price || StorefrontPriceRules.Lowest(product) is not { } lowest)
            throw StorefrontErrors.PriceAlertOutOfStock;

        await SaveAsync(widget, session, product, lowest, contact, cancellationToken);

        return new StorefrontActionResult(
            $"Kaydettim. Ürünün fiyatı düşerse size {Rules.ContactPhrase(contact)} haber vereceğiz.",
            ToCard(widget, product, price, contact, isRegistered: true));
    }

    private async Task SaveAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCatalogProductModel product, StorefrontProductPrice lowest,
        StorefrontAlertContact contact, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var waiting = await alertRepository
            .GetWhere(a => a.CompanyExtensionId == widget.CompanyExtensionId && a.Phone == contact.Phone && a.Email == contact.Email
                && a.StatusCode == Statuses.Waiting)
            .ToListAsync(cancellationToken);

        var existing = waiting.FirstOrDefault(a => a.ExternalProductId == product.ExternalProductId);
        if (existing is not null)
        {
            // Ziyaretçi bugünkü fiyatı görüp yeniden istedi: bundan sonra bugünkü fiyatın altı beklenir.
            existing.BasePrice = lowest.Amount;
            existing.CurrencyCode = lowest.CurrencyCode;
            existing.ExpireDate = now + Rules.WaitingPeriod;
            existing.UpdatedDate = now;
        }
        else
        {
            if (waiting.Count(a => a.ExpireDate > now) >= Rules.MaxWaitingPerPhone)
                throw StorefrontErrors.StockAlertLimitReached(Rules.MaxWaitingPerPhone);

            await alertRepository.AddAsync(new StorefrontPriceAlert
            {
                Id = Guid.NewGuid(),
                CompanyId = widget.CompanyId,
                CompanyExtensionId = widget.CompanyExtensionId,
                SessionId = session.Id,
                Phone = contact.Phone,
                Email = contact.Email,
                ExternalProductId = product.ExternalProductId,
                ProductName = Rules.Truncate(product.Name, Rules.MaxProductNameLength),
                BasePrice = lowest.Amount,
                CurrencyCode = lowest.CurrencyCode,
                StatusCode = Statuses.Waiting,
                ExpireDate = now + Rules.WaitingPeriod,
                CreatedDate = now,
                UpdatedDate = now,
            });
        }

        await alertRepository.SaveChangesAsync();
    }

    private static StorefrontPriceAlertCard ToCard(
        StorefrontWidget widget, StorefrontCatalogProductModel product, StorefrontProductPrice price, StorefrontAlertContact contact, bool isRegistered)
        => new(
            product.ExternalProductId,
            product.Name,
            StorefrontDomainRules.ResolveSiteUrl(product.ImageUrl, widget.AllowedDomains),
            StorefrontDomainRules.ResolveSiteUrl(product.ProductUrl, widget.AllowedDomains),
            price.Amount,
            price.CurrencyCode,
            Rules.MaskPhone(contact.Phone),
            isRegistered,
            Rules.CardChannel(widget),
            Rules.MaskEmail(contact.Email));
}
