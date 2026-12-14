using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Services.Marketplace;
using Storefront.Application.DTOs.Widget;
using Storefront.Application.Services;
using Storefront.Domain.Constants;

namespace Storefront.Persistance.Concretes.Services.Coupon;

/// <inheritdoc />
public sealed class TicimaxStorefrontCouponReader(ITicimaxService ticimaxService) : IStorefrontCouponReader
{
    /// <inheritdoc />
    public string ProviderCode => StorefrontCodes.SourceProviders.Ticimax;

    /// <inheritdoc />
    public async Task<StorefrontSiteCoupon?> FindAsync(Guid companyId, string code, CancellationToken cancellationToken = default)
    {
        if (await ticimaxService.GetGiftVoucherAsync(companyId, code, cancellationToken) is not { } voucher)
            return null;

        return new StorefrontSiteCoupon(
            string.IsNullOrWhiteSpace(voucher.Code) ? code : voucher.Code.Trim(),
            voucher.DiscountValue,
            StorefrontCouponRules.ReadNumber(voucher.MinProductAmount) ?? 0m,
            ToNullableDate(voucher.StartDate),
            ToNullableDate(voucher.EndDate),
            // Adedi yazılmamış kupon sınırsızdır.
            voucher.Quantity > 0 ? Math.Max(voucher.RemainingUse, 0) : null,
            voucher.IsWebActive);
    }

    /// <summary>Saat dilimi bilgisi atılır: tarihler sitede yazıldığı gibi (Türkiye saati) kullanılır.</summary>
    private static DateTime? ToNullableDate(DateTime value) => value.Year <= 1900 ? null : DateTime.SpecifyKind(value, DateTimeKind.Unspecified);
}
