using System;
using System.Collections.Generic;
using System.Globalization;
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
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Checkout;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.SizeAdvice;

/// <inheritdoc />
public class StorefrontSizeAdviceService(
    IStorefrontProductService productService,
    IStorefrontRepository<StorefrontCatalogProduct> productRepository,
    StorefrontAssistantMessageWriter messageWriter,
    StorefrontOrderGatewayResolver gatewayResolver,
    IOptions<SizeAdviceOptions> options) : IStorefrontSizeAdviceService
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Ölçüler açıklamanın sonunda olabilir; AI'a verilen kısa metin yerine açıklamanın tamamına yakını okunur.</summary>
    private const int MaxDescriptionLength = 20000;
    private const string UnsupportedText = "Bu ürün için boy ve kiloya göre beden önerilemiyor.";
    /// <summary>Kart ya da düğme, mağaza "Bedenimi Bul"u (ya da düğmesini) kapatmadan önce gösterilmiş olabilir.</summary>
    private const string DisabledText = "Beden önerisi şu anda kullanılamıyor.";
    private const string NeedsInputText = "Size uygun bedeni bulmam için boyunuzu ve kilonuzu yazar mısınız?";
    /// <summary>"Bedenimi Bul"a basan ziyaretçinin sohbete yazılan isteği.</summary>
    private const string PageRequestText = "Bedenimi bulmak istiyorum.";
    /// <summary>Sonucun ardından ziyaretçiyi sohbete devam etmeye çağırır; sonraki soruyu asistan cevaplar.</summary>
    private const string ContinueText = "Kumaş, stok ya da teslimat gibi merak ettiklerinizi buradan yazabilirsiniz.";
    /// <summary>Önerilen beden stoktaysa <see cref="ContinueText"/> yerine yazılır: ziyaretçiyi karttaki "Sepete ekle"ye çağırır.</summary>
    private const string AddToCartText = "Beğendiyseniz aşağıdaki karttan sepetinize ekleyebilirsiniz; merak ettiğiniz bir şey varsa buradan yazın.";

    /// <inheritdoc />
    public bool IsEnabled(StorefrontWidget widget) => widget.IsSizeAdviceEnabled;

    /// <inheritdoc />
    public bool ShowsPageButton(StorefrontWidget widget) => widget.IsSizeAdviceEnabled && widget.IsSizeFinderEnabled;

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
                NeedsInputText,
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
    public bool CanAdvise(string name, string? category, string searchText)
        => GarmentType.Of(name, category) != GarmentKind.Unsupported && HasSizes(searchText);

    /// <inheritdoc />
    public async Task<StorefrontSizeFormCard?> FindPageFormAsync(StorefrontWidget widget, string? productId, CancellationToken cancellationToken = default)
        => await FindPageProductAsync(widget, productId, cancellationToken) is { } product
            ? await ToFormAsync(widget, product, cancellationToken)
            : null;

    /// <inheritdoc />
    public async Task<StorefrontSizeResultCard> AdvisePageAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? productId, StorefrontSizeInput input, CancellationToken cancellationToken = default)
    {
        EnsureContact(widget, session);

        var advice = await AdviseAsync(widget, productId, input, cancellationToken);
        return advice.Card is StorefrontSizeResultCard result
            ? result with { Product = null }
            : throw StorefrontErrors.SizeInputInvalid(advice.Summary);
    }

    /// <summary>Ürün sayfasının ürünü, beden önerilebiliyorsa; yalnız ürün dizinine bakılır.</summary>
    private async Task<PageProduct?> FindPageProductAsync(StorefrontWidget widget, string? productId, CancellationToken cancellationToken)
    {
        var id = productId?.Trim();
        if (string.IsNullOrEmpty(id))
            return null;

        var product = await productRepository
            .GetWhere(p => p.CompanyExtensionId == widget.CompanyExtensionId && p.ExternalProductId == id && p.IsActive, tracking: false)
            .Select(p => new PageProduct(id, p.Name, p.Category, p.ImageUrl, p.ProductUrl, p.SearchText))
            .FirstOrDefaultAsync(cancellationToken);
        return product is not null && CanAdvise(product.Name, product.Category, product.SearchText) ? product : null;
    }

    private async Task<StorefrontSizeFormCard> ToFormAsync(StorefrontWidget widget, PageProduct product, CancellationToken cancellationToken)
        => new(product.Id, product.Name, StorefrontDomainRules.ResolveSiteUrl(product.ImageUrl, widget.AllowedDomains),
            await IsMaleAsync(widget, product.Name, product.Category, cancellationToken) is null, null, null);

    /// <summary>Ürünü canlı okuyup beden önerir (Card her zaman doludur). Ürün bulunamazsa, önerilemiyorsa ya da ölçü geçersizse hata fırlatır.</summary>
    private async Task<StorefrontSizeAdvice> AdviseAsync(
        StorefrontWidget widget, string? productId, StorefrontSizeInput input, CancellationToken cancellationToken)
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
    public async Task<StorefrontActionResult> HandleAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, CancellationToken cancellationToken = default)
    {
        if (request.IsProductPage ? !ShowsPageButton(widget) : !IsEnabled(widget))
            throw StorefrontErrors.SizeAdviceUnavailable(DisabledText);
        if (request.IsProductPage)
            return await StartFromPageAsync(widget, session, request.ProductId, cancellationToken);

        var input = request.Size ?? new StorefrontSizeInput();
        var advice = await AdviseAsync(widget, request.ProductId, input, cancellationToken);
        if (advice.Card is not StorefrontSizeResultCard result)
            return new StorefrontActionResult(advice.Summary, advice.Card!);

        var measures = DescribeInput(input) is { } text ? await messageWriter.AddVisitorAsync(session, text, []) : null;
        var nextStep = await CanAddToCartAsync(widget, result, cancellationToken) ? AddToCartText : ContinueText;
        return new StorefrontActionResult($"{advice.Summary} {nextStep}", result, measures);
    }

    /// <summary>Önerilen beden karttan sepete eklenebiliyor: beden stokta ve mağaza sohbetten sipariş alıyor.</summary>
    private async Task<bool> CanAddToCartAsync(StorefrontWidget widget, StorefrontSizeResultCard card, CancellationToken cancellationToken)
        => card is { IsInStock: true, Product: not null } && await gatewayResolver.FindForOrderingAsync(widget, cancellationToken) is not null;

    /// <summary>
    /// "Bedenimi Bul": ziyaretçinin isteği, baktığı ürünle birlikte sohbete yazılır ve form gösterilir. Mağaza ad ve telefon istiyorsa
    /// formu doldurmadan giden ziyaretçi de adı, telefonu ve ürünüyle Sohbetler'de görünür.
    /// </summary>
    private async Task<StorefrontActionResult> StartFromPageAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? productId, CancellationToken cancellationToken)
    {
        EnsureContact(widget, session);

        var product = await FindPageProductAsync(widget, productId, cancellationToken)
            ?? throw StorefrontErrors.SizeAdviceUnavailable(UnsupportedText);
        var form = await ToFormAsync(widget, product, cancellationToken);
        var request = await messageWriter.AddVisitorAsync(session, PageRequestText,
            [StorefrontProductCards.CreatePageView(product.Id, product.Name, product.ImageUrl, product.ProductUrl, widget.AllowedDomains)]);
        return new StorefrontActionResult(NeedsInputText, form, request);
    }

    /// <summary>
    /// Mağaza "Bedenimi Bul"da ad ve telefon istiyorsa (<see cref="StorefrontWidget.IsSizeFinderContactRequired"/>) ikisi alınmadan beden
    /// söylenmez: STOREFRONT_129, widget formu gösterip işlemi yineler.
    /// </summary>
    private static void EnsureContact(StorefrontWidget widget, StorefrontChatSession session)
    {
        if (widget.IsSizeFinderContactRequired)
            StorefrontPhoneRequestRules.EnsureContact(session);
    }

    /// <summary>Forma yazılanlar ziyaretçinin ağzından: "Boyum 165 cm, kilom 60 kg. Bol, rahat dursun." Ölçü yazılmadıysa null.</summary>
    private static string? DescribeInput(StorefrontSizeInput input)
    {
        (string Label, decimal? Value, string Unit)[] measures =
        [
            ("boyum", input.HeightCm, "cm"),
            ("kilom", input.WeightKg, "kg"),
            ("göğüs çevrem", input.ChestCm, "cm"),
            ("bel çevrem", input.WaistCm, "cm"),
            ("basen çevrem", input.HipCm, "cm"),
        ];
        var text = string.Join(", ", measures
            .Where(m => m.Value is not null)
            .Select(m => $"{m.Label} {m.Value!.Value.ToString("0.##", Turkish)} {m.Unit}"));
        if (text.Length == 0)
            return null;

        var sentences = new List<string> { char.ToUpper(text[0], Turkish) + text[1..] + "." };
        if (input.Gender == SizeGenders.Female)
            sentences.Add("Kadın için.");
        else if (input.Gender == SizeGenders.Male)
            sentences.Add("Erkek için.");
        if (input.Preference == SizePreferences.Slim)
            sentences.Add("Vücuda otursun.");
        else if (input.Preference == SizePreferences.Loose)
            sentences.Add("Bol, rahat dursun.");
        return string.Join(' ', sentences);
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

    /// <summary>Ürün sayfasındaki ürünün dizin kaydından okunanlar.</summary>
    private sealed record PageProduct(string Id, string Name, string? Category, string? ImageUrl, string? ProductUrl, string SearchText);
}
