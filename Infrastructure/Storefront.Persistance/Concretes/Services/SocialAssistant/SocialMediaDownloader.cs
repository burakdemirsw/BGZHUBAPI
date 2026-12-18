using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Müşterinin gönderdiği fotoğrafı / sesli mesajı kanalın adresinden indirir. Yalnız internetteki adreslere bağlanılır; sınırı
/// aşan ya da indirilemeyen dosyada null döner (cevap dosyasız üretilir).
/// </summary>
internal sealed class SocialMediaDownloader(IHttpClientFactory httpClientFactory, ILogger<SocialMediaDownloader> logger)
{
    public const string HttpClientName = "social-assistant-media";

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
