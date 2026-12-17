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
/// ikas'ta yarım kalan ödemenin müşterisine kupon açar (<see cref="IIkasCouponService"/>). Çekin geçtiği yerler (site, mobil
/// uygulama) ikas'ta kuponda seçilmez.
/// </summary>
public sealed class IkasCartReminderVoucherProvider(IIkasCouponService couponService) : ICartReminderVoucherProvider
{
    private static readonly string[] SupportedOptions =
    [
        CartReminderCodes.VoucherOptions.MinimumAmount,
        CartReminderCodes.VoucherOptions.UsageCount,
        CartReminderCodes.VoucherOptions.DiscountedProducts,
        CartReminderCodes.VoucherOptions.Combinable,
        CartReminderCodes.VoucherOptions.FreeShipping,
        CartReminderCodes.VoucherOptions.Category,
        CartReminderCodes.VoucherOptions.Brand,
    ];

    /// <inheritdoc />
    public string ProviderCode => CartReminderCodes.SourceProviders.Ikas;

    /// <inheritdoc />
    public IReadOnlyCollection<string> Options => SupportedOptions;

    /// <inheritdoc />
    public string CategoryLabel => CartReminderCustomerCoupons.Category;

    /// <inheritdoc />
    public string Note =>
        "Kodlar ikas panelinizde Kampanyalar'da \"Sepet Hatırlatma\" adlı kampanyalarda görünür; aynı gün aynı ayarla açılan kodlar "
        + "tek kampanyada toplanır. Her kodu yalnız SMS'in gittiği müşteri kullanabilir.";

    /// <inheritdoc />
    public async Task<string> IssueAsync(Guid companyId, CartReminderVoucherIssue issue, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(issue);
        var customerId = CartReminderText.TrimToNull(issue.CustomerCode) ?? throw CartReminderErrors.VoucherCustomerMissing;
        var setting = issue.Setting;

        try
        {
            return await couponService.IssueAsync(
                companyId,
                CartReminderCustomerCoupons.ToRequest(customerId, issue) with
                {
                    AllowDiscountedProducts = setting.AllowDiscountedProducts,
                    HasFreeShipping = setting.HasFreeShipping,
                    BrandId = CartReminderText.TrimToNull(setting.BrandCode),
                },
                cancellationToken);
        }
        catch (IkasRequestRejectedException ex)
        {
            throw CartReminderErrors.VoucherRejected(ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task<CartReminderVoucherScopesResponse> GetScopesAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var categories = await couponService.GetCategoriesAsync(companyId, cancellationToken);
        var brands = await couponService.GetBrandsAsync(companyId, cancellationToken);
        return new CartReminderVoucherScopesResponse(
            CartReminderCustomerCoupons.WithPaths(categories),
            CartReminderCustomerCoupons.Sorted(brands.Select(b => new CartReminderVoucherScope(b.Id, b.Name))));
    }
}
