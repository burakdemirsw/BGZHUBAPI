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
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Chat;

/// <inheritdoc />
public class StorefrontCartService(
    IStorefrontRepository<StorefrontCart> cartRepository,
    IStorefrontRepository<StorefrontCartLine> lineRepository,
    IStorefrontProductService productService) : IStorefrontCartService
{
    public const int MaxQuantity = 99;
    private const string DefaultCurrency = "TRY";

    /// <inheritdoc />
    public async Task<StorefrontCartAddedCard> AddAsync(
        StorefrontWidget widget, StorefrontChatSession session, string productId, string? variantId, int quantity, CancellationToken cancellationToken = default)
    {
        if (quantity is < 1 or > MaxQuantity)
            throw StorefrontErrors.QuantityInvalid;

        var product = await productService.GetProductAsync(widget, productId, cancellationToken);
        if (product is null || !product.IsActive)
            throw StorefrontErrors.ProductNotFound;

        var variant = ResolveVariant(product, variantId);
        if (!variant.IsAvailable)
            throw StorefrontErrors.VariantOutOfStock;

        var cart = await GetOpenCartAsync(session.Id, cancellationToken);
        var line = cart?.Lines.FirstOrDefault(l => l.ExternalVariantId == variant.ExternalVariantId);
        var currentQuantity = line?.Quantity ?? 0;
        var limit = Math.Min(variant.SellableQuantity, MaxQuantity);
        if (currentQuantity + quantity > limit)
            throw StorefrontErrors.QuantityExceedsStock(Math.Max(limit - currentQuantity, 0));

        // Sepet ancak ürün eklenebiliyorsa açılır; aynı istekte birden çok ürün eklenirken boş sepet birikmez.
        cart ??= await AddCartAsync(session, variant.CurrencyCode);
        var now = DateTime.UtcNow;
        if (line is null)
        {
            line = new StorefrontCartLine
            {
                Id = Guid.NewGuid(),
                CartId = cart.Id,
                ExternalProductId = product.ExternalProductId,
                ExternalVariantId = variant.ExternalVariantId,
                CreatedDate = now,
            };
            cart.Lines.Add(line);
            await lineRepository.AddAsync(line);
        }

        ApplyProduct(line, product, variant, widget.AllowedDomains);
        line.Quantity = currentQuantity + quantity;
        line.UpdatedDate = now;
        cart.UpdatedDate = now;

        await cartRepository.SaveChangesAsync();

        return new StorefrontCartAddedCard(
            line.Id,
            line.ProductName,
            line.VariantDescription,
            line.ImageUrl,
            quantity,
            line.UnitPrice,
            cart.CurrencyCode,
            cart.Lines.Sum(l => l.Quantity),
            cart.Lines.Sum(l => l.UnitPrice * l.Quantity));
    }

    /// <inheritdoc />
    public async Task<StorefrontCartCard> UpdateQuantityAsync(
        StorefrontWidget widget, StorefrontChatSession session, Guid lineId, int quantity, CancellationToken cancellationToken = default)
    {
        if (quantity == 0)
            return await RemoveAsync(session, lineId, cancellationToken);
        if (quantity is < 0 or > MaxQuantity)
            throw StorefrontErrors.QuantityInvalid;

        var cart = await GetOpenCartAsync(session.Id, cancellationToken) ?? throw StorefrontErrors.CartLineNotFound;
        var line = cart.Lines.FirstOrDefault(l => l.Id == lineId) ?? throw StorefrontErrors.CartLineNotFound;

        if (quantity > line.Quantity)
        {
            // Artışta stok ve fiyat canlı okunur.
            var product = await productService.GetProductAsync(widget, line.ExternalProductId, cancellationToken);
            var variant = product?.Variants.FirstOrDefault(v => v.ExternalVariantId == line.ExternalVariantId);
            if (product is null || !product.IsActive || variant is null || !variant.IsAvailable)
                throw StorefrontErrors.VariantOutOfStock;

            var limit = Math.Min(variant.SellableQuantity, MaxQuantity);
            if (quantity > limit)
                throw StorefrontErrors.QuantityExceedsStock(limit);

            ApplyProduct(line, product, variant, widget.AllowedDomains);
        }

        var now = DateTime.UtcNow;
        line.Quantity = quantity;
        line.UpdatedDate = now;
        cart.UpdatedDate = now;
        await cartRepository.SaveChangesAsync();

        return ToCard(cart);
    }

    /// <inheritdoc />
    public async Task<StorefrontCartCard> RemoveAsync(StorefrontChatSession session, Guid lineId, CancellationToken cancellationToken = default)
    {
        var cart = await GetOpenCartAsync(session.Id, cancellationToken) ?? throw StorefrontErrors.CartLineNotFound;
        var line = cart.Lines.FirstOrDefault(l => l.Id == lineId) ?? throw StorefrontErrors.CartLineNotFound;

        cart.Lines.Remove(line);
        lineRepository.Remove(line);
        cart.UpdatedDate = DateTime.UtcNow;
        await cartRepository.SaveChangesAsync();

        return ToCard(cart);
    }

    /// <inheritdoc />
    public async Task<StorefrontCartCard> GetCartAsync(StorefrontChatSession session, CancellationToken cancellationToken = default)
    {
        var cart = await GetOpenCartAsync(session.Id, cancellationToken);
        return cart is null ? new StorefrontCartCard([], 0, 0, DefaultCurrency) : ToCard(cart);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontSiteCartLine>> GetSiteLinesAsync(StorefrontChatSession session, CancellationToken cancellationToken = default)
    {
        var cart = await GetOpenCartAsync(session.Id, cancellationToken);
        return cart?.Lines
            .OrderBy(l => l.CreatedDate)
            .Select(l => new StorefrontSiteCartLine(l.ExternalVariantId, l.ProductName, l.Quantity))
            .ToList() ?? [];
    }

    private Task<StorefrontCart?> GetOpenCartAsync(Guid sessionId, CancellationToken cancellationToken)
        => cartRepository
            .GetWhere(c => c.SessionId == sessionId && c.StatusCode == StorefrontCodes.CartStatuses.Open)
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<StorefrontCart> AddCartAsync(StorefrontChatSession session, string currencyCode)
    {
        var now = DateTime.UtcNow;
        var cart = new StorefrontCart
        {
            Id = Guid.NewGuid(),
            CompanyId = session.CompanyId,
            SessionId = session.Id,
            // Sitedeki üyeden tanınan müşteri sepete, ziyaretçi siparişte bilgilerini onaylayınca yazılır.
            CustomerId = session.IsCustomerRecognized ? null : session.CustomerId,
            StatusCode = StorefrontCodes.CartStatuses.Open,
            CurrencyCode = currencyCode,
            CreatedDate = now,
            UpdatedDate = now,
        };
        await cartRepository.AddAsync(cart);
        return cart;
    }

    /// <summary>
    /// Varyant verilmemişse ürünün satıştaki tek varyantı alınır; birden çok varyant varsa seçim istenir.
    /// </summary>
    private static StorefrontCatalogVariantModel ResolveVariant(StorefrontCatalogProductModel product, string? variantId)
    {
        if (!string.IsNullOrWhiteSpace(variantId))
        {
            return product.Variants.FirstOrDefault(v => v.ExternalVariantId == variantId.Trim() && v.IsActive)
                ?? throw StorefrontErrors.ProductNotFound;
        }

        var active = product.ActiveVariants.ToList();
        return active.Count switch
        {
            0 => throw StorefrontErrors.ProductNotFound,
            1 => active[0],
            _ => throw StorefrontErrors.VariantRequired,
        };
    }

    private static void ApplyProduct(StorefrontCartLine line, StorefrontCatalogProductModel product, StorefrontCatalogVariantModel variant, string allowedDomains)
    {
        line.ProductName = Truncate(product.Name, 300)!;
        line.VariantDescription = variant.Label == "Standart" ? null : Truncate(variant.Label, 200);
        line.Barcode = Truncate(variant.Barcode, 50);
        line.StockCode = Truncate(variant.StockCode, 100);
        line.ImageUrl = Truncate(StorefrontDomainRules.ResolveSiteUrl(variant.ImageUrl ?? product.ImageUrl, allowedDomains), 500);
        line.ProductUrl = Truncate(StorefrontDomainRules.ResolveSiteUrl(product.ProductUrl, allowedDomains), 500);
        line.UnitPrice = variant.Price;
    }

    internal static StorefrontCartCard ToCard(StorefrontCart cart)
    {
        var lines = cart.Lines
            .OrderBy(l => l.CreatedDate)
            .Select(l => new StorefrontCartCardLine(
                l.Id, l.ExternalProductId, l.ProductName, l.VariantDescription, l.ImageUrl, l.ProductUrl,
                l.Quantity, l.UnitPrice, l.UnitPrice * l.Quantity))
            .ToList();
        return new StorefrontCartCard(lines, lines.Sum(l => l.Quantity), lines.Sum(l => l.LineTotal), cart.CurrencyCode);
    }

    private static string? Truncate(string? value, int maxLength)
        => string.IsNullOrEmpty(value) ? value : value.Length <= maxLength ? value : value[..maxLength];
}
