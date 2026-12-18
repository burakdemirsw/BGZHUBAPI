using System;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Application.DTOs.Billing;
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
    IStorefrontRepository<StorefrontTryOnImage> imageRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontRepository<StorefrontChatMessage> messageRepository,
    IStorefrontChatPhotoService photoService,
    IOptions<StorefrontChatOptions> chatOptions,
    IStorefrontTryOnQueue queue,
    IHttpClientFactory httpClientFactory,
    IFileUploadService fileUploadService,
    StorefrontTryOnGenerator generator,
    StorefrontAssistantMessageWriter messageWriter,
    ILogger<StorefrontTryOnService> logger) : IStorefrontTryOnService
{
    /// <summary>
    /// DI'da yalnız internetteki adreslere bağlanan işleyiciyle kaydedilir (StorefrontPublicHttpHandler): adres sitenin ürün görseli
    /// ya da (dosya deposundan okunamazsa) ziyaretçinin fotoğrafıdır.
    /// </summary>
    public const string HttpClientName = "StorefrontTryOnImages";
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

    /// <inheritdoc />
    public Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
        => imageService.IsAvailableAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<bool> IsEnabledAsync(StorefrontWidget widget, CancellationToken cancellationToken = default)
        => widget.IsTryOnEnabled && await imageService.IsAvailableAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<bool> CanOfferAsync(StorefrontWidget widget, string productName, string? productCategory, CancellationToken cancellationToken = default)
        => StorefrontTryOnGenerator.IsWearable(productName, productCategory)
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
    public Task<StorefrontTryOnFormCard> CreateFormAsync(
        StorefrontWidget widget,
        StorefrontChatSession session,
        StorefrontCatalogProductModel product,
        StorefrontTryOnInput input,
        CancellationToken cancellationToken = default)
        => CreateFormAsync(widget, (Guid?)session.Id, product, input, cancellationToken);

    /// <summary>Formu kurar; sessionId yoksa (pencere, oturum açılmadan) sohbetteki fotoğraf seçili gelmez.</summary>
    private async Task<StorefrontTryOnFormCard> CreateFormAsync(
        StorefrontWidget widget, Guid? sessionId, StorefrontCatalogProductModel product, StorefrontTryOnInput input, CancellationToken cancellationToken)
    {
        EnsureWearable(product);
        var allowsPhoto = StorefrontTryOnRules.AllowsVisitorPhoto(product.Name, product.Category);
        // Görsel yalnız fotoğrafta hazırlanıyorsa fotoğrafa uygulanmayan üründe (iç giyim, mayo) görsel hiç hazırlanmaz.
        if (widget.IsTryOnPhotoRequired && !allowsPhoto)
            throw StorefrontErrors.TryOnProductUnsupported;

        var isMale = await generator.FindIsMaleAsync(widget, product, input, cancellationToken);
        var sizes = StorefrontTryOnRules.SizesOf(product.ActiveVariants.Select(v => v.Label), isMale ?? false);
        var normalized = StorefrontTryOnRules.Normalize(input, sizes);
        var photoUrl = allowsPhoto && sessionId is { } id ? await FindVisitorPhotoAsync(id, cancellationToken) : null;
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
        if (request.IsProductPage && widget.IsTryOnContactRequired)
            StorefrontPhoneRequestRules.EnsureContact(session);

        var productId = request.ProductId?.Trim();
        var product = string.IsNullOrEmpty(productId) ? null : await productService.GetProductAsync(widget, productId, cancellationToken);
        if (product is not { IsActive: true })
            throw StorefrontErrors.ProductNotFound;
        if (request.IsProductPage)
            return await StartFromPageAsync(widget, session, product, cancellationToken);

        var (card, photoMessage) = await QueueAsync(widget, session, product, request.TryOn ?? new StorefrontTryOnInput(), inChat: true, cancellationToken);
        return new StorefrontActionResult(PendingText, card, photoMessage);
    }

    /// <summary>
    /// Formdan gelen bilgileri doğrular, görseli sıraya alır ve "hazırlanıyor" kartını döner. inChat: sohbetteki form; formdan seçilen
    /// fotoğraf sohbete ziyaretçinin mesajı olarak yazılır (photoMessage), sonuç da sohbete gelir. Penceredeyse ikisi de yazılmaz.
    /// </summary>
    private async Task<(StorefrontTryOnImageCard Card, StorefrontChatMessage? PhotoMessage)> QueueAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCatalogProductModel product, StorefrontTryOnInput requested,
        bool inChat, CancellationToken cancellationToken)
    {
        var form = await CreateFormAsync(widget, session, product, requested, cancellationToken);
        var input = StorefrontTryOnRules.Normalize(requested, form.Sizes);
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
            // Temsilci görselin hangi fotoğrafta hazırlandığını görür, sonraki formda bu fotoğraf seçili gelir. Penceredeki
            // fotoğraf sohbete yazılmaz.
            if (inChat)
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

        if (!queue.TryEnqueue(new StorefrontTryOnJob(record.Id, session.Id, product.ExternalProductId, input, photoUrl, inChat)))
        {
            logger.LogWarning("Storefront tahmini görsel sırası dolu. Session={SessionId}", session.Id);
            Complete(record, StorefrontCodes.TryOnStatuses.Failed, null);
            await imageRepository.SaveChangesAsync();
            throw StorefrontErrors.TryOnUnavailable;
        }

        return (new StorefrontTryOnImageCard(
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

    /// <inheritdoc />
    public async Task<StorefrontTryOnFormCard> FindPageFormAsync(
        StorefrontWidget widget, StorefrontChatSession? session, string? productId, CancellationToken cancellationToken = default)
    {
        await EnsurePageAvailableAsync(widget, session, cancellationToken);
        var product = await FindPageProductAsync(widget, productId, cancellationToken);
        // Sınır dolduysa form hiç gösterilmez (ziyaretçi boşuna fotoğraf seçmesin).
        if (await CountTodayAsync(widget.CompanyId, cancellationToken) >= widget.TryOnDailyLimit)
            throw StorefrontErrors.TryOnDailyLimitReached;
        return await CreateFormAsync(widget, session?.Id, product, new StorefrontTryOnInput(), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<StorefrontTryOnImageCard> CreatePageAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? productId, StorefrontTryOnInput input,
        CancellationToken cancellationToken = default)
    {
        await EnsurePageAvailableAsync(widget, session, cancellationToken);
        if (widget.IsTryOnContactRequired)
            StorefrontPhoneRequestRules.EnsureContact(session);
        var product = await FindPageProductAsync(widget, productId, cancellationToken);
        return (await QueueAsync(widget, session, product, input, inChat: false, cancellationToken)).Card;
    }

    /// <inheritdoc />
    public async Task<StorefrontTryOnImageCard?> FindPageImageAsync(
        StorefrontWidget widget, StorefrontChatSession session, Guid jobId, CancellationToken cancellationToken = default)
    {
        var record = await imageRepository
            .GetWhere(i => i.Id == jobId && i.SessionId == session.Id && i.WidgetId == widget.Id, tracking: false)
            .Select(i => new { i.Id, i.StatusCode, i.ExternalProductId, i.ImageUrl, i.CreatedDate })
            .FirstOrDefaultAsync(cancellationToken);
        if (record is null)
            return null;

        var expiresAt = record.CreatedDate + StorefrontTryOnRules.PendingLifetime;
        var status = record.StatusCode switch
        {
            StorefrontCodes.TryOnStatuses.Ready => StorefrontCodes.TryOnCardStatuses.Ready,
            // API yeniden açıldıysa iş yarıda kalmıştır.
            StorefrontCodes.TryOnStatuses.Pending when expiresAt > DateTime.UtcNow => StorefrontCodes.TryOnCardStatuses.Pending,
            _ => StorefrontCodes.TryOnCardStatuses.Failed,
        };
        return new StorefrontTryOnImageCard(record.Id, status, record.ExternalProductId, string.Empty, null,
            status == StorefrontCodes.TryOnCardStatuses.Ready ? record.ImageUrl : null, null, null, null, expiresAt);
    }

    /// <summary>
    /// Pencerede görsel yalnız düğme açıkken, kredi varken ve sohbetin harcama sınırı dolmamışken hazırlanır; değilse STOREFRONT_202.
    /// </summary>
    private async Task EnsurePageAvailableAsync(StorefrontWidget widget, StorefrontChatSession? session, CancellationToken cancellationToken)
    {
        if (!widget.IsTryOnPageButtonEnabled
            || !await IsEnabledAsync(widget, cancellationToken)
            || !await aiCreditService.HasCreditAsync(widget.CompanyId, AppCodes.StorefrontAssistant, cancellationToken)
            || (session is not null && await IsChatCostLimitReachedAsync(widget, session, cancellationToken)))
            throw StorefrontErrors.TryOnUnavailable;
    }

    /// <summary>Pencerenin ürünü (siteden okunur); bulunamazsa ya da satışta değilse STOREFRONT_107.</summary>
    private async Task<StorefrontCatalogProductModel> FindPageProductAsync(StorefrontWidget widget, string? productId, CancellationToken cancellationToken)
    {
        var id = productId?.Trim();
        var product = string.IsNullOrEmpty(id) ? null : await productService.GetProductAsync(widget, id, cancellationToken);
        return product is { IsActive: true } ? product : throw StorefrontErrors.ProductNotFound;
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
        // Penceredeki görsel sohbete yazılmaz: pencere kaydı yoklayarak alır.
        if (!job.IsInChat)
        {
            await imageRepository.SaveChangesAsync();
            return;
        }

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

            StorefrontTryOnPhoto? photo = null;
            if (job.PhotoUrl is { } photoUrl
                && (photo = await ReadVisitorPhotoAsync(widget.CompanyId, session.Id, photoUrl, timeout.Token)) is null)
            {
                logger.LogWarning("Storefront tahmini görseli için ziyaretçinin fotoğrafı okunamadı. Session={SessionId}", session.Id);
                return (product, null);
            }

            var url = await generator.GenerateAsync(widget, product, job.Input, photo,
                new AiRequestLogContext(widget.CompanyId, Source: AiRequestSources.StorefrontTryOn, SourceRecordId: session.Id), session.Id, timeout.Token);
            return (product, url);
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
    private async Task<StorefrontTryOnPhoto?> ReadVisitorPhotoAsync(Guid companyId, Guid sessionId, string url, CancellationToken cancellationToken)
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

        return data is null ? null : generator.ReadPhoto(data);
    }

    /// <summary>Sohbet başına harcama sınırı dolduysa görsel de üretilmez (görselin maliyeti sohbete sayılır).</summary>
    private async Task<bool> IsChatCostLimitReachedAsync(StorefrontWidget widget, StorefrontChatSession session, CancellationToken cancellationToken)
        => widget.MaxAiCostPerChat is { } limit
            && await aiRequestLogService.GetRecordLocalCostAsync(widget.CompanyId, session.Id, cancellationToken) >= limit;

    /// <summary>Ayakkabı, aksesuar ve çocuk ürününde görsel üretilmez: boy ve kiloya göre duruşu gösterilecek bir giysi değildir.</summary>
    private static void EnsureWearable(StorefrontCatalogProductModel product)
    {
        if (!StorefrontTryOnGenerator.IsWearable(product.Name, product.Category))
            throw StorefrontErrors.TryOnProductUnsupported;
    }

    private static void Complete(StorefrontTryOnImage record, byte status, string? url)
    {
        var now = DateTime.UtcNow;
        record.StatusCode = status;
        record.ImageUrl = url;
        record.CompletedDate = now;
        record.UpdatedDate = now;
    }
}
