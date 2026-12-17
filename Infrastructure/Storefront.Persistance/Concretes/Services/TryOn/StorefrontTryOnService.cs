using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Application.DTOs.Billing;
using Application.Helpers.SizeAdvice;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.TryOn;

/// <inheritdoc />
public sealed class StorefrontTryOnService(
    IImageGenerationService imageService,
    IAiCreditService aiCreditService,
    IAiRequestLogService aiRequestLogService,
    IStorefrontProductService productService,
    IStorefrontSizeAdviceService sizeAdviceService,
    IStorefrontRepository<StorefrontTryOnImage> imageRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontRepository<StorefrontChatMessage> messageRepository,
    IStorefrontChatPhotoService photoService,
    IOptions<StorefrontChatOptions> chatOptions,
    IStorefrontTryOnQueue queue,
    IHttpClientFactory httpClientFactory,
    IImageNormalizer imageNormalizer,
    IFileUploadService fileUploadService,
    StorefrontAssistantMessageWriter messageWriter,
    ILogger<StorefrontTryOnService> logger) : IStorefrontTryOnService
{
    /// <summary>
    /// DI'da yalnız internetteki adreslere bağlanan işleyiciyle kaydedilir (StorefrontPublicHttpHandler): adres sitenin ürün görseli
    /// ya da (dosya deposundan okunamazsa) ziyaretçinin fotoğrafıdır.
    /// </summary>
    public const string HttpClientName = "StorefrontTryOnImages";

    /// <summary>Sağlayıcıya gönderilen ürün görselinin uzun kenarı.</summary>
    private const int SourceImageMaxDimension = 1536;
    /// <summary>Sonuç mesajı "hazırlanıyor" mesajından önce yazılmasın (hızlı biten hata).</summary>
    private static readonly TimeSpan MinResultDelay = TimeSpan.FromSeconds(2);

    private const string PendingText = "Görseliniz hazırlanıyor, bir dakika kadar sürebilir. Hazır olunca burada göreceksiniz; bu sırada alışverişe devam edebilirsiniz.";
    private const string ReadyText = "Tahmini görseliniz hazır. Görsel yapay zekâyla oluşturuldu; ürünün üzerinizdeki gerçek duruşu farklı olabilir.";
    private const string FailedText = "Görseli şu anda oluşturamadım. Biraz sonra yeniden deneyebilirsiniz.";
    /// <summary>Ürün sayfasındaki "Üzerimde Gör"e basan ziyaretçinin sohbete yazılan isteği.</summary>
    private const string PageRequestText = "Bu ürünü üzerimde görmek istiyorum.";
    private const string PagePhotoText =
        "Boydan bir fotoğrafınızı seçin, ürünün üzerinizde nasıl duracağını gösterelim. Görsel yapay zekâyla hazırlanır; gerçek duruş farklı olabilir.";
    private const string PageModelText =
        "Fotoğrafınızı seçin ya da ölçülerinizi yazın, ürünün nasıl duracağını gösterelim. Görsel yapay zekâyla hazırlanır; gerçek duruş farklı olabilir.";
    private const string PhotoMissingText = "Lütfen boydan bir fotoğrafınızı seçin.";
    private const string PhotoNotAllowedText = "Bu üründe fotoğrafınız kullanılamıyor; ölçülerinizle bir model üzerinde deneyebilirsiniz.";

    /// <summary>Ziyaretçinin fotoğrafı: sağlayıcıya giden JPEG ve oranı korunacak boyutu.</summary>
    private sealed record VisitorPhoto(ImageGenerationInput Image, int Width, int Height);

    /// <inheritdoc />
    public Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
        => imageService.IsAvailableAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<bool> IsEnabledAsync(StorefrontWidget widget, CancellationToken cancellationToken = default)
        => widget.IsTryOnEnabled && await imageService.IsAvailableAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<bool> CanOfferAsync(StorefrontWidget widget, string productName, string? productCategory, CancellationToken cancellationToken = default)
        => IsWearable(productName, productCategory)
            && (!widget.IsTryOnPhotoRequired || StorefrontTryOnRules.AllowsVisitorPhoto(productName, productCategory))
            && await IsEnabledAsync(widget, cancellationToken)
            && await CountTodayAsync(widget.CompanyId, cancellationToken) < widget.TryOnDailyLimit
            && await aiCreditService.HasCreditAsync(widget.CompanyId, AppCodes.StorefrontAssistant, cancellationToken);

    /// <inheritdoc />
    public Task<int> CountTodayAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var start = StorefrontTryOnRules.TodayStartUtc(now);
        var expired = now - StorefrontTryOnRules.PendingLifetime;
        return imageRepository
            .GetWhere(i => i.CompanyId == companyId && i.CreatedDate >= start
                && (i.StatusCode == StorefrontCodes.TryOnStatuses.Ready
                    || (i.StatusCode == StorefrontCodes.TryOnStatuses.Pending && i.CreatedDate > expired)), tracking: false)
            .CountAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<StorefrontTryOnFormCard> CreateFormAsync(
        StorefrontWidget widget,
        StorefrontChatSession session,
        StorefrontCatalogProductModel product,
        StorefrontTryOnInput input,
        CancellationToken cancellationToken = default)
    {
        EnsureWearable(product);
        var allowsPhoto = StorefrontTryOnRules.AllowsVisitorPhoto(product.Name, product.Category);
        // Görsel yalnız fotoğrafta hazırlanıyorsa fotoğrafa uygulanmayan üründe (iç giyim, mayo) görsel hiç hazırlanmaz.
        if (widget.IsTryOnPhotoRequired && !allowsPhoto)
            throw StorefrontErrors.TryOnProductUnsupported;

        var isMale = await FindIsMaleAsync(widget, product, input, cancellationToken);
        var sizes = StorefrontTryOnRules.SizesOf(product.ActiveVariants.Select(v => v.Label), isMale ?? false);
        var normalized = StorefrontTryOnRules.Normalize(input, sizes);
        var photoUrl = allowsPhoto ? await FindVisitorPhotoAsync(session.Id, cancellationToken) : null;
        return new StorefrontTryOnFormCard(
            product.ExternalProductId,
            product.Name,
            StorefrontDomainRules.ResolveSiteUrl(product.ImageUrl, widget.AllowedDomains),
            sizes,
            isMale is null,
            normalized.HeightCm,
            normalized.WeightKg,
            normalized.Size,
            normalized.BodyShape,
            photoUrl,
            allowsPhoto,
            widget.IsTryOnPhotoRequired);
    }

    /// <inheritdoc />
    public async Task<StorefrontActionResult> HandleAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, CancellationToken cancellationToken = default)
    {
        // Kart, mağaza özelliği kapatmadan önce gösterilmiş olabilir.
        if (!await IsEnabledAsync(widget, cancellationToken)
            || !await aiCreditService.HasCreditAsync(widget.CompanyId, AppCodes.StorefrontAssistant, cancellationToken)
            || await IsChatCostLimitReachedAsync(widget, session, cancellationToken))
            throw StorefrontErrors.TryOnUnavailable;
        if (request.IsProductPage)
            StorefrontPhoneRequestRules.EnsureContact(session);

        var productId = request.ProductId?.Trim();
        var product = string.IsNullOrEmpty(productId) ? null : await productService.GetProductAsync(widget, productId, cancellationToken);
        if (product is not { IsActive: true })
            throw StorefrontErrors.ProductNotFound;
        if (request.IsProductPage)
            return await StartFromPageAsync(widget, session, product, cancellationToken);

        var form = await CreateFormAsync(widget, session, product, request.TryOn ?? new StorefrontTryOnInput(), cancellationToken);
        var input = StorefrontTryOnRules.Normalize(request.TryOn ?? new StorefrontTryOnInput(), form.Sizes);
        // Formdan seçilen fotoğraf iş sırasına girmez (bellekte durmasın); doğrulanıp aşağıda sohbete yazılır.
        var newPhoto = input.UsePhoto && !string.IsNullOrWhiteSpace(input.Photo) ? input.Photo : null;
        input = input with { Photo = null };
        string? photoUrl = null;
        StorefrontVisitorPhoto? pickedPhoto = null;
        if (input.UsePhoto)
        {
            if (!form.AllowsPhoto)
                throw StorefrontErrors.TryOnInputInvalid(PhotoNotAllowedText);
            if (newPhoto is not null)
                pickedPhoto = await ReadPickedPhotoAsync(session, newPhoto, cancellationToken);
            else
                photoUrl = form.PhotoUrl ?? throw StorefrontErrors.TryOnInputInvalid(PhotoMissingText);
            // Fotoğrafta kişi ve bedeni fotoğraftan anlaşılır: boy, kilo, vücut yapısı sorulmaz, karta da yazılmaz.
            input = input with { HeightCm = null, WeightKg = null, BodyShape = null, Gender = null };
        }
        else
        {
            if (form.PhotoRequired)
                throw StorefrontErrors.TryOnInputInvalid(PhotoMissingText);
            StorefrontTryOnRules.EnsureComplete(input);
            if (form.AsksGender && input.Gender is null)
                throw StorefrontErrors.TryOnInputInvalid("Lütfen ürünü kimin giyeceğini seçin.");
        }

        var now = DateTime.UtcNow;
        var expired = now - StorefrontTryOnRules.PendingLifetime;
        if (await imageRepository.GetWhere(i => i.SessionId == session.Id && i.StatusCode == StorefrontCodes.TryOnStatuses.Pending && i.CreatedDate > expired, tracking: false)
                .AnyAsync(cancellationToken))
            throw StorefrontErrors.TryOnInProgress;
        if (await CountTodayAsync(widget.CompanyId, cancellationToken) >= widget.TryOnDailyLimit)
            throw StorefrontErrors.TryOnDailyLimitReached;

        StorefrontChatMessage? photoMessage = null;
        if (pickedPhoto is not null)
        {
            photoUrl = await photoService.StoreAsync(widget.CompanyId, session.Id, pickedPhoto, cancellationToken)
                ?? throw StorefrontErrors.TryOnUnavailable;
            // Temsilci görselin hangi fotoğrafta hazırlandığını görür, sonraki formda bu fotoğraf seçili gelir.
            photoMessage = await messageWriter.AddVisitorAsync(session, string.Empty, [new StorefrontPhotoCard(photoUrl)]);
        }

        var record = new StorefrontTryOnImage
        {
            Id = Guid.NewGuid(),
            CompanyId = widget.CompanyId,
            WidgetId = widget.Id,
            SessionId = session.Id,
            ExternalProductId = product.ExternalProductId,
            StatusCode = StorefrontCodes.TryOnStatuses.Pending,
            CreatedDate = now,
            UpdatedDate = now,
        };
        await imageRepository.AddAsync(record);
        // İş sıraya girmeden kayıt yazılır: işçi kaydı bulamazsa işi atlar.
        await imageRepository.SaveChangesAsync();

        if (!queue.TryEnqueue(new StorefrontTryOnJob(record.Id, session.Id, product.ExternalProductId, input, photoUrl)))
        {
            logger.LogWarning("Storefront tahmini görsel sırası dolu. Session={SessionId}", session.Id);
            Complete(record, StorefrontCodes.TryOnStatuses.Failed, null);
            await imageRepository.SaveChangesAsync();
            throw StorefrontErrors.TryOnUnavailable;
        }

        return new StorefrontActionResult(PendingText, new StorefrontTryOnImageCard(
            record.Id,
            StorefrontCodes.TryOnCardStatuses.Pending,
            product.ExternalProductId,
            product.Name,
            form.ImageUrl,
            ImageUrl: null,
            input.HeightCm,
            input.WeightKg,
            input.Size,
            ExpiresAt: now + StorefrontTryOnRules.PendingLifetime,
            UsesPhoto: photoUrl is not null), photoMessage);
    }

    /// <summary>
    /// "Üzerimde Gör": ziyaretçinin isteği, baktığı ürünle birlikte sohbete yazılır ve form gösterilir; görsel ancak form gönderilince
    /// hazırlanır. Sınır dolduysa form hiç gösterilmez (ziyaretçi boşuna fotoğraf seçmesin).
    /// </summary>
    private async Task<StorefrontActionResult> StartFromPageAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCatalogProductModel product, CancellationToken cancellationToken)
    {
        if (await CountTodayAsync(widget.CompanyId, cancellationToken) >= widget.TryOnDailyLimit)
            throw StorefrontErrors.TryOnDailyLimitReached;

        var form = await CreateFormAsync(widget, session, product, new StorefrontTryOnInput(), cancellationToken);
        var request = await messageWriter.AddVisitorAsync(session, PageRequestText,
            [StorefrontProductCards.CreatePageView(product.ExternalProductId, product.Name, product.ImageUrl, product.ProductUrl, widget.AllowedDomains)]);
        return new StorefrontActionResult(form.PhotoRequired ? PagePhotoText : PageModelText, form, request);
    }

    /// <summary>
    /// Formdan seçilen fotoğrafı doğrular (boyut, biçim) ve temizler. Sohbetin fotoğraf sınırına sayılır; resimle arama kapalı
    /// olsa da kabul edilir (fotoğraf yalnız görsel için kullanılır).
    /// </summary>
    private async Task<StorefrontVisitorPhoto> ReadPickedPhotoAsync(StorefrontChatSession session, string base64, CancellationToken cancellationToken)
    {
        var sentCount = await messageRepository
            .GetWhere(m => m.SessionId == session.Id && m.RoleCode == StorefrontCodes.MessageRoles.Visitor
                && m.CardsJson != null && m.CardsJson.Contains(StorefrontConversationRules.PhotoCardMarker), tracking: false)
            .CountAsync(cancellationToken);
        if (sentCount >= chatOptions.Value.MaxPhotosPerSession)
            throw StorefrontErrors.PhotoLimitReached;

        return photoService.Read(base64);
    }

    /// <inheritdoc />
    public async Task ProcessAsync(StorefrontTryOnJob job, CancellationToken cancellationToken = default)
    {
        var record = await imageRepository.GetWhere(i => i.Id == job.ImageId).FirstOrDefaultAsync(cancellationToken);
        if (record is not { StatusCode: StorefrontCodes.TryOnStatuses.Pending })
            return;

        var session = await sessionRepository.GetWhere(s => s.Id == job.SessionId).FirstOrDefaultAsync(cancellationToken);
        var widget = await widgetRepository.GetWhere(w => w.Id == record.WidgetId, tracking: false).FirstOrDefaultAsync(cancellationToken);
        if (session is null || widget is null)
        {
            Complete(record, StorefrontCodes.TryOnStatuses.Failed, null);
            await imageRepository.SaveChangesAsync();
            return;
        }

        var (product, url) = await GenerateAsync(widget, session, job, cancellationToken);

        // Hızlı biten hatada sonuç, "hazırlanıyor" mesajından önce yazılmasın.
        var wait = record.CreatedDate + MinResultDelay - DateTime.UtcNow;
        if (wait > TimeSpan.Zero)
            await Task.Delay(wait, cancellationToken);

        var isReady = url is not null;
        Complete(record, isReady ? StorefrontCodes.TryOnStatuses.Ready : StorefrontCodes.TryOnStatuses.Failed, url);
        var card = new StorefrontTryOnImageCard(
            record.Id,
            isReady ? StorefrontCodes.TryOnCardStatuses.Ready : StorefrontCodes.TryOnCardStatuses.Failed,
            job.ProductId,
            product?.Name ?? string.Empty,
            product is null ? null : StorefrontDomainRules.ResolveSiteUrl(product.ImageUrl, widget.AllowedDomains),
            url,
            job.Input.HeightCm,
            job.Input.WeightKg,
            job.Input.Size,
            Product: isReady && product is not null ? StorefrontProductCards.Create(product, widget.AllowedDomains) : null,
            UsesPhoto: job.PhotoUrl is not null);
        // Ziyaretçi mesajı yoklayarak alır; sayfadan ayrıldıysa sohbeti açınca görür.
        await messageWriter.AddAsync(session, isReady ? ReadyText : FailedText, [card], isDelivered: false, footer: widget.MessageFooter);
    }

    /// <summary>Görseli üretip saklar; adresini döner. Ürün okunamaz, görseli indirilemez ya da sağlayıcı üretemezse adres null.</summary>
    private async Task<(StorefrontCatalogProductModel? Product, string? Url)> GenerateAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontTryOnJob job, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(StorefrontTryOnRules.JobTimeout);
        StorefrontCatalogProductModel? product = null;
        try
        {
            product = await productService.GetProductAsync(widget, job.ProductId, timeout.Token);
            if (product is not { IsActive: true })
                return (product, null);

            var images = await DownloadImagesAsync(widget, product, timeout.Token);
            if (images.Count == 0)
            {
                logger.LogWarning("Storefront tahmini görseli için ürün görseli indirilemedi. Product={ProductId}", job.ProductId);
                return (product, null);
            }

            var kind = GarmentType.Of(product.Name, product.Category);
            string prompt;
            string? size = null;
            if (job.PhotoUrl is { } photoUrl)
            {
                // Ziyaretçinin fotoğrafı ilk görseldir: tarif "ilk görseli düzenle" der, ürün görselleri yalnız giysinin örneğidir.
                if (await ReadVisitorPhotoAsync(widget.CompanyId, session.Id, photoUrl, timeout.Token) is not { } photo)
                {
                    logger.LogWarning("Storefront tahmini görseli için ziyaretçinin fotoğrafı okunamadı. Session={SessionId}", session.Id);
                    return (product, null);
                }

                images = [photo.Image, .. images];
                prompt = StorefrontTryOnRules.BuildPhotoPrompt(product.Name, product.Category, kind, job.Input);
                size = StorefrontTryOnRules.PhotoOutputSize(photo.Width, photo.Height);
            }
            else
            {
                var isMale = await FindIsMaleAsync(widget, product, job.Input, timeout.Token) ?? false;
                prompt = StorefrontTryOnRules.BuildPrompt(product.Name, product.Category, kind, isMale, job.Input);
            }

            var image = await imageService.EditAsync(
                new ImageGenerationRequest(prompt, images,
                    new AiRequestLogContext(widget.CompanyId, Source: AiRequestSources.StorefrontTryOn, SourceRecordId: session.Id), size),
                timeout.Token);
            return (product, image is null ? null : await StoreAsync(widget.CompanyId, session.Id, image, timeout.Token));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Storefront tahmini görseli süresinde hazırlanamadı. Session={SessionId}", session.Id);
            return (product, null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Storefront tahmini görseli hazırlanamadı. Session={SessionId}", session.Id);
            return (product, null);
        }
    }

    /// <summary>Ürünün ilk görselleri JPEG'e çevrilip küçültülür; indirilemeyen atlanır.</summary>
    private async Task<IReadOnlyList<ImageGenerationInput>> DownloadImagesAsync(
        StorefrontWidget widget, StorefrontCatalogProductModel product, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(HttpClientName);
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
                logger.LogInformation(ex, "Storefront ürün görseli indirilemedi: {Url}", url);
            }
        }
        return images;
    }

    /// <summary>Ziyaretçinin bu sohbete gönderdiği son fotoğrafın adresi (temsilcinin gönderdiği sayılmaz); yoksa null.</summary>
    private async Task<string?> FindVisitorPhotoAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var cardsJson = await messageRepository
            .GetWhere(m => m.SessionId == sessionId && m.RoleCode == StorefrontCodes.MessageRoles.Visitor
                && m.CardsJson != null && m.CardsJson.Contains(StorefrontConversationRules.PhotoCardMarker), tracking: false)
            .OrderByDescending(m => m.CreatedDate)
            .Select(m => m.CardsJson)
            .FirstOrDefaultAsync(cancellationToken);
        return PhotoUrlOf(cardsJson);
    }

    private static string? PhotoUrlOf(string? cardsJson)
    {
        if (string.IsNullOrWhiteSpace(cardsJson))
            return null;
        try
        {
            using var document = JsonDocument.Parse(cardsJson);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
                return null;
            foreach (var card in document.RootElement.EnumerateArray())
            {
                if (card.ValueKind == JsonValueKind.Object
                    && card.TryGetProperty("type", out var type) && type.GetString() == StorefrontCodes.CardTypes.Photo
                    && card.TryGetProperty("imageUrl", out var url) && url.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(url.GetString()))
                    return url.GetString();
            }
        }
        catch (JsonException)
        {
        }
        return null;
    }

    /// <summary>
    /// Ziyaretçinin fotoğrafı dosya deposundan okunur (sohbetin klasöründe, adresin son parçası dosyanın adıdır); okunamazsa
    /// adresinden indirilir. JPEG'e çevrilip küçültülür.
    /// </summary>
    private async Task<VisitorPhoto?> ReadVisitorPhotoAsync(Guid companyId, Guid sessionId, string url, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return null;

        byte[]? data = null;
        var fileName = Uri.UnescapeDataString(uri.Segments[^1]);
        if (fileName.Length > 0 && fileName.IndexOfAny(['/', '\\']) < 0 && !fileName.Contains("..", StringComparison.Ordinal))
            data = await fileUploadService.ReadFileAsync(
                $"{FileUploadPathBuilder.BuildFolderPath(companyId, FileUploadCategory.Conversation, sessionId)}/{fileName}", cancellationToken);
        if (data is null && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
        {
            try
            {
                data = await httpClientFactory.CreateClient(HttpClientName).GetByteArrayAsync(uri, cancellationToken);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                logger.LogInformation(ex, "Storefront ziyaretçi fotoğrafı indirilemedi. Session={SessionId}", sessionId);
            }
        }

        if (data is null || imageNormalizer.ToJpeg(data, SourceImageMaxDimension) is not { } jpeg
            || imageNormalizer.ReadSize(jpeg) is not { } size)
            return null;
        return new VisitorPhoto(new ImageGenerationInput(jpeg, "musteri-fotografi.jpg", "image/jpeg"), size.Width, size.Height);
    }

    private async Task<string?> StoreAsync(Guid companyId, Guid sessionId, GeneratedImage image, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream(image.Data, writable: false);
        var result = await fileUploadService.UploadFileAsync(
            stream, "tahmini-gorsel" + image.Extension, image.ContentType, companyId, FileUploadCategory.Conversation, sessionId, cancellationToken);
        if (result.Success && !string.IsNullOrWhiteSpace(result.Url))
            return result.Url;

        logger.LogWarning("Storefront tahmini görseli saklanamadı. Session={SessionId}, Error={Error}", sessionId, result.Error);
        return null;
    }

    private async Task<bool?> FindIsMaleAsync(StorefrontWidget widget, StorefrontCatalogProductModel product, StorefrontTryOnInput input, CancellationToken cancellationToken)
        => input.Gender switch
        {
            SizeGenders.Male => true,
            SizeGenders.Female => false,
            _ => await sizeAdviceService.FindIsMaleAsync(widget, product.Name, product.Category, cancellationToken),
        };

    /// <summary>Sohbet başına harcama sınırı dolduysa görsel de üretilmez (görselin maliyeti sohbete sayılır).</summary>
    private async Task<bool> IsChatCostLimitReachedAsync(StorefrontWidget widget, StorefrontChatSession session, CancellationToken cancellationToken)
        => widget.MaxAiCostPerChat is { } limit
            && await aiRequestLogService.GetRecordLocalCostAsync(widget.CompanyId, session.Id, cancellationToken) >= limit;

    /// <summary>Ayakkabı, aksesuar ve çocuk ürününde görsel üretilmez: boy ve kiloya göre duruşu gösterilecek bir giysi değildir.</summary>
    private static void EnsureWearable(StorefrontCatalogProductModel product)
    {
        if (!IsWearable(product.Name, product.Category))
            throw StorefrontErrors.TryOnProductUnsupported;
    }

    private static bool IsWearable(string productName, string? productCategory)
        => GarmentType.Of(productName, productCategory) != GarmentKind.Unsupported;

    private static void Complete(StorefrontTryOnImage record, byte status, string? url)
    {
        var now = DateTime.UtcNow;
        record.StatusCode = status;
        record.ImageUrl = url;
        record.CompletedDate = now;
        record.UpdatedDate = now;
    }
}
