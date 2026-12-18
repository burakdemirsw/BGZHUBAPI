using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Application.Helpers.SizeAdvice;
using Application.Services;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.TryOn;

/// <summary>Müşterinin fotoğrafı: sağlayıcıya giden JPEG ve oranı korunacak boyutu.</summary>
public sealed record StorefrontTryOnPhoto(ImageGenerationInput Image, int Width, int Height);

/// <summary>
/// Tahmini görselin üretimi; Web Sitesi AI Asistanı ve Sosyal Medya AI Asistanı ortak kullanır. Ürünün ilk görselleri indirilir;
/// müşterinin fotoğrafı varsa ilk görsel odur ve görsel onda hazırlanır (yalnız giysi değişir), yoksa ölçülere göre bir model
/// üzerinde üretilir. Sonuç dosya deposuna yazılır. Sıraya alma, sınır ve sonucun müşteriye gönderilmesi çağıranın işidir.
/// </summary>
public sealed class StorefrontTryOnGenerator(
    IImageGenerationService imageService,
    IStorefrontSizeAdviceService sizeAdviceService,
    IHttpClientFactory httpClientFactory,
    IImageNormalizer imageNormalizer,
    IFileUploadService fileUploadService,
    ILogger<StorefrontTryOnGenerator> logger)
{
    /// <summary>Sağlayıcıya gönderilen görselin uzun kenarı.</summary>
    private const int SourceImageMaxDimension = 1536;

    /// <summary>Ürün giyilebilir bir giysi mi (ayakkabı, aksesuar ve çocuk ürünü değil).</summary>
    public static bool IsWearable(string productName, string? productCategory)
        => GarmentType.Of(productName, productCategory) != GarmentKind.Unsupported;

    /// <summary>Müşterinin fotoğrafı JPEG'e çevrilip küçültülür; okunamazsa null.</summary>
    public StorefrontTryOnPhoto? ReadPhoto(byte[] data)
        => imageNormalizer.ToJpeg(data, SourceImageMaxDimension) is { } jpeg && imageNormalizer.ReadSize(jpeg) is { } size
            ? new StorefrontTryOnPhoto(new ImageGenerationInput(jpeg, "musteri-fotografi.jpg", "image/jpeg"), size.Width, size.Height)
            : null;

    /// <summary>Ürünü kimin giyeceği: müşteri seçtiyse o, yoksa üründen ve mağazadan; anlaşılamazsa null.</summary>
    public async Task<bool?> FindIsMaleAsync(StorefrontWidget widget, StorefrontCatalogProductModel product, StorefrontTryOnInput input, CancellationToken cancellationToken)
        => input.Gender switch
        {
            SizeGenders.Male => true,
            SizeGenders.Female => false,
            _ => await sizeAdviceService.FindIsMaleAsync(widget, product.Name, product.Category, cancellationToken),
        };

    /// <summary>
    /// Görseli üretip dosya deposuna yazar (folderId'nin klasörüne, sohbet / yazışma); adresini döner. Ürünün görseli indirilemez,
    /// sağlayıcı üretemez ya da görsel saklanamazsa null. Hata fırlatmaz; iptal ve süre aşımı çağırana kalır.
    /// </summary>
    public async Task<string?> GenerateAsync(
        StorefrontWidget widget,
        StorefrontCatalogProductModel product,
        StorefrontTryOnInput input,
        StorefrontTryOnPhoto? photo,
        AiRequestLogContext logContext,
        Guid folderId,
        CancellationToken cancellationToken)
    {
        var images = await DownloadImagesAsync(widget, product, cancellationToken);
        if (images.Count == 0)
        {
            logger.LogWarning("Tahmini görsel için ürün görseli indirilemedi. Product={ProductId}", product.ExternalProductId);
            return null;
        }

        var kind = GarmentType.Of(product.Name, product.Category);
        string prompt;
        string? size = null;
        if (photo is not null)
        {
            // Müşterinin fotoğrafı ilk görseldir: tarif "ilk görseli düzenle" der, ürün görselleri yalnız giysinin örneğidir.
            images = [photo.Image, .. images];
            prompt = StorefrontTryOnRules.BuildPhotoPrompt(product.Name, product.Category, kind, input);
            size = StorefrontTryOnRules.PhotoOutputSize(photo.Width, photo.Height);
        }
        else
        {
            var isMale = await FindIsMaleAsync(widget, product, input, cancellationToken) ?? false;
            prompt = StorefrontTryOnRules.BuildPrompt(product.Name, product.Category, kind, isMale, input);
        }

        var image = await imageService.EditAsync(new ImageGenerationRequest(prompt, images, logContext, size), cancellationToken);
        return image is null ? null : await StoreAsync(widget.CompanyId, folderId, image, cancellationToken);
    }

    /// <summary>Ürünün ilk görselleri JPEG'e çevrilip küçültülür; indirilemeyen atlanır.</summary>
    private async Task<IReadOnlyList<ImageGenerationInput>> DownloadImagesAsync(
        StorefrontWidget widget, StorefrontCatalogProductModel product, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(StorefrontTryOnService.HttpClientName);
        var images = new List<ImageGenerationInput>();
        var urls = product.ImageUrls
            .Select(url => StorefrontDomainRules.ResolveSiteUrl(url, widget.AllowedDomains))
            .Where(url => Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
            .Distinct()
            .Take(StorefrontTryOnRules.MaxProductImages);
        foreach (var url in urls)
        {
            try
            {
                var data = await client.GetByteArrayAsync(url, cancellationToken);
                if (imageNormalizer.ToJpeg(data, SourceImageMaxDimension) is { } jpeg)
                    images.Add(new ImageGenerationInput(jpeg, $"urun-{images.Count + 1}.jpg", "image/jpeg"));
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                logger.LogInformation(ex, "Ürün görseli indirilemedi: {Url}", url);
            }
        }
        return images;
    }

    private async Task<string?> StoreAsync(Guid companyId, Guid folderId, GeneratedImage image, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream(image.Data, writable: false);
        var result = await fileUploadService.UploadFileAsync(
            stream, "tahmini-gorsel" + image.Extension, image.ContentType, companyId, FileUploadCategory.Conversation, folderId, cancellationToken);
        if (result.Success && !string.IsNullOrWhiteSpace(result.Url))
            return result.Url;

        logger.LogWarning("Tahmini görsel saklanamadı. Folder={FolderId}, Error={Error}", folderId, result.Error);
        return null;
    }
}
