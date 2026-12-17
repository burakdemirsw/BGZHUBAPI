using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Checkout;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Order;

/// <inheritdoc />
/// <remarks>
/// Sepetler her sayfa ve aramada siteye yeniden sorulmaz: seçilen aralığın okuması birkaç dakika önbellekte durur, arama ve
/// sayfalama onun üzerinde yapılır. Fresh istenince (başlıktaki Yenile) siteden yeniden okunur.
/// </remarks>
public class StorefrontSiteCartPanelService(
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontRepository<StorefrontCatalogProduct> catalogRepository,
    StorefrontOrderGatewayResolver gatewayResolver,
    IMemoryCache cache,
    ILogger<StorefrontSiteCartPanelService> logger) : IStorefrontSiteCartPanelService
{
    private const int MaxPageSize = 100;
    private const int DefaultDays = 7;
    private const int MaxDays = 31;
    private const string DefaultCurrency = "TRY";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(3);
    private static readonly CompareInfo TurkishCompare = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;

    /// <summary>Seçilen aralığın siteden okunan sepetleri.</summary>
    private sealed record Snapshot(IReadOnlyList<StorefrontSiteCartListItemResponse> Items, bool IsTruncated, DateTime ReadDate);

    /// <summary>Sepetlerin okunduğu site: widget'ın bağlı eklentisi ve sepet okuyabilen uyarlayıcısı.</summary>
    private sealed record Source(Guid CompanyExtensionId, string Code, IStorefrontSiteCartGateway Gateway);

    /// <inheritdoc />
    public async Task<StorefrontSiteCartListResponse> GetListAsync(Guid userId, StorefrontSiteCartListRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;
        var (from, to) = ResolveRange(request.StartDate, request.EndDate);
        var platforms = SupportedPlatforms();

        if (await FindSourceAsync(companyId, cancellationToken) is not { } source)
            return new StorefrontSiteCartListResponse(false, platforms, [], 0, new StorefrontSiteCartCountsResponse(0, 0, 0), false, null);

        var snapshot = await ReadAsync(companyId, source, from, to, request.Fresh, cancellationToken);
        var search = StorefrontPanelSearch.Parse(request.Search);
        var matched = search is null ? snapshot.Items : snapshot.Items.Where(c => Matches(c, search.Term)).ToList();
        var counts = new StorefrontSiteCartCountsResponse(matched.Count, matched.Count(c => c.IsMember), matched.Count(c => !c.IsMember));

        var owned = (request.Owner?.Trim().ToLowerInvariant() switch
        {
            StorefrontSiteCartOwners.Member => matched.Where(c => c.IsMember),
            StorefrontSiteCartOwners.Guest => matched.Where(c => !c.IsMember),
            _ => matched,
        }).ToList();
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);
        var page = Math.Max(1, request.Page);
        var items = owned.Skip((page - 1) * pageSize).Take(pageSize).ToList();

        return new StorefrontSiteCartListResponse(true, platforms, items, owned.Count, counts, snapshot.IsTruncated, snapshot.ReadDate);
    }

    /// <summary>Türkiye günleri: boşsa son 7 gün; bitiş günü dahildir. Dönen aralığın sonu hariçtir (bitişin ertesi günü).</summary>
    private static (DateTime From, DateTime To) ResolveRange(DateTime? startDate, DateTime? endDate)
    {
        var end = endDate?.Date ?? StorefrontPanelPeriod.Today(DateTime.UtcNow);
        var start = startDate?.Date ?? end.AddDays(1 - DefaultDays);
        if (start > end || (end - start).TotalDays >= MaxDays)
            throw StorefrontErrors.SiteCartRangeInvalid(MaxDays);
        return (start, end.AddDays(1));
    }

    private IReadOnlyList<string> SupportedPlatforms()
        => StorefrontCodes.SourceProviders.Supported
            .Where(code => gatewayResolver.Find(code) is IStorefrontSiteCartGateway)
            .Select(StorefrontCodes.SourceProviders.NameOf)
            .ToList();

    /// <summary>Şirketin widget'larından açık eklentisi sepet okuyabilen ilki; yoksa null.</summary>
    private async Task<Source?> FindSourceAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var extensionIds = await widgetRepository
            .GetWhere(w => w.CompanyId == companyId, tracking: false)
            .OrderBy(w => w.CreatedDate)
            .Select(w => w.CompanyExtensionId)
            .ToListAsync(cancellationToken);

        foreach (var extensionId in extensionIds.Distinct())
        {
            if (await referenceRepository.GetEnabledExtensionAsync(extensionId, cancellationToken) is { } extension
                && gatewayResolver.Find(extension.Code) is IStorefrontSiteCartGateway gateway)
                return new Source(extensionId, extension.Code, gateway);
        }

        return null;
    }

    private async Task<Snapshot> ReadAsync(Guid companyId, Source source, DateTime from, DateTime to, bool fresh, CancellationToken cancellationToken)
    {
        var key = $"storefront:site-carts:{companyId:N}:{source.CompanyExtensionId:N}:{from:yyyyMMdd}:{to:yyyyMMdd}";
        if (!fresh && cache.TryGetValue(key, out Snapshot? cached) && cached is not null)
            return cached;

        StorefrontGatewaySiteCartPage page;
        try
        {
            page = await source.Gateway.GetSiteCartsAsync(companyId, from, to, cancellationToken);
        }
        catch (Exception ex) when (ex is not AppException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Sitedeki sepetler okunamadı. Company={CompanyId}, Provider={Provider}", companyId, source.Code);
            throw StorefrontErrors.SiteCartsUnreachable(StorefrontCodes.SourceProviders.NameOf(source.Code));
        }

        var products = await ReadCatalogAsync(source.CompanyExtensionId, page.Carts, cancellationToken);
        var snapshot = new Snapshot(page.Carts.Select(c => ToItem(c, products)).ToList(), page.IsTruncated, DateTime.UtcNow);
        cache.Set(key, snapshot, CacheDuration);
        return snapshot;
    }

    /// <summary>Sepetteki ürünlerin dizindeki görseli ve sitedeki sayfası (dizinde olmayan ürün yoktur sayılır).</summary>
    private async Task<Dictionary<string, (string? ImageUrl, string? ProductUrl)>> ReadCatalogAsync(
        Guid companyExtensionId, IReadOnlyList<StorefrontGatewaySiteCart> carts, CancellationToken cancellationToken)
    {
        var ids = carts.SelectMany(c => c.Lines).Select(l => l.ExternalProductId).OfType<string>().Distinct().ToList();
        if (ids.Count == 0)
            return new();

        var rows = await catalogRepository
            .GetWhere(p => p.CompanyExtensionId == companyExtensionId && ids.Contains(p.ExternalProductId), tracking: false)
            .Select(p => new { p.ExternalProductId, p.ImageUrl, p.ProductUrl })
            .ToListAsync(cancellationToken);
        return rows
            .GroupBy(r => r.ExternalProductId)
            .ToDictionary(g => g.Key, g => (g.First().ImageUrl, g.First().ProductUrl));
    }

    private static StorefrontSiteCartListItemResponse ToItem(StorefrontGatewaySiteCart cart, Dictionary<string, (string? ImageUrl, string? ProductUrl)> products)
    {
        var lines = cart.Lines.Select(l =>
            {
                var product = l.ExternalProductId is { } id && products.TryGetValue(id, out var found) ? found : default;
                return new StorefrontSiteCartLineResponse(
                    l.ProductName,
                    l.StockCode,
                    product.ImageUrl ?? l.ImageUrl,
                    product.ProductUrl,
                    l.Quantity,
                    l.UnitPrice,
                    Math.Round(l.UnitPrice * l.Quantity, 2, MidpointRounding.AwayFromZero));
            })
            .ToList();

        return new StorefrontSiteCartListItemResponse(
            cart.ExternalId,
            StorefrontPanelPeriod.TurkeyToUtc(cart.Date),
            cart.MemberId is not null,
            cart.MemberName,
            cart.MemberEmail,
            string.Join(", ", lines.Select(l => l.ProductName).Distinct()),
            lines.Sum(l => l.Quantity),
            lines.Sum(l => l.LineTotal),
            CurrencyOf(cart),
            lines);
    }

    /// <summary>Sepetin para birimi (ISO); Ticimax "TL" yazabilir.</summary>
    private static string CurrencyOf(StorefrontGatewaySiteCart cart)
    {
        var code = cart.Lines.Select(l => l.CurrencyCode).FirstOrDefault(c => !string.IsNullOrWhiteSpace(c))?.Trim().ToUpperInvariant();
        return code switch
        {
            null => DefaultCurrency,
            "TL" or "YTL" => DefaultCurrency,
            _ => code,
        };
    }

    /// <summary>Üye adı, e-posta, ürün adı ya da stok kodunda geçiyor mu (Türkçe, büyük / küçük harf ayrılmaz).</summary>
    private static bool Matches(StorefrontSiteCartListItemResponse cart, string term)
        => Contains(cart.CustomerName, term)
            || Contains(cart.CustomerEmail, term)
            || cart.Lines.Any(l => Contains(l.ProductName, term) || Contains(l.StockCode, term));

    private static bool Contains(string? text, string term)
        => text is not null && TurkishCompare.IndexOf(text, term, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
}
