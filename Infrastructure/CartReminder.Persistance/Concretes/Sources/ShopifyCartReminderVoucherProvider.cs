using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CartReminder.Application.DTOs;
using CartReminder.Application.Services;
using CartReminder.Domain.Constants;
using CartReminder.Domain.Exceptions;
using CartReminder.Persistance.Concretes.Services.Common;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;

namespace CartReminder.Persistance.Concretes.Sources;

/// <summary>
/// Shopify'da yarım kalan ödemenin müşterisine indirim kodu açar (<see cref="IShopifyCouponService"/>). Shopify'da ürün grubu
/// koleksiyondur; marka, ücretsiz kargo ve indirimli ürün seçimi bu kodda yoktur.
/// </summary>
public sealed class ShopifyCartReminderVoucherProvider(IShopifyCouponService couponService) : ICartReminderVoucherProvider
{
    private static readonly string[] SupportedOptions =
    [
        CartReminderCodes.VoucherOptions.MinimumAmount,
        CartReminderCodes.VoucherOptions.UsageCount,
        CartReminderCodes.VoucherOptions.Combinable,
        CartReminderCodes.VoucherOptions.Category,
    ];

    /// <inheritdoc />
    public string ProviderCode => CartReminderCodes.SourceProviders.Shopify;

    /// <inheritdoc />
    public IReadOnlyCollection<string> Options => SupportedOptions;

    /// <inheritdoc />
    public string CategoryLabel => CartReminderCustomerCoupons.Collection;

    /// <inheritdoc />
    public string Note =>
        "Kodlar Shopify panelinizde İndirimler'de \"Sepet Hatırlatma\" adıyla görünür. Her kodu yalnız SMS'in gittiği müşteri kullanabilir.";

    /// <inheritdoc />
    public async Task<string> IssueAsync(Guid companyId, CartReminderVoucherIssue issue, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(issue);
        var customerId = CartReminderText.TrimToNull(issue.CustomerCode) ?? throw CartReminderErrors.VoucherCustomerMissing;

        try
        {
            return await couponService.IssueAsync(companyId, CartReminderCustomerCoupons.ToRequest(customerId, issue), cancellationToken);
        }
        catch (ShopifyRequestRejectedException ex)
        {
            throw CartReminderErrors.VoucherRejected(ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task<CartReminderVoucherScopesResponse> GetScopesAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var collections = await couponService.GetCollectionsAsync(companyId, cancellationToken);
        return new CartReminderVoucherScopesResponse(
            CartReminderCustomerCoupons.Sorted(collections.Select(c => new CartReminderVoucherScope(c.Id, c.Name))),
            []);
    }
}
