#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Persistance.Concretes.Services.Website.GraphQl;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Website;

/// <inheritdoc />
/// <remarks>
/// Kampanyanın adı indirimi ve son günü taşır ("Sepet Hatırlatma · %10 · son gün 24.12.2026"); aynı adlı ve ayarları birebir aynı
/// kampanya varsa kupon ona eklenir. Kampanya da kupon da açıldıktan sonra ikas'ın döndürdüğü hâliyle karşılaştırılır: farklı
/// görünen yeni kampanya silinir, kodu dönmez.
/// </remarks>
public sealed class IkasCouponService(
    IIkasService ikasService,
    IMarketplaceCredentialProvider credentialProvider,
    ILogger<IkasCouponService> logger) : IIkasCouponService
{
    private const string ProviderCode = "ikas";
    private const string RatioType = "RATIO";
    private const string FixedAmountType = "FIXED_AMOUNT";
    private const string CategoryFilter = "CATEGORY";
    private const string BrandFilter = "PRODUCT_BRAND";
    private const string CategorySeparator = " › ";

    /// <summary>Kategori ağacında izlenecek en fazla üst kategori; kendini gösteren bozuk kayıtta döngü olmasın.</summary>
    private const int MaxCategoryDepth = 10;

    /// <inheritdoc />
    public async Task<string> IssueAsync(Guid companyId, CustomerCouponRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var isV2 = await IsV2Async(companyId, cancellationToken);
        var endMs = CustomerCouponText.EndOfTurkeyDay(request.EndDate).ToUnixTimeMilliseconds();
        var title = $"{request.Title} · {CustomerCouponText.DiscountText(request.IsPercent, request.Value)} · son gün "
                    + request.EndDate.ToString("dd.MM.yyyy", CustomerCouponText.TurkishCulture);

        var campaign = await FindCampaignAsync(companyId, title, request, endMs, cancellationToken);
        var isNew = campaign is null;
        campaign ??= await CreateCampaignAsync(companyId, isV2, title, request, endMs, cancellationToken);

        var code = CustomerCouponText.NewCode(request.CodePrefix);
        try
        {
            var coupons = await ikasService.MutateAsync<CouponsData>(
                companyId, IkasCheckoutQueries.AddCoupons(isV2),
                new
                {
                    input = new
                    {
                        campaignId = campaign.Id,
                        coupons = new[]
                        {
                            new
                            {
                                code,
                                applicableCustomerId = request.CustomerId,
                                usageLimit = request.UsageCount,
                                usageLimitPerCustomer = request.UsageCount,
                                canCombineWithOtherCampaigns = request.IsCombinable,
                            },
                        },
                    },
                },
                cancellationToken);

            var coupon = (coupons.CampaignAddCoupons ?? coupons.AddCouponsToCampaign ?? [])
                .FirstOrDefault(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase));
            if (coupon is null || coupon.ApplicableCustomerId != request.CustomerId)
                throw new IkasRequestRejectedException($"ikas {code} kodlu kuponu yalnız bu müşteriye açılmış göstermedi; kuponu ikas panelinden silin.");

            return coupon.Code;
        }
        catch when (isNew)
        {
            await DeleteCampaignAsync(companyId, campaign.Id);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CustomerCouponScope>> GetCategoriesAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var data = await ikasService.QueryAsync<CategoriesData>(companyId, IkasCheckoutQueries.Categories, new { }, cancellationToken);
        var categories = (data.ListCategory ?? []).Where(c => c.Deleted != true).GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
        return categories.Values.Select(c => new CustomerCouponScope(c.Id, GetPath(c, categories), c.ParentId)).ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CustomerCouponScope>> GetBrandsAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var data = await ikasService.QueryAsync<BrandsData>(companyId, IkasCheckoutQueries.Brands, new { }, cancellationToken);
        return (data.ListProductBrand ?? []).Where(b => b.Deleted != true).DistinctBy(b => b.Id).Select(b => new CustomerCouponScope(b.Id, b.Name)).ToList();
    }

    private async Task<CampaignNode?> FindCampaignAsync(
        Guid companyId, string title, CustomerCouponRequest request, long endMs, CancellationToken cancellationToken)
    {
        var data = await ikasService.QueryAsync<CampaignsData>(companyId, IkasCheckoutQueries.CampaignsByTitle, new { search = title }, cancellationToken);
        return (data.ListCampaign?.Data ?? []).FirstOrDefault(c => c.Title == title && Matches(c, request, endMs));
    }

    private async Task<CampaignNode> CreateCampaignAsync(
        Guid companyId, bool isV2, string title, CustomerCouponRequest request, long endMs, CancellationToken cancellationToken)
    {
        var filters = BuildFilters(request);
        var input = new
        {
            title,
            type = request.IsPercent ? RatioType : FixedAmountType,
            applicablePrice = "DISCOUNT_PRICE",
            hasCoupon = true,
            canCombineWithOtherCampaigns = request.IsCombinable,
            includeDiscountedProducts = request.AllowDiscountedProducts,
            isFreeShipping = request.HasFreeShipping,
            dateRange = new { start = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), end = endMs },
            fixedDiscount = new
            {
                amount = request.Value,
                // Sepet tutarına bakılır: en az tutar ürünün değil sepetin tutarıdır.
                isApplyByCartAmount = request.MinimumAmount > 0,
                priceRange = request.MinimumAmount > 0 ? new { min = request.MinimumAmount } : null,
                filters = filters.Count == 0 ? null : filters,
                shouldMatchAllConditions = true,
            },
        };

        var data = await ikasService.MutateAsync<CampaignData>(companyId, IkasCheckoutQueries.CreateCampaign(isV2), new { input }, cancellationToken);
        var campaign = data.SaveCampaign ?? data.CreateCampaign
                       ?? throw new IkasRequestRejectedException("ikas kampanyayı açmadı.");
        if (Matches(campaign, request, endMs))
            return campaign;

        await DeleteCampaignAsync(companyId, campaign.Id);
        throw new IkasRequestRejectedException("ikas kampanyanın indirimini istenen gibi göstermedi; kampanya silindi.");
    }

    /// <summary>Kampanya istenen indirimi taşıyor mu; ikas'ın döndürdüğü hâline bakılır.</summary>
    private static bool Matches(CampaignNode campaign, CustomerCouponRequest request, long endMs)
    {
        var discount = campaign.FixedDiscount;
        var filters = (discount?.Filters ?? [])
            .SelectMany(f => (f.IdList ?? []).Select(id => (Type: f.Type ?? string.Empty, Id: id)))
            .ToHashSet();

        return campaign is { Deleted: false, HasCoupon: true }
               && campaign.Type == (request.IsPercent ? RatioType : FixedAmountType)
               && discount?.Amount is { } amount && Math.Abs(amount - request.Value) < 0.01m
               && Math.Abs((discount.PriceRange?.Min ?? 0) - request.MinimumAmount) < 0.01m
               && campaign.CanCombineWithOtherCampaigns == request.IsCombinable
               && (campaign.IncludeDiscountedProducts ?? true) == request.AllowDiscountedProducts
               && (campaign.IsFreeShipping ?? false) == request.HasFreeShipping
               && campaign.DateRange?.End == endMs
               && filters.SetEquals(BuildFilters(request).SelectMany(f => f.IdList.Select(id => (Type: f.Type, Id: id))));
    }

    private static List<FilterInput> BuildFilters(CustomerCouponRequest request)
    {
        var filters = new List<FilterInput>();
        if (request.CategoryId is { } categoryId)
            filters.Add(new FilterInput(CategoryFilter, [categoryId]));
        if (request.BrandId is { } brandId)
            filters.Add(new FilterInput(BrandFilter, [brandId]));
        return filters;
    }

    /// <summary>Yeni açılan hatalı kampanyayı siler; silinemezse mağazanın elle silmesi için loglanır.</summary>
    private async Task DeleteCampaignAsync(Guid companyId, string campaignId)
    {
        try
        {
            await ikasService.MutateAsync<object>(companyId, IkasCheckoutQueries.DeleteCampaign, new { id = campaignId }, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "İkas'ta yarım kalan kampanya silinemedi. CompanyId={CompanyId}, CampaignId={CampaignId}", companyId, campaignId);
        }
    }

    private async Task<bool> IsV2Async(Guid companyId, CancellationToken cancellationToken)
    {
        var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        return credentials.Get("api_version")?.Trim().Trim('/').StartsWith("v2", StringComparison.OrdinalIgnoreCase) == true;
    }

    /// <summary>Kategorinin üst kategorileriyle adı: "Giyim › Elbise".</summary>
    private static string GetPath(CategoryNode category, Dictionary<string, CategoryNode> categories)
    {
        var names = new List<string> { category.Name };
        var current = category;
        while (names.Count < MaxCategoryDepth && current.ParentId is { } parentId && categories.TryGetValue(parentId, out var parent))
        {
            names.Insert(0, parent.Name);
            current = parent;
        }

        return string.Join(CategorySeparator, names);
    }

    private sealed record FilterInput(string Type, string[] IdList);

    private sealed record CampaignsData(CampaignPage? ListCampaign);
    private sealed record CampaignPage(List<CampaignNode>? Data);
    private sealed record CampaignData(CampaignNode? SaveCampaign, CampaignNode? CreateCampaign);
    private sealed record CampaignNode(
        string Id, string? Title, string? Type, bool Deleted, bool HasCoupon, bool CanCombineWithOtherCampaigns,
        bool? IncludeDiscountedProducts, bool? IsFreeShipping, DateRangeNode? DateRange, DiscountNode? FixedDiscount);
    private sealed record DateRangeNode(long? Start, long? End);
    private sealed record DiscountNode(decimal? Amount, RangeNode? PriceRange, List<FilterNode>? Filters);
    private sealed record RangeNode(decimal? Min);
    private sealed record FilterNode(string? Type, List<string>? IdList);

    private sealed record CouponsData(List<CouponNode>? CampaignAddCoupons, List<CouponNode>? AddCouponsToCampaign);
    private sealed record CouponNode(string Id, string Code, string? ApplicableCustomerId, int? UsageLimit);

    private sealed record CategoriesData(List<CategoryNode>? ListCategory);
    private sealed record CategoryNode(string Id, string Name, string? ParentId, bool? Deleted);

    private sealed record BrandsData(List<BrandNode>? ListProductBrand);
    private sealed record BrandNode(string Id, string Name, bool? Deleted);
}
