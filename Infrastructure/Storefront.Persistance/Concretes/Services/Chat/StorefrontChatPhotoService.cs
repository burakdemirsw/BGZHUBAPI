using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Services;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Chat;

/// <inheritdoc />
public class StorefrontChatPhotoService(
    IImageNormalizer imageNormalizer,
    IFileUploadService fileUploadService,
    IStorefrontImageSearchService imageSearchService,
    IOptions<StorefrontChatOptions> options,
    ILogger<StorefrontChatPhotoService> logger) : IStorefrontChatPhotoService
{
    private const int BytesPerMegabyte = 1024 * 1024;

    private readonly StorefrontChatOptions _options = options.Value;

    /// <inheritdoc />
    public bool IsEnabled => imageSearchService.IsEnabled;

    /// <inheritdoc />
    public StorefrontVisitorPhoto Read(string base64)
    {
        var data = StorefrontBase64.Decode(base64, _options.MaxPhotoBytes, out var isTooLarge);
        if (isTooLarge)
            throw StorefrontErrors.PhotoTooLarge(_options.MaxPhotoBytes / BytesPerMegabyte);
        if (data is null)
            throw StorefrontErrors.PhotoInvalid;

        var jpeg = imageNormalizer.ToJpeg(data, _options.PhotoMaxDimension)
            ?? throw StorefrontErrors.PhotoInvalid;
        return new StorefrontVisitorPhoto(jpeg, null);
    }

    /// <inheritdoc />
    public async Task<string?> StoreAsync(Guid companyId, Guid sessionId, StorefrontVisitorPhoto photo, CancellationToken cancellationToken = default)
    {
        try
        {
            using var stream = new MemoryStream(photo.Jpeg, writable: false);
            var result = await fileUploadService.UploadFileAsync(
                stream, "sohbet-fotografi.jpg", "image/jpeg", companyId, FileUploadCategory.Conversation, sessionId, cancellationToken);
            if (result.Success && !string.IsNullOrWhiteSpace(result.Url))
                return result.Url;

            logger.LogWarning("Storefront sohbet fotoğrafı saklanamadı. Session={SessionId}, Error={Error}", sessionId, result.Error);
            return null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Dosya deposu çalışmıyorsa ziyaretçi yine cevap alır: arama fotoğrafın kendisiyle yapılır, yalnız görüntüsü saklanmaz.
            logger.LogWarning(ex, "Storefront sohbet fotoğrafı saklanamadı. Session={SessionId}", sessionId);
            return null;
        }
    }
}
