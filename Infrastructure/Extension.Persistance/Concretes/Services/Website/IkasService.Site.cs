using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Persistance.Concretes.Services.Website.GraphQl;

namespace Extension.Persistance.Concretes.Services.Website;

/// <summary>
/// İkas ürünlerinin web sitesindeki hâli: görünürlük, fiyat listesi ve depolar mağazanın STOREFRONT satış kanalından gelir
/// (pazaryeri ya da mağaza içi satışa ait değerler karışmaz).
/// </summary>
public partial class IkasService
{
    private const string StorefrontChannelType = "STOREFRONT";
    private const string VisibleStatus = "VISIBLE";

    /// <summary>Ürün görselinin adresteki boyutu (ikas: 180, 360, 540, 720, 900, 1080 …).</summary>
    private const int SiteImageSize = 1080;

    // Servis istek ömürlüdür; sayfa sayfa taramada site bilgisi bir kez okunur.
    private readonly Dictionary<Guid, IkasSiteInfo> _siteInfoByCompany = [];

    /// <inheritdoc />
    public Task<IkasSiteProductPage> GetSiteProductsAsync(Guid companyId, int page, int limit, CancellationToken cancellationToken = default)
        => ExecuteWithLogContextAsync(companyId, "ikas_get_site_products",
            () => ListSiteProductsAsync(companyId, null, NormalizePage(page), Math.Clamp(limit, 1, MaxProductPageLimit), cancellationToken));

    /// <inheritdoc />
    public Task<IkasSiteProductPage> GetNewestSiteProductsAsync(Guid companyId, int limit, CancellationToken cancellationToken = default)
        => ExecuteWithLogContextAsync(companyId, "ikas_get_newest_site_products",
            () => ListSiteProductsAsync(
                companyId, null, 1, Math.Clamp(limit, 1, MaxProductPageLimit), cancellationToken, IkasGraphQlQueries.ListNewestSiteProductsQuery));

    /// <inheritdoc />
    public Task<IkasSiteProduct?> GetSiteProductAsync(Guid companyId, string productId, CancellationToken cancellationToken = default)
        => ExecuteWithLogContextAsync(companyId, "ikas_get_site_product", async () =>
        {
            var result = await ListSiteProductsAsync(companyId, productId, 1, 1, cancellationToken);
            return result.Products.FirstOrDefault(p => p.Id == productId);
        });

    private async Task<IkasSiteProductPage> ListSiteProductsAsync(
        Guid companyId, string? productId, int page, int limit, CancellationToken cancellationToken, string? query = null)
    {
        var site = await GetSiteInfoAsync(companyId, cancellationToken);
        var variables = new
        {
            id = ToInFilter(ToSingleItemList(productId)),
            pagination = new { page, limit },
            withDescription = productId is not null,
        };
        var response = await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasSiteProductData>>(
            companyId, query ?? IkasGraphQlQueries.ListSiteProductsQuery, variables, cancellationToken);

        // Okunamayan cevap "ürün yok" sayılmaz: çağıran bütün ürünleri satıştan kalkmış sanmasın.
        var result = response?.Data?.ListProduct ?? throw AppErrors.IkasSiteProductsUnreadable;
        var products = (result.Data ?? []).Where(p => p.Deleted != true).ToList();
        var variantTypes = await GetVariantTypesAsync(companyId, products.Select(p => p.ProductVariantTypes), cancellationToken);

        return new IkasSiteProductPage(products.Select(p => MapToSiteProduct(p, variantTypes, site)).ToList(), result.HasNext);
    }

    private async Task<IkasSiteInfo> GetSiteInfoAsync(Guid companyId, CancellationToken cancellationToken)
    {
        if (_siteInfoByCompany.TryGetValue(companyId, out var cached))
            return cached;

        var response = await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasSiteInfoData>>(
            companyId, IkasGraphQlQueries.SiteInfoQuery, cancellationToken: cancellationToken);
        var channel = response?.Data?.ListSalesChannel?
            .FirstOrDefault(c => c.Deleted != true && c.Type == StorefrontChannelType)
            ?? throw AppErrors.IkasStorefrontChannelNotFound;

        var info = new IkasSiteInfo(
            response.Data.GetMerchant?.Id,
            channel.Id,
            NormalizeOptional(channel.PriceListId),
            channel.StockLocations?.Select(l => l.Id).ToHashSet() ?? []);
        _siteInfoByCompany[companyId] = info;
        return info;
    }

    private static IkasSiteProduct MapToSiteProduct(
        IkasSiteListProduct product, Dictionary<string, IkasVariantTypeItem> variantTypes, IkasSiteInfo site)
        => new(
            product.Id,
            product.Name,
            NormalizeOptional(product.Brand?.Name),
            ResolveCategory(product.Categories),
            NormalizeOptional(product.MetaData?.Slug),
            NormalizeOptional(product.Description),
            IsVisibleOnSite(product.SalesChannels, site.ChannelId),
            (product.Variants ?? []).Where(v => v.Deleted != true).Select(v => MapToSiteVariant(v, variantTypes, site)).ToList());

