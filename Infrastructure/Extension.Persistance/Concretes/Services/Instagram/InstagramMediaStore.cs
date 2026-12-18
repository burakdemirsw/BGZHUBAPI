using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Extension.Application.DTOs.Instagram;
using Extension.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Extension.Persistance.Concretes.Services.Instagram;

/// <summary>
/// Gelen mesajın eklerini kalıcı yapar. Instagram'ın ek adresleri imzalı ve sürelidir: fotoğraf, GIF, çıkartma, video, ses ve
/// dosya kendi sunucumuza indirilir (Sohbetler ve AI asistan sonra da açabilsin). Hikâyeler Instagram'ın kuralıyla saklanmaz;
/// paylaşılan gönderi / Reels başkasının içeriğidir, o da saklanmaz. Saklanmayan ekin yalnız türüne (fotoğraf / video) bakılır.
/// Yalnız Meta'nın içerik sunucularından indirilir; indirilemeyen ek Instagram'ın adresiyle kalır, mesaj kaybolmaz.
/// </summary>
public sealed class InstagramMediaStore(
    IHttpClientFactory httpClientFactory,
    IFileUploadService fileUploadService,
    IOptionsMonitor<InstagramOptions> options,
    ILogger<InstagramMediaStore> logger)
{
    private const int BytesPerMegabyte = 1024 * 1024;
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(10);
    private static readonly string[] AllowedHostSuffixes = [".fbsbx.com", ".fbcdn.net", ".cdninstagram.com"];

    /// <summary>Eklerin kalıcı hâli; aynı sırayla döner.</summary>
    public async Task<IReadOnlyList<InstagramAttachment>> PrepareAsync(
        Guid companyId, Guid conversationId, IReadOnlyList<InstagramAttachment> attachments, CancellationToken cancellationToken)
    {
        if (attachments.Count == 0)
            return attachments;

        var prepared = new List<InstagramAttachment>(attachments.Count);
        foreach (var attachment in attachments)
            prepared.Add(await PrepareAsync(companyId, conversationId, attachment, cancellationToken));
        return prepared;
    }

    private async Task<InstagramAttachment> PrepareAsync(Guid companyId, Guid conversationId, InstagramAttachment attachment, CancellationToken cancellationToken)
    {
        if (attachment.IsStored || !IsMetaUrl(attachment.Url, out var uri))
            return attachment;

        try
        {
            return InstagramCodes.IsStoredAttachment(attachment.Type)
                ? await StoreAsync(companyId, conversationId, attachment, uri, cancellationToken)
                : attachment.MediaType is null ? attachment with { MediaType = await ProbeMediaTypeAsync(uri, cancellationToken) } : attachment;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Instagram eki indirilemedi; Instagram'ın adresiyle kaldı. Type={Type}, ConversationId={ConversationId}", attachment.Type, conversationId);
            return attachment;
        }
    }

    private async Task<InstagramAttachment> StoreAsync(Guid companyId, Guid conversationId, InstagramAttachment attachment, Uri uri, CancellationToken cancellationToken)
    {
        var maxBytes = (long)Math.Max(1, options.CurrentValue.MaxStoredMediaMegabytes) * BytesPerMegabyte;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(DownloadTimeout);

        using var response = await httpClientFactory.CreateClient().GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > maxBytes)
            return attachment;

        var contentType = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
        using var buffer = new MemoryStream();
        await using (var source = await response.Content.ReadAsStreamAsync(timeout.Token))
        {
            var chunk = new byte[81920];
            int read;
            while ((read = await source.ReadAsync(chunk, timeout.Token)) > 0)
            {
                if (buffer.Length + read > maxBytes)
                    return attachment;
                buffer.Write(chunk, 0, read);
            }
        }
        if (buffer.Length == 0)
            return attachment;

        buffer.Position = 0;
        var result = await fileUploadService.UploadFileAsync(
            buffer, $"instagram-{attachment.Type.Replace('_', '-')}{Extension(contentType)}", contentType, companyId,
            FileUploadCategory.Conversation, conversationId, cancellationToken);
        if (!result.Success || string.IsNullOrWhiteSpace(result.Url))
        {
            logger.LogWarning("Instagram eki saklanamadı. ConversationId={ConversationId}, Error={Error}", conversationId, result.Error);
            return attachment;
        }

        return attachment with { Url = result.Url, IsStored = true, MediaType = MediaTypeOf(contentType) ?? attachment.MediaType };
    }

    /// <summary>Saklanmayan ekin fotoğraf mı video mu olduğu (yalnız başlıkları okunur).</summary>
    private async Task<string?> ProbeMediaTypeAsync(Uri uri, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ProbeTimeout);
        using var response = await httpClientFactory.CreateClient().GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        return response.IsSuccessStatusCode ? MediaTypeOf(response.Content.Headers.ContentType?.MediaType) : null;
    }

    private static string? MediaTypeOf(string? contentType) => contentType switch
    {
        null => null,
        _ when contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) => "image",
        _ when contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase) => "video",
        _ when contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) => "audio",
        _ => null,
    };

    private static string Extension(string contentType) => contentType.ToLowerInvariant() switch
    {
        "image/jpeg" => ".jpg",
        "image/png" => ".png",
        "image/gif" => ".gif",
        "image/webp" => ".webp",
        "video/mp4" => ".mp4",
        "video/quicktime" => ".mov",
        "video/webm" => ".webm",
        "audio/mpeg" => ".mp3",
        "audio/mp4" or "audio/x-m4a" => ".m4a",
        "audio/aac" => ".aac",
        "audio/ogg" => ".ogg",
        "audio/wav" or "audio/x-wav" => ".wav",
        "application/pdf" => ".pdf",
        _ => ".bin",
    };

    /// <summary>Yalnız Meta'nın içerik sunucuları (lookaside.fbsbx.com, *.fbcdn.net, *.cdninstagram.com) ve https.</summary>
    private static bool IsMetaUrl(string? url, out Uri uri)
    {
        uri = null!;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var parsed) || parsed.Scheme != Uri.UriSchemeHttps)
            return false;

        var host = "." + parsed.Host.ToLowerInvariant();
        foreach (var suffix in AllowedHostSuffixes)
        {
            if (host.EndsWith(suffix, StringComparison.Ordinal))
            {
                uri = parsed;
                return true;
            }
        }
        return false;
    }
}
