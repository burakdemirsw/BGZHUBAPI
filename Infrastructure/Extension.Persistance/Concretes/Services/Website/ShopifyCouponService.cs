#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Persistance.Concretes.Services.Website.GraphQl;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Website;

/// <inheritdoc />
/// <remarks>
/// Müşteri seçimi yeni sürümlerde <c>context</c>, eskilerde <c>customerSelection</c> alanıyla verilir; bağlantının sürümü bilinmediği
/// için önce yenisi denenir, Shopify alanı tanımazsa eskisiyle yeniden gönderilir (ilk istek reddedildiği için kod açılmamıştır).
/// </remarks>
public sealed class ShopifyCouponService(IShopifyService shopifyService, ILogger<ShopifyCouponService> logger) : IShopifyCouponService
{
    private const string CustomerGidPrefix = "gid://shopify/Customer/";
    private const string CollectionGidPrefix = "gid://shopify/Collection/";
    private const int PageSize = 250;
    private const int MaxPages = 8;

    /// <inheritdoc />
    public async Task<string> IssueAsync(Guid companyId, CustomerCouponRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var customerId = ShopifyCheckoutService.NumericId(request.CustomerId)
                         ?? throw new ShopifyRequestRejectedException("İndirim kodu yalnız Shopify'da kayıtlı müşteriye açılır.");
        var code = CustomerCouponText.NewCode(request.CodePrefix);
        var customers = new { add = new[] { CustomerGidPrefix + customerId } };

        CreateData data;
        try
        {
            data = await CreateAsync(companyId, BuildInput(request, code, context: new { customers }, customerSelection: null), cancellationToken);
        }
        catch (AppException ex) when (ex.Message.Contains("context", StringComparison.OrdinalIgnoreCase))
        {
            data = await CreateAsync(companyId, BuildInput(request, code, context: null, customerSelection: new { customers }), cancellationToken);
        }

        var payload = data.DiscountCodeBasicCreate;
        if (payload?.UserErrors is { Count: > 0 } errors)
            throw new ShopifyRequestRejectedException(string.Join(" ", errors.Select(e => e.Message)));

        var node = payload?.CodeDiscountNode ?? throw new ShopifyRequestRejectedException("Shopify indirim kodunu açmadı.");
        var discount = node.CodeDiscount;
        var createdCode = discount?.Codes?.Nodes?.FirstOrDefault()?.Code;
        if (string.Equals(createdCode, code, StringComparison.OrdinalIgnoreCase) && HasValue(discount?.CustomerGets?.Value, request))
            return code;

        await DeleteAsync(companyId, node.Id);
        throw new ShopifyRequestRejectedException("Shopify indirim kodunun indirimini istenen gibi göstermedi; kod silindi.");
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CustomerCouponScope>> GetCollectionsAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var collections = new List<CustomerCouponScope>();
        string? after = null;
        for (var page = 1; page <= MaxPages; page++)
        {
            var data = await shopifyService.QueryAsync<CollectionsData>(
                companyId, ShopifyCheckoutQueries.Collections, new { first = PageSize, after }, cancellationToken);
            collections.AddRange((data.Collections?.Nodes ?? [])
                .Where(c => ShopifyCheckoutService.NumericId(c.Id) is not null && !string.IsNullOrWhiteSpace(c.Title))
                .Select(c => new CustomerCouponScope(ShopifyCheckoutService.NumericId(c.Id)!, c.Title!.Trim())));

            after = data.Collections?.PageInfo?.EndCursor;
            if (data.Collections?.PageInfo?.HasNextPage != true || after is null)
                break;
        }

        return collections;
    }

    private Task<CreateData> CreateAsync(Guid companyId, object input, CancellationToken cancellationToken)
        => shopifyService.MutateAsync<CreateData>(companyId, ShopifyCheckoutQueries.CreateDiscount, new { input }, cancellationToken);

    private static Dictionary<string, object?> BuildInput(CustomerCouponRequest request, string code, object? context, object? customerSelection)
    {
        var amount = request.Value.ToString("0.00", CultureInfo.InvariantCulture);
        var collectionId = ShopifyCheckoutService.NumericId(request.CategoryId);
        var input = new Dictionary<string, object?>
        {
            ["title"] = $"{request.Title} · {code}",
            ["code"] = code,
            ["startsAt"] = DateTimeOffset.UtcNow.ToString("o", CultureInfo.InvariantCulture),
            ["endsAt"] = CustomerCouponText.EndOfTurkeyDay(request.EndDate).ToString("o", CultureInfo.InvariantCulture),
            ["usageLimit"] = request.UsageCount,
            ["appliesOncePerCustomer"] = request.UsageCount == 1,
            ["customerGets"] = new
            {
                value = request.IsPercent
                    ? (object)new { percentage = (double)(request.Value / 100m) }
                    : new { discountAmount = new { amount, appliesOnEachItem = false } },
                items = collectionId is null
                    ? (object)new { all = true }
                    : new { collections = new { add = new[] { CollectionGidPrefix + collectionId } } },
            },
            ["combinesWith"] = new
            {
                orderDiscounts = request.IsCombinable,
                productDiscounts = request.IsCombinable,
                shippingDiscounts = request.IsCombinable,
            },
        };

        if (context is not null)
            input["context"] = context;
        if (customerSelection is not null)
            input["customerSelection"] = customerSelection;
        if (request.MinimumAmount > 0)
            input["minimumRequirement"] = new
            {
                subtotal = new { greaterThanOrEqualToSubtotal = request.MinimumAmount.ToString("0.00", CultureInfo.InvariantCulture) },
            };

        return input;
    }

    /// <summary>Shopify'ın döndürdüğü indirim istenen türde ve değerde mi (oran 0-1 arasıdır).</summary>
    private static bool HasValue(ValueNode? value, CustomerCouponRequest request)
    {
        if (request.IsPercent)
            return value?.Percentage is { } percentage && Math.Abs(percentage * 100 - (double)request.Value) < 0.01;

        return decimal.TryParse(value?.Amount?.Amount, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount)
               && Math.Abs(amount - request.Value) < 0.01m;
    }

    private async Task DeleteAsync(Guid companyId, string discountId)
    {
        try
        {
            await shopifyService.MutateAsync<object>(companyId, ShopifyCheckoutQueries.DeleteDiscount, new { id = discountId }, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Shopify'da hatalı indirim kodu silinemedi. CompanyId={CompanyId}, DiscountId={DiscountId}", companyId, discountId);
        }
    }

    private sealed record CreateData(CreatePayload? DiscountCodeBasicCreate);
    private sealed record CreatePayload(DiscountNodeWrapper? CodeDiscountNode, List<UserError>? UserErrors);
    private sealed record DiscountNodeWrapper(string Id, BasicDiscount? CodeDiscount);
    private sealed record BasicDiscount(CodeConnection? Codes, CustomerGetsNode? CustomerGets);
    private sealed record CodeConnection(List<CodeNode>? Nodes);
    private sealed record CodeNode(string? Code);
    private sealed record CustomerGetsNode(ValueNode? Value);
    private sealed record ValueNode(double? Percentage, MoneyNode? Amount);
    private sealed record MoneyNode(string? Amount);
    private sealed record UserError(List<string>? Field, string? Message);

    private sealed record CollectionsData(CollectionConnection? Collections);
    private sealed record CollectionConnection(List<CollectionNode>? Nodes, PageInfoNode? PageInfo);
    private sealed record CollectionNode(string? Id, string? Title);
    private sealed record PageInfoNode(bool HasNextPage, string? EndCursor);
}
