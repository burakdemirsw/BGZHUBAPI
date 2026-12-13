using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.SizeAdvice;

/// <inheritdoc />
public class StorefrontSizeAdviceService(
    IStorefrontProductService productService,
    IStorefrontRepository<StorefrontCatalogProduct> productRepository,
    IOptions<StorefrontChatOptions> options) : IStorefrontSizeAdviceService
{
    /// <summary>Ölçüler açıklamanın sonunda olabilir; AI'a verilen kısa metin yerine açıklamanın tamamına yakını okunur.</summary>
    private const int MaxDescriptionLength = 20000;
    private const string UnsupportedText = "Bu ürün için boy ve kiloya göre beden önerilemiyor.";

    /// <inheritdoc />
    public async Task<StorefrontSizeAdvice> AdviseAsync(
        StorefrontWidget widget, StorefrontCatalogProductModel product, StorefrontSizeInput input, CancellationToken cancellationToken = default)
    {
        Validate(input);

        var kind = StorefrontGarmentType.Of(product);
        if (kind == StorefrontGarmentKind.Unsupported)
            return Unsupported();

        var isMale = input.Gender switch
        {
            StorefrontCodes.SizeGenders.Male => true,
            StorefrontCodes.SizeGenders.Female => false,
            _ => StorefrontGarmentType.IsMale(product) ?? await IsMaleStoreAsync(widget, cancellationToken),
        };
        var sizes = StorefrontSizeScale.Of(product, isMale ?? false);
        if (sizes.Count == 0 && (isMale is not null || StorefrontSizeScale.Of(product, isMale: true).Count == 0))
            return Unsupported();

        var measured = new StorefrontGirths((double?)input.ChestCm, (double?)input.WaistCm, (double?)input.HipCm);
        if (isMale is null || !StorefrontSizeCalculator.HasEnoughInput(kind, (double?)input.HeightCm, (double?)input.WeightKg, measured))
            return new StorefrontSizeAdvice(
                StorefrontCodes.SizeAdviceStatuses.NeedsInput,
                "Size uygun bedeni bulmam için boyunuzu ve kilonuzu yazar mısınız?",
                new StorefrontSizeFormCard(product.ExternalProductId, product.Name,
                    StorefrontDomainRules.ResolveSiteUrl(product.ImageUrl, widget.AllowedDomains), isMale is null, input.HeightCm, input.WeightKg));

        var choice = StorefrontSizeCalculator.Choose(new StorefrontSizeRequest(
            kind,
            isMale.Value,
            sizes,
            product.ActiveVariants.Where(v => v.IsAvailable).Select(v => StorefrontSizeScale.FromVariant(v, isMale.Value)?.Label).OfType<string>().ToHashSet(),
            StorefrontGarmentText.Parse(StorefrontHtmlText.ToPlainText(product.DescriptionHtml, MaxDescriptionLength)),
            (double?)input.HeightCm,
            (double?)input.WeightKg,
            measured,
            StorefrontCodes.SizePreferences.All.Contains(input.Preference) ? input.Preference! : StorefrontCodes.SizePreferences.Regular,
            options.Value.SizeStepCm));

        var card = ToCard(widget, product, choice, isMale.Value);
        var summary = card.IsInStock || choice.Size is null ? choice.Summary : $"{choice.Summary} Bu beden şu anda tükendi.";
        return new StorefrontSizeAdvice(
            choice.Size is null ? StorefrontCodes.SizeAdviceStatuses.NoSize : StorefrontCodes.SizeAdviceStatuses.Recommended,
            summary,
            card with { Summary = summary });
    }

    /// <inheritdoc />
    public async Task<StorefrontActionResult> HandleFormAsync(
        StorefrontWidget widget, StorefrontChatActionRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.ProductId))
            throw StorefrontErrors.ProductNotFound;

        var product = await productService.GetProductAsync(widget, request.ProductId.Trim(), cancellationToken);
        if (product is not { IsActive: true })
            throw StorefrontErrors.ProductNotFound;

        var advice = await AdviseAsync(widget, product, request.Size ?? new StorefrontSizeInput(), cancellationToken);
        return advice.Card is null
            ? throw StorefrontErrors.SizeAdviceUnavailable(advice.Summary)
            : new StorefrontActionResult(advice.Summary, advice.Card);
    }

    private static StorefrontSizeAdvice Unsupported() => new(StorefrontCodes.SizeAdviceStatuses.Unsupported, UnsupportedText);

    /// <summary>Kartta yalnız önerilen ve diğer bedenin seçenekleri olur; önerilen beden önce gelir.</summary>
    private static StorefrontSizeResultCard ToCard(StorefrontWidget widget, StorefrontCatalogProductModel product, StorefrontSizeChoice choice, bool isMale)
    {
        string?[] labels = [choice.Size, choice.AlternativeSize];
        var variants = product.ActiveVariants
            .Select(v => (Variant: v, Index: StorefrontSizeScale.FromVariant(v, isMale) is { } size ? System.Array.IndexOf(labels, size.Label) : -1))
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
            variants.Any(v => v.IsAvailable && StorefrontSizeScale.FromVariant(v, isMale)!.Label == choice.Size),
            variants.Count == 0 ? null : StorefrontProductCards.Create(product with { Variants = variants }, widget.AllowedDomains));
    }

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
