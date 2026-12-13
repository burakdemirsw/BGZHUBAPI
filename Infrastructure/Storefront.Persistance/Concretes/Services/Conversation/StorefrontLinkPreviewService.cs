using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Conversation;

/// <inheritdoc />
public sealed partial class StorefrontLinkPreviewService(
    IHttpClientFactory httpClientFactory,
    IMemoryCache cache,
    ILogger<StorefrontLinkPreviewService> logger) : IStorefrontLinkPreviewService
{
    /// <summary>DI'da yalnız internetteki adreslere bağlanan işleyiciyle kaydedilir (StorefrontPublicHttpHandler).</summary>
    public const string HttpClientName = "storefront-link-preview";

    private const string CacheKeyPrefix = "storefront-link-preview:";
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromHours(6);
    /// <summary>Açılamayan sayfa kısa süre hatırlanır; her ekran açılışında yeniden denenmez.</summary>
    private static readonly TimeSpan FailureCacheLifetime = TimeSpan.FromMinutes(10);
    /// <summary>Başlık bilgileri sayfanın başındadır; bundan fazlası okunmaz.</summary>
    private const int MaxHtmlBytes = 256 * 1024;
    private const int MaxUrlLength = 2000;
    private const int MaxTitleLength = 150;
    private const int MaxDescriptionLength = 250;

    /// <inheritdoc />
    public async Task<StorefrontLinkPreviewResponse?> GetAsync(string? text, CancellationToken cancellationToken = default)
    {
        if (FindUrl(text) is not { } uri)
            return null;

        var key = CacheKeyPrefix + uri.AbsoluteUri;
        if (cache.TryGetValue(key, out StorefrontLinkPreviewResponse? cached))
            return cached;

        var preview = await ReadAsync(uri, cancellationToken);
        cache.Set(key, preview, preview is null ? FailureCacheLifetime : CacheLifetime);
        return preview;
    }

    /// <summary>Metindeki ilk bağlantı; sonundaki noktalama cümleye aittir.</summary>
    private static Uri? FindUrl(string? text)
    {
        var match = UrlPattern().Match(text ?? string.Empty);
        if (!match.Success || match.Length > MaxUrlLength)
            return null;
        return Uri.TryCreate(match.Value.TrimEnd('.', ',', ';', ':', '!', '?', ')', ']', '*', '_', '~', '"', '\''), UriKind.Absolute, out var uri)
            && uri.Scheme is "http" or "https" && string.IsNullOrEmpty(uri.UserInfo)
                ? uri
                : null;
    }

    private async Task<StorefrontLinkPreviewResponse?> ReadAsync(Uri uri, CancellationToken cancellationToken)
    {
        try
        {
            var client = httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType is not ("text/html" or "application/xhtml+xml"))
                return null;

            var html = await ReadHeadAsync(response.Content, cancellationToken);
            // Yönlendirmeden sonraki adres: göreli görsel adresi ona göre çözülür
            return Parse(uri, response.RequestMessage?.RequestUri ?? uri, html);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("Bağlantı önizlemesi okunamadı. Host={Host}, Error={Error}", uri.Host, ex.Message);
            return null;
        }
    }

    private static async Task<string> ReadHeadAsync(HttpContent content, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        var buffer = new byte[MaxHtmlBytes];
        var length = await stream.ReadAtLeastAsync(buffer, MaxHtmlBytes, throwOnEndOfStream: false, cancellationToken);
        return GetEncoding(content.Headers.ContentType?.CharSet).GetString(buffer, 0, length);
    }

    private static Encoding GetEncoding(string? charset)
    {
        try
        {
            return string.IsNullOrWhiteSpace(charset) ? Encoding.UTF8 : Encoding.GetEncoding(charset.Trim('"'));
        }
        catch (ArgumentException)
        {
            return Encoding.UTF8;
        }
    }

    private static StorefrontLinkPreviewResponse? Parse(Uri url, Uri pageUrl, string html)
    {
        string? ogTitle = null, ogDescription = null, description = null, image = null, siteName = null;
        foreach (Match tag in MetaPattern().Matches(html))
        {
            var name = Attribute(tag.Value, NamePattern())?.ToLowerInvariant();
            var value = Attribute(tag.Value, ContentPattern());
            if (name is null || string.IsNullOrWhiteSpace(value))
                continue;
            switch (name)
            {
                case "og:title": ogTitle ??= value; break;
                case "og:description": ogDescription ??= value; break;
                case "description": description ??= value; break;
                case "og:image" or "og:image:secure_url" or "twitter:image": image ??= value; break;
                case "og:site_name": siteName ??= value; break;
            }
        }

        var title = Clean(ogTitle ?? TitlePattern().Match(html).Groups[1].Value, MaxTitleLength);
        if (title is null)
            return null;

        return new StorefrontLinkPreviewResponse(
            url.AbsoluteUri,
            title,
            Clean(ogDescription ?? description, MaxDescriptionLength),
            // Güvenli sayfada http görseli tarayıcı göstermez
            Uri.TryCreate(pageUrl, WebUtility.HtmlDecode(image ?? string.Empty).Trim(), out var imageUrl) && image is not null && imageUrl.Scheme == "https"
                ? imageUrl.AbsoluteUri
                : null,
            Clean(siteName, MaxTitleLength) ?? (pageUrl.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? pageUrl.Host[4..] : pageUrl.Host));
    }

    private static string? Attribute(string tag, Regex pattern)
    {
        var match = pattern.Match(tag);
        return match.Success ? match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value : null;
    }

    private static string? Clean(string? value, int maxLength)
    {
        var text = Whitespace().Replace(WebUtility.HtmlDecode(value ?? string.Empty), " ").Trim();
        if (text.Length == 0)
            return null;
        return text.Length <= maxLength ? text : text[..(maxLength - 1)] + "…";
    }

    [GeneratedRegex(@"https?://[^\s<>""]+", RegexOptions.IgnoreCase)]
    private static partial Regex UrlPattern();

    [GeneratedRegex(@"<meta\s[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex MetaPattern();

    [GeneratedRegex(@"\s(?:property|name)\s*=\s*(?:""([^""]*)""|'([^']*)')", RegexOptions.IgnoreCase)]
    private static partial Regex NamePattern();

    [GeneratedRegex(@"\scontent\s*=\s*(?:""([^""]*)""|'([^']*)')", RegexOptions.IgnoreCase)]
    private static partial Regex ContentPattern();

    [GeneratedRegex(@"<title[^>]*>([^<]*)</title>", RegexOptions.IgnoreCase)]
    private static partial Regex TitlePattern();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
