using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Helpers.SizeAdvice;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.SizeAdvice;

/// <inheritdoc />
public class StorefrontSizeAdviceService(
    IStorefrontProductService productService,
    IStorefrontRepository<StorefrontCatalogProduct> productRepository,
    IOptions<SizeAdviceOptions> options) : IStorefrontSizeAdviceService
{
    /// <summary>Ölçüler açıklamanın sonunda olabilir; AI'a verilen kısa metin yerine açıklamanın tamamına yakını okunur.</summary>
    private const int MaxDescriptionLength = 20000;
    private const string UnsupportedText = "Bu ürün için boy ve kiloya göre beden önerilemiyor.";

    /// <inheritdoc />
    public async Task<StorefrontSizeAdvice> AdviseAsync(
        StorefrontWidget widget, StorefrontCatalogProductModel product, StorefrontSizeInput input, CancellationToken cancellationToken = default)
    {
        Validate(input);

        bool? isMale = input.Gender switch
        {
            SizeGenders.Male => true,
            SizeGenders.Female => false,
            _ => await IsMaleAsync(widget, product.Name, product.Category, cancellationToken),
        };
        var advice = SizeAdvisor.Advise(
            new SizeAdviceProduct(
                product.Name,
                product.Category,
                StorefrontHtmlText.ToPlainText(product.DescriptionHtml, MaxDescriptionLength),
                product.ActiveVariants.Where(v => v.Price > 0).Select(v => new SizeAdviceVariant(v.Label, v.IsAvailable)).ToList()),
            new SizeAdviceCustomer(
                (double?)input.HeightCm,
                (double?)input.WeightKg,
                new BodyGirths((double?)input.ChestCm, (double?)input.WaistCm, (double?)input.HipCm),
                isMale,
                input.Preference),
            options.Value.SizeStepCm);

        if (advice.Status == SizeAdviceStatuses.Unsupported)
            return new StorefrontSizeAdvice(advice.Status, UnsupportedText);
        if (advice.Choice is not { } choice)
            return new StorefrontSizeAdvice(
                SizeAdviceStatuses.NeedsInput,
                "Size uygun bedeni bulmam için boyunuzu ve kilonuzu yazar mısınız?",
                new StorefrontSizeFormCard(product.ExternalProductId, product.Name,
                    StorefrontDomainRules.ResolveSiteUrl(product.ImageUrl, widget.AllowedDomains), isMale is null, input.HeightCm, input.WeightKg));

        var card = ToCard(widget, product, choice, isMale!.Value);
        var summary = card.IsInStock || choice.Size is null ? choice.Summary : $"{choice.Summary} Bu beden şu anda tükendi.";
        return new StorefrontSizeAdvice(
            advice.Status,
            summary,
            card with { Summary = summary });
    }

    /// <inheritdoc />
    public async Task<StorefrontSizeFormCard?> FindPageFormAsync(StorefrontWidget widget, string? productId, CancellationToken cancellationToken = default)
    {
        var id = productId?.Trim();
        if (string.IsNullOrEmpty(id))
            return null;

        var product = await productRepository
            .GetWhere(p => p.CompanyExtensionId == widget.CompanyExtensionId && p.ExternalProductId == id && p.IsActive, tracking: false)
            .Select(p => new { p.Name, p.Category, p.ImageUrl, p.SearchText })
            .FirstOrDefaultAsync(cancellationToken);
        if (product is null || GarmentType.Of(product.Name, product.Category) == GarmentKind.Unsupported || !HasSizes(product.SearchText))
            return null;

        return new StorefrontSizeFormCard(id, product.Name, StorefrontDomainRules.ResolveSiteUrl(product.ImageUrl, widget.AllowedDomains),
            await IsMaleAsync(widget, product.Name, product.Category, cancellationToken) is null, null, null);
    }

    /// <inheritdoc />
    public async Task<StorefrontSizeAdvice> AdviseAsync(
        StorefrontWidget widget, string? productId, StorefrontSizeInput input, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(productId))
            throw StorefrontErrors.ProductNotFound;

        var product = await productService.GetProductAsync(widget, productId.Trim(), cancellationToken);
        if (product is not { IsActive: true })
            throw StorefrontErrors.ProductNotFound;

        var advice = await AdviseAsync(widget, product, input, cancellationToken);
        return advice.Card is null ? throw StorefrontErrors.SizeAdviceUnavailable(advice.Summary) : advice;
    }

    /// <inheritdoc />
    public async Task<StorefrontActionResult> HandleFormAsync(
        StorefrontWidget widget, StorefrontChatActionRequest request, CancellationToken cancellationToken = default)
    {
        var advice = await AdviseAsync(widget, request.ProductId, request.Size ?? new StorefrontSizeInput(), cancellationToken);
        return new StorefrontActionResult(advice.Summary, advice.Card!);
    }

    /// <summary>Dizindeki arama metni varyant değerlerini de taşır; içinde beden adı ("m", "38") yoksa ürün bedensiz ya da tek bedendir.</summary>
    private static bool HasSizes(string searchText)
        => searchText.Split(' ').Any(word => SizeScale.Parse(word, isMale: false) is { IsOneSize: false } || SizeScale.Parse(word, isMale: true) is { IsOneSize: false });

    /// <summary>Kartta yalnız önerilen ve diğer bedenin seçenekleri olur; önerilen beden önce gelir.</summary>
    private static StorefrontSizeResultCard ToCard(StorefrontWidget widget, StorefrontCatalogProductModel product, SizeChoice choice, bool isMale)
    {
        string?[] labels = [choice.Size, choice.AlternativeSize];
        var variants = product.ActiveVariants
            .Select(v => (Variant: v, Index: SizeScale.FromLabel(v.Label, isMale) is { } size ? Array.IndexOf(labels, size.Label) : -1))
            .Where(v => v.Index >= 0)
            .OrderBy(v => v.Index)
            .Select(v => v.Variant)
            .ToList();

        return new StorefrontSizeResultCard(
            product.ExternalProductId,
            product.Name,
            choice.Size,
            choice.Confidence,
            choice.Summary,
            choice.Reasons,
            choice.AlternativeSize,
            choice.AlternativeNote,
            variants.Any(v => v.IsAvailable && SizeScale.FromLabel(v.Label, isMale)!.Label == choice.Size),
            variants.Count == 0 ? null : StorefrontProductCards.Create(product with { Variants = variants }, widget.AllowedDomains));
    }

    /// <inheritdoc />
    public Task<bool?> FindIsMaleAsync(StorefrontWidget widget, string? productName, string? category, CancellationToken cancellationToken = default)
        => IsMaleAsync(widget, productName, category, cancellationToken);

    private async Task<bool?> IsMaleAsync(StorefrontWidget widget, string? name, string? category, CancellationToken cancellationToken)
        => GarmentType.IsMale(name, category) ?? await IsMaleStoreAsync(widget, cancellationToken);

    /// <summary>Ürünün cinsiyeti yazmıyorsa mağazanın ne sattığına bakılır; ikisini de satan mağazada null (ziyaretçiye sorulur).</summary>
    private async Task<bool?> IsMaleStoreAsync(StorefrontWidget widget, CancellationToken cancellationToken)
    {
        var active = productRepository.GetWhere(p => p.CompanyExtensionId == widget.CompanyExtensionId && p.IsActive, tracking: false);
        var sellsMale = await active.AnyAsync(p => p.SearchText.Contains("erkek"), cancellationToken);
        var sellsFemale = await active.AnyAsync(p => p.SearchText.Contains("elbise") || p.SearchText.Contains("kadin"), cancellationToken);
        return sellsMale == sellsFemale ? null : sellsMale;
    }

    private static void Validate(StorefrontSizeInput input)
    {
        Check(input.HeightCm, 130, 215, "Boyunuzu santimetre olarak yazın (örn. 165).");
        Check(input.WeightKg, 35, 200, "Kilonuzu kilogram olarak yazın (örn. 60).");
        Check(input.ChestCm, 60, 170, "Göğüs çevresi 60 ile 170 cm arasında olmalıdır.");
        Check(input.WaistCm, 45, 170, "Bel çevresi 45 ile 170 cm arasında olmalıdır.");
        Check(input.HipCm, 60, 180, "Basen çevresi 60 ile 180 cm arasında olmalıdır.");
    }

    private static void Check(decimal? value, decimal min, decimal max, string message)
    {
        if (value is { } number && (number < min || number > max))
            throw StorefrontErrors.SizeInputInvalid(message);
    }
}
