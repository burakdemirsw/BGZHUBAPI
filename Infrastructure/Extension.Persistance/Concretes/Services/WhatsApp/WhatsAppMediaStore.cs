using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Extension.Application.DTOs.Instagram;
using Extension.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Extension.Persistance.Concretes.Services.WhatsApp;

/// <summary>
/// Gelen mesajın bir eki, bildirimdeki hâliyle: fotoğraf, video, ses, dosya ve çıkartma WhatsApp'ta kimlikle (MediaId) gelir;
/// indirme adresi erişim anahtarı ister. Konum, kişi kartı ve reklam eklerinin medyası yoktur.
/// </summary>
public sealed record WhatsAppIncomingAttachment(WhatsAppAttachment Attachment, string? MediaId = null, string? MimeType = null);

/// <summary>
/// Gelen mesajın medyasını kendi sunucumuza indirir (Sohbetler ve AI asistan sonra da açabilsin; WhatsApp'ın adresi süreli ve
/// anahtarlıdır). Boyu sınırı (appsettings → Instagram:MaxStoredMediaMegabytes) aşan ya da indirilemeyen ek adressiz kalır,
/// mesaj kaybolmaz.
/// </summary>
public sealed class WhatsAppMediaStore(
    WhatsAppGraphClient graphClient,
    IFileUploadService fileUploadService,
    IOptionsMonitor<InstagramOptions> options,
    ILogger<WhatsAppMediaStore> logger)
{
    private const int BytesPerMegabyte = 1024 * 1024;

    /// <summary>Eklerin kalıcı hâli; aynı sırayla döner. accessToken yoksa medya indirilmez.</summary>
    public async Task<IReadOnlyList<WhatsAppAttachment>> PrepareAsync(
        Guid companyId, Guid conversationId, string? accessToken, IReadOnlyList<WhatsAppIncomingAttachment> attachments, CancellationToken cancellationToken)
    {
        var prepared = new List<WhatsAppAttachment>(attachments.Count);
        foreach (var incoming in attachments)
        {
            prepared.Add(incoming.MediaId is { } mediaId && accessToken is not null
                ? await StoreAsync(companyId, conversationId, accessToken, mediaId, incoming, cancellationToken)
                : incoming.Attachment);
        }
        return prepared;
    }

    private async Task<WhatsAppAttachment> StoreAsync(
        Guid companyId, Guid conversationId, string accessToken, string mediaId, WhatsAppIncomingAttachment incoming, CancellationToken cancellationToken)
    {
        var attachment = incoming.Attachment;
        try
        {
            var maxBytes = (long)Math.Max(1, options.CurrentValue.MaxStoredMediaMegabytes) * BytesPerMegabyte;
            var media = await graphClient.GetMediaAsync(accessToken, mediaId, cancellationToken);
            if (media.FileSize > maxBytes)
                return attachment;

            await using var buffer = await graphClient.DownloadMediaAsync(accessToken, media.Url, maxBytes, cancellationToken);
            if (buffer is null)
                return attachment;

            var contentType = ContentTypeOf(media.MimeType ?? incoming.MimeType);
            var result = await fileUploadService.UploadFileAsync(
                buffer, $"whatsapp-{attachment.Type}{Extension(contentType)}", contentType, companyId,
                FileUploadCategory.Conversation, conversationId, cancellationToken);
            if (!result.Success || string.IsNullOrWhiteSpace(result.Url))
            {
                logger.LogWarning("WhatsApp eki saklanamadı. ConversationId={ConversationId}, Error={Error}", conversationId, result.Error);
                return attachment;
            }

            return attachment with { Url = result.Url, MediaType = MediaTypeOf(contentType) ?? attachment.MediaType };
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "WhatsApp eki indirilemedi. Type={Type}, ConversationId={ConversationId}", attachment.Type, conversationId);
            return attachment;
        }
    }

    /// <summary>WhatsApp sesli mesajı "audio/ogg; codecs=opus" gibi parametreyle verir; yalnız tür alınır.</summary>
    private static string ContentTypeOf(string? mimeType)
    {
        var value = mimeType?.Split(';')[0].Trim().ToLowerInvariant();
        return string.IsNullOrEmpty(value) ? "application/octet-stream" : value;
    }

    private static string? MediaTypeOf(string contentType) => contentType switch
    {
        _ when contentType.StartsWith("image/", StringComparison.Ordinal) => "image",
        _ when contentType.StartsWith("video/", StringComparison.Ordinal) => "video",
        _ when contentType.StartsWith("audio/", StringComparison.Ordinal) => "audio",
        _ => null,
    };

    private static string Extension(string contentType) => contentType switch
    {
        "image/jpeg" => ".jpg",
        "image/png" => ".png",
        "image/webp" => ".webp",
        "video/mp4" => ".mp4",
        "video/3gpp" => ".3gp",
        "audio/ogg" => ".ogg",
        "audio/mpeg" => ".mp3",
        "audio/mp4" => ".m4a",
        "audio/aac" => ".aac",
        "audio/amr" => ".amr",
        "application/pdf" => ".pdf",
        "text/plain" => ".txt",
        "application/msword" => ".doc",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document" => ".docx",
        "application/vnd.ms-excel" => ".xls",
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" => ".xlsx",
        "application/vnd.ms-powerpoint" => ".ppt",
        "application/vnd.openxmlformats-officedocument.presentationml.presentation" => ".pptx",
        _ => ".bin",
    };
}
