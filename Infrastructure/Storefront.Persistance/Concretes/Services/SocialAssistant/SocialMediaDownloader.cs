using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Müşterinin gönderdiği fotoğrafı / sesli mesajı kanalın adresinden indirir. Yalnız internetteki adreslere bağlanılır; sınırı
/// aşan ya da indirilemeyen dosyada null döner (cevap dosyasız üretilir).
/// </summary>
internal sealed class SocialMediaDownloader(
    IHttpClientFactory httpClientFactory,
    IStorefrontChatPhotoService photoService,
    IOptions<StorefrontChatOptions> options,
    ILogger<SocialMediaDownloader> logger)
{
    public const string HttpClientName = "social-assistant-media";

    /// <summary>Müşterinin fotoğrafı JPEG olarak (Web Sitesi AI Asistanı'nın fotoğraf sınırı ve temizliğiyle); okunamazsa null.</summary>
    public async Task<byte[]?> ReadPhotoAsync(string? url, CancellationToken cancellationToken)
    {
        var bytes = await DownloadAsync(url, options.Value.MaxPhotoBytes, cancellationToken);
        if (bytes is null)
            return null;

        try
        {
            return photoService.Read(Convert.ToBase64String(bytes)).Jpeg;
        }
        catch (AppException ex)
        {
            logger.LogInformation(ex, "Müşterinin fotoğrafı okunamadı.");
            return null;
        }
    }

    public async Task<byte[]?> DownloadAsync(string? url, int maxBytes, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            return null;

        try
        {
            var client = httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > maxBytes)
                return null;

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
            {
                if (buffer.Length + read > maxBytes)
                    return null;
                buffer.Write(chunk, 0, read);
            }
            return buffer.ToArray();
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Sosyal medya dosyası indirilemedi. Host={Host}", uri.Host);
            return null;
        }
    }
}
