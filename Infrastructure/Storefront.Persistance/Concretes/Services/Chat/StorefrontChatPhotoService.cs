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

namespace Storefront.Persistance.Concretes.Services.Chat;

/// <inheritdoc />
public class StorefrontChatPhotoService(
    IImageNormalizer imageNormalizer,
    IFileUploadService fileUploadService,
    IStorefrontImageSearchService imageSearchService,
    IOptions<StorefrontChatOptions> options,
    ILogger<StorefrontChatPhotoService> logger) : IStorefrontChatPhotoService
{
    private const string DataUriMarker = "base64,";
    private const int BytesPerMegabyte = 1024 * 1024;

    private readonly StorefrontChatOptions _options = options.Value;

    /// <inheritdoc />
    public bool IsEnabled => imageSearchService.IsEnabled;

    /// <inheritdoc />
    public StorefrontVisitorPhoto Read(string base64)
    {
        // Tarayıcı "data:image/jpeg;base64,..." biçiminde de gönderebilir.
        var text = base64.AsSpan().Trim();
        var marker = text.IndexOf(DataUriMarker, StringComparison.OrdinalIgnoreCase);
        if (marker >= 0)
            text = text[(marker + DataUriMarker.Length)..];

        // Çözmeden önce boyut: base64'te her 4 karakter 3 bayttır.
        if ((long)text.Length * 3 / 4 > _options.MaxPhotoBytes)
            throw StorefrontErrors.PhotoTooLarge(_options.MaxPhotoBytes / BytesPerMegabyte);

        var data = new byte[text.Length * 3 / 4 + 3];
        if (!Convert.TryFromBase64Chars(text, data, out var length) || length == 0)
            throw StorefrontErrors.PhotoInvalid;

        var jpeg = imageNormalizer.ToJpeg(data.AsSpan(0, length).ToArray(), _options.PhotoMaxDimension)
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
