using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.SiteKnowledge;
using Storefront.Application.Services;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.SiteKnowledge;

/// <inheritdoc />
public sealed partial class StorefrontSiteReader(
    IHttpClientFactory httpClientFactory,
    ILogger<StorefrontSiteReader> logger) : IStorefrontSiteReader
{
    /// <summary>DI'da yalnız internetteki adreslere bağlanan işleyiciyle kaydedilir (StorefrontPublicHttpHandler).</summary>
    public const string HttpClientName = "storefront-site-reader";

    private const int MaxParallelRequests = 6;
    private const int MaxPageBytes = 2 * 1024 * 1024;
    /// <summary>Okunan alt site haritası (yazı sayfalarınınki) ve robots.txt'te yazan site haritası.</summary>
    private const int MaxSitemaps = 3;
    private const int MaxPageLength = 12_000;
    /// <summary>Ana sayfanın başı ve sonu (iletişim bilgileri) alınır; ortası ürün listesidir.</summary>
    private const int MaxHomeLength = 6_000;
    /// <summary>Bundan kısa metin sayfanın yalnız başlığıdır.</summary>
    private const int MinPageLength = 40;
    /// <summary>Yavaş sitede süre dolunca o ana kadar okunan sayfalarla devam edilir.</summary>
    private static readonly TimeSpan MaxDuration = TimeSpan.FromSeconds(45);
    private static readonly string[] HtmlTypes = ["text/html", "application/xhtml+xml"];
    private static readonly string[] XmlTypes = ["text/xml", "application/xml"];
    private static readonly string[] TextTypes = ["text/plain"];

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontSitePage>> ReadAsync(Uri address, string assistantMode, CancellationToken cancellationToken = default)
    {
        var profile = StorefrontSiteReadProfile.For(assistantMode);
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(MaxDuration);

        var start = await OpenPageAsync(address, budget.Token);
        if (start is null && StorefrontSiteAddress.WithWww(address) is { } withWww)
            start = await OpenPageAsync(withWww, budget.Token);
        cancellationToken.ThrowIfCancellationRequested();
        if (start is null)
            throw StorefrontErrors.KnowledgeSiteUnreachable(address.Host);

        var root = new Uri(start.Url, "/");
        var isStartHome = IsHome(start);
        var home = isStartHome ? start : await OpenPageAsync(root, budget.Token);

        var links = start.Links.Concat(home?.Links ?? []).Concat(await ReadSitemapLinksAsync(root, budget.Token));
        var startKey = StorefrontSiteAddress.PageKey(start.Url);
        var addresses = StorefrontSitePageRules.Select(start.Url, links, profile.IsStore)
            .Where(u => StorefrontSiteAddress.PageKey(u) != startKey)
            .Take(profile.MaxPages)
            .ToList();
        var infoPages = await OpenPagesAsync(addresses, budget.Token);
        cancellationToken.ThrowIfCancellationRequested();

        // Olmayan sayfa çoğu sitede ana sayfaya yönlenir; yönlendirmeden sonraki adrese göre tekilleşir.
        var pages = (isStartHome ? infoPages : infoPages.Prepend(start))
            .Where(p => !IsHome(p))
            .DistinctBy(p => StorefrontSiteAddress.PageKey(p.Url))
            .ToList();
        return Compose(home, pages);
    }

    /// <summary>
    /// Bütün sayfalarda yinelenen üst ve alt bölüm yalnız ana sayfanın metninde kalır; bilgi sayfalarında kendi metinleri.
    /// </summary>
    private static List<StorefrontSitePage> Compose(StorefrontParsedPage? home, IReadOnlyList<StorefrontParsedPage> pages)
    {
        var layout = (home?.Lines ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var result = pages
            .Select(p => ToPage(p, StorefrontAiJson.Truncate(string.Join('\n', p.Lines.Where(l => !layout.Contains(l))), MaxPageLength)))
            .ToList();
        if (home is not null)
            result.Add(ToPage(home, CutMiddle(string.Join('\n', home.Lines.Distinct()), MaxHomeLength)));
        return result.Where(p => p.Text.Length >= MinPageLength).ToList();
    }

    private static StorefrontSitePage ToPage(StorefrontParsedPage page, string text) => new(page.Title, page.Url.AbsoluteUri, text);

    private static string CutMiddle(string text, int maxLength)
        => text.Length <= maxLength ? text : $"{text[..(maxLength / 2)]}\n…\n{text[^(maxLength / 2)..]}";

    private static bool IsHome(StorefrontParsedPage page) => StorefrontSiteAddress.PageKey(page.Url).Length == 0;

    /// <summary>Sırayı korur; açılamayan sayfa atlanır.</summary>
    private async Task<List<StorefrontParsedPage>> OpenPagesAsync(IReadOnlyList<Uri> addresses, CancellationToken cancellationToken)
    {
        using var gate = new SemaphoreSlim(MaxParallelRequests);
        var pages = await Task.WhenAll(addresses.Select(async address =>
        {
            await gate.WaitAsync(CancellationToken.None);
            try
            {
                return await OpenPageAsync(address, cancellationToken);
            }
            finally
            {
                gate.Release();
            }
        }));
        return pages.OfType<StorefrontParsedPage>().ToList();
    }

    /// <summary>
    /// Menüde bağlantısı olmayan bilgi sayfaları için site haritası; okunamazsa boş döner. /sitemap.xml yoksa robots.txt'te yazan
    /// harita, o da yoksa /sitemap_index.xml (WordPress) denenir.
    /// </summary>
    private async Task<IReadOnlyList<StorefrontSiteLink>> ReadSitemapLinksAsync(Uri root, CancellationToken cancellationToken)
    {
        var sitemap = await ReadSitemapAsync(new Uri(root, "/sitemap.xml"), cancellationToken);
        if (sitemap.Count == 0)
        {
            var fallbacks = (await ReadRobotsSitemapsAsync(root, cancellationToken)).Append(new Uri(root, "/sitemap_index.xml"));
            foreach (var fallback in fallbacks.Take(MaxSitemaps))
            {
                sitemap = await ReadSitemapAsync(fallback, cancellationToken);
                if (sitemap.Count > 0)
                    break;
            }
        }

        var children = sitemap
            .Where(l => ContentSitemapRegex().IsMatch(l.Url.AbsolutePath) && StorefrontSiteAddress.IsSameSite(root, l.Url))
            .Take(MaxSitemaps)
            .ToList();

        var links = new List<StorefrontSiteLink>(sitemap);
        foreach (var child in children)
            links.AddRange(await ReadSitemapAsync(child.Url, cancellationToken));
        return links;
    }

    /// <summary>robots.txt'teki "Sitemap:" satırları; yalnız aynı sitenin adresleri.</summary>
    private async Task<IReadOnlyList<Uri>> ReadRobotsSitemapsAsync(Uri root, CancellationToken cancellationToken)
    {
        if (await DownloadAsync(new Uri(root, "/robots.txt"), TextTypes, cancellationToken) is not { } file)
            return [];
        return RobotsSitemapRegex().Matches(file.Text)
            .Select(m => Uri.TryCreate(m.Groups[1].Value.Trim(), UriKind.Absolute, out var url) ? url : null)
            .OfType<Uri>()
            .Where(u => StorefrontSiteAddress.IsSameSite(root, u))
            .ToList();
    }

    private async Task<List<StorefrontSiteLink>> ReadSitemapAsync(Uri address, CancellationToken cancellationToken)
    {
        if (await DownloadAsync(address, XmlTypes, cancellationToken) is not { } file)
            return [];
        return LocationRegex().Matches(file.Text)
            .Select(m => Uri.TryCreate(WebUtility.HtmlDecode(m.Groups[1].Value.Trim()), UriKind.Absolute, out var url) ? new StorefrontSiteLink(url, string.Empty) : null)
            .OfType<StorefrontSiteLink>()
            .ToList();
    }

    private async Task<StorefrontParsedPage?> OpenPageAsync(Uri address, CancellationToken cancellationToken)
    {
        if (await DownloadAsync(address, HtmlTypes, cancellationToken) is not { } file)
            return null;
        try
        {
            return StorefrontSitePageParser.Parse(file.Url, file.Text);
        }
        catch (RegexMatchTimeoutException)
        {
            logger.LogInformation("Site sayfası çözülemedi. Url={Url}", address);
            return null;
        }
    }

    /// <summary>Url: yönlendirmeden sonraki adres. Açılamayan ya da istenen türde olmayan adreste null.</summary>
    private async Task<(Uri Url, string Text)?> DownloadAsync(Uri address, string[] mediaTypes, CancellationToken cancellationToken)
    {
        try
        {
            var client = httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode || !mediaTypes.Contains(response.Content.Headers.ContentType?.MediaType, StringComparer.OrdinalIgnoreCase))
                return null;
            return (response.RequestMessage?.RequestUri ?? address, await StorefrontHttpText.ReadAsync(response.Content, MaxPageBytes, cancellationToken));
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException)
        {
            logger.LogInformation("Site sayfası okunamadı. Url={Url}, Error={Error}", address, ex.Message);
            return null;
        }
    }

    [GeneratedRegex(@"<loc>\s*(?:<!\[CDATA\[)?([^<\]]+)", RegexOptions.IgnoreCase)]
    private static partial Regex LocationRegex();

    [GeneratedRegex(@"^\s*sitemap\s*:\s*(\S+)", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex RobotsSitemapRegex();

    /// <summary>
    /// Site haritasının yazı sayfalarını listeleyen bölümü (Ticimax: sitemap/contents/0.xml; WordPress: page-sitemap.xml,
    /// wp-sitemap-posts-page-1.xml; Wix: pages-sitemap.xml).
    /// </summary>
    [GeneratedRegex(@"(?:content|page|sayfa|icerik|static|polic)[^/]*(?:/[^/]*)?\.xml$", RegexOptions.IgnoreCase)]
    private static partial Regex ContentSitemapRegex();
}