    /// <summary>Kanal bilgisi hiç dönmediyse ürün görünür sayılır; döndüyse sitenin kanalında "görünür" olmalıdır.</summary>
    private static bool IsVisibleOnSite(List<IkasSiteProductChannel>? channels, string channelId)
        => channels is null || channels.Any(c => c.Id == channelId && c.Status == VisibleStatus);

    /// <summary>Ürünün en alt kategorisi: ürünün öbür kategorilerinden hiçbirinin üst kategorisi olmayan ilk kategori.</summary>
    private static string? ResolveCategory(List<IkasSiteCategory>? categories)
    {
        if (categories is not { Count: > 0 })
            return null;

        var parentIds = categories.Select(c => c.ParentId).OfType<string>().ToHashSet();
        return NormalizeOptional((categories.FirstOrDefault(c => !parentIds.Contains(c.Id)) ?? categories[0]).Name);
    }

    private static IkasSiteVariant MapToSiteVariant(
        IkasSiteListVariant variant, Dictionary<string, IkasVariantTypeItem> variantTypes, IkasSiteInfo site)
    {
        // Sitenin kendi fiyat listesinde fiyat yoksa mağazanın varsayılan fiyatı (listesiz kayıt) geçerlidir.
        var prices = variant.Prices ?? [];
        var price = (site.PriceListId is null ? null : prices.FirstOrDefault(p => p.PriceListId == site.PriceListId))
            ?? prices.FirstOrDefault(p => string.IsNullOrEmpty(p.PriceListId));

        // Kanala depo seçilmemişse bütün depolar sayılır.
        var stockCount = (variant.Stocks ?? [])
            .Where(s => site.StockLocationIds.Count == 0 || site.StockLocationIds.Contains(s.StockLocationId))
            .Sum(s => s.StockCount);

        var values = (variant.VariantValueIds ?? [])
            .Select(v => variantTypes.GetValueOrDefault(v.VariantTypeId)?.Values?.FirstOrDefault(x => x.Id == v.VariantValueId)?.Name)
            .Select(NormalizeOptional)
            .OfType<string>()
            .ToList();

        return new IkasSiteVariant(
            variant.Id,
            NormalizeOptional(variant.Sku),
            (variant.BarcodeList ?? []).Select(NormalizeOptional).OfType<string>().ToList(),
            variant.IsActive ?? false,
            variant.SellIfOutOfStock ?? false,
            price?.SellPrice ?? 0,
            price?.DiscountPrice,
            price?.CurrencyCode ?? price?.Currency,
            stockCount,
            values,
            ToImageUrls(variant.Images, site.MerchantId));
    }

    private static List<string> ToImageUrls(List<IkasSiteImage>? images, string? merchantId)
        => string.IsNullOrEmpty(merchantId)
            ? []
            : (images ?? [])
                .Where(i => i.IsVideo != true && !string.IsNullOrWhiteSpace(i.ImageId))
                .OrderByDescending(i => i.IsMain == true)
                .ThenBy(i => i.Order)
                .Select(i => $"https://cdn.myikas.com/images/{merchantId}/{i.ImageId}/image_{SiteImageSize}.jpeg")
                .ToList();

    private sealed record IkasSiteInfo(string? MerchantId, string ChannelId, string? PriceListId, HashSet<string> StockLocationIds);

    private sealed record IkasSiteInfoData(IkasIdRef? GetMerchant, List<IkasSalesChannelItem>? ListSalesChannel);
    private sealed record IkasIdRef(string Id);
    private sealed record IkasSalesChannelItem(string Id, string? Type, bool? Deleted, string? PriceListId, List<IkasIdRef>? StockLocations);

    private sealed record IkasSiteProductData(IkasSiteListProductPage? ListProduct);
    private sealed record IkasSiteListProductPage(bool HasNext, List<IkasSiteListProduct>? Data);
    private sealed record IkasSiteListProduct(
        string Id,
        string Name,
        bool? Deleted,
        string? Description,
        IkasNamed? Brand,
        List<IkasSiteCategory>? Categories,
        IkasSiteMetaData? MetaData,
        List<IkasSiteProductChannel>? SalesChannels,
        List<IkasProductVariantTypeRef>? ProductVariantTypes,
        List<IkasSiteListVariant>? Variants);
    private sealed record IkasSiteCategory(string Id, string Name, string? ParentId);
    private sealed record IkasSiteMetaData(string? Slug);
    private sealed record IkasSiteProductChannel(string Id, string? Status);
    private sealed record IkasSiteListVariant(
        string Id,
        string? Sku,
        List<string>? BarcodeList,
        bool? IsActive,
        bool? SellIfOutOfStock,
        bool? Deleted,
        List<IkasListPrice>? Prices,
        List<IkasListStock>? Stocks,
        List<IkasSiteImage>? Images,
        List<IkasVariantValueRelation>? VariantValueIds);
    private sealed record IkasSiteImage(string? ImageId, bool? IsMain, bool? IsVideo, double Order);
}
