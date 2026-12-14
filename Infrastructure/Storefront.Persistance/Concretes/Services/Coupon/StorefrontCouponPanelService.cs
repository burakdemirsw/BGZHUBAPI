using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Widget;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Coupon;

/// <inheritdoc />
public sealed class StorefrontCouponPanelService(
    IStorefrontRepository<StorefrontCouponOffer> offerRepository,
    IStorefrontRepository<StorefrontOrder> orderRepository,
    IStorefrontReferenceRepository referenceRepository,
    StorefrontCouponSource couponSource,
    ILogger<StorefrontCouponPanelService> logger) : IStorefrontCouponPanelService
{
    private const int MaxCodeLength = 50;
    private const decimal MaxCartTotal = 1_000_000m;
    private const int UsageDays = 30;

    /// <inheritdoc />
    public async Task ApplyAsync(StorefrontWidget widget, Guid companyExtensionId, StorefrontCouponSetting setting, CancellationToken cancellationToken = default)
    {
        var code = ReadCode(setting.Code);
        var discountType = ReadDiscountType(setting.DiscountType);
        if (setting.MinCartTotal is { } minimum && (minimum <= 0 || minimum > MaxCartTotal))
            throw StorefrontErrors.CouponMinCartTotalInvalid;

        if (setting.IsEnabled)
        {
            if (code is null)
                throw StorefrontErrors.CouponCodeRequired;
            if (setting is { MinCartTotal: null, IsForUndecided: false })
                throw StorefrontErrors.CouponRuleRequired;

            // Kupon değişmediyse kayıt sitenin cevabını beklemez; süresi sonradan dolan kupon zaten verilmez.
            var isUnchanged = widget.IsCouponEnabled && widget.CouponCode == code && widget.CouponDiscountType == discountType
                && widget.CompanyExtensionId == companyExtensionId;
            if (!isUnchanged)
                await EnsureUsableAsync(widget.CompanyId, companyExtensionId, code, discountType, cancellationToken);
        }

        widget.IsCouponEnabled = setting.IsEnabled;
        widget.CouponCode = code;
        widget.CouponDiscountType = discountType;
        widget.CouponMinCartTotal = setting.MinCartTotal is { } total ? Math.Round(total, 2) : null;
        widget.IsCouponForUndecided = setting.IsForUndecided;
    }

    /// <inheritdoc />
    public async Task<StorefrontCouponStatusResponse> GetStatusAsync(Guid userId, StorefrontCouponStatusRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken) ?? throw StorefrontErrors.CompanyNotResolved;
        var sources = await referenceRepository.GetSourceExtensionsAsync(companyId, StorefrontCodes.SourceProviders.Supported, cancellationToken);
        if (!sources.Any(s => s.CompanyExtensionId == request.CompanyExtensionId && s.IsEnabled))
            throw StorefrontErrors.SourceExtensionInvalid;

        var code = ReadCode(request.Code) ?? throw StorefrontErrors.CouponCodeRequired;
        var discountType = ReadDiscountType(request.DiscountType);
        var usage = await GetUsageAsync(companyId, code, cancellationToken);

        StorefrontSiteCoupon? coupon;
        try
        {
            coupon = await FindAsync(companyId, request.CompanyExtensionId, code, cancellationToken);
        }
        catch (AppException ex)
        {
            return new StorefrontCouponStatusResponse(code, null, IsDiscountTypeKnown: true, 0, null, null, ex.Message, usage);
        }

        return new StorefrontCouponStatusResponse(
            coupon.Code,
            StorefrontCouponRules.ReadValue(coupon.DiscountValue, discountType)?.Text,
            StorefrontCouponRules.HasDiscountType(coupon.DiscountValue),
            coupon.MinOrderAmount,
            coupon.EndDate,
            coupon.RemainingUse,
            FindProblem(coupon, discountType),
            usage);
    }

    private async Task EnsureUsableAsync(Guid companyId, Guid companyExtensionId, string code, string? discountType, CancellationToken cancellationToken)
    {
        var coupon = await FindAsync(companyId, companyExtensionId, code, cancellationToken);
        if (FindProblem(coupon, discountType) is { } problem)
            throw StorefrontErrors.CouponNotUsable(problem);
    }

    /// <summary>Kuponu siteden okur; bulunamaması, desteklenmeyen site ve ulaşılamayan site anlaşılır hatadır.</summary>
    private async Task<StorefrontSiteCoupon> FindAsync(Guid companyId, Guid companyExtensionId, string code, CancellationToken cancellationToken)
    {
        if (!await couponSource.IsSupportedAsync(companyExtensionId, cancellationToken))
            throw StorefrontErrors.CouponNotSupported;

        StorefrontSiteCoupon? coupon;
        try
        {
            coupon = await couponSource.FindAsync(companyId, companyExtensionId, code, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Storefront kuponu siteden okunamadı: CompanyExtension={CompanyExtensionId}", companyExtensionId);
            throw StorefrontErrors.CouponSiteUnreachable;
        }

        return coupon ?? throw StorefrontErrors.CouponNotUsable("Sitenizde bu kodla bir kupon bulunamadı; kodu sitenizin yönetim panelindekiyle aynı yazın.");
    }

    private static string? FindProblem(StorefrontSiteCoupon coupon, string? discountType)
    {
        if (StorefrontCouponRules.FindProblem(coupon, DateTime.UtcNow) is { } problem)
            return problem;
        if (StorefrontCouponRules.ReadValue(coupon.DiscountValue, discountType) is not null)
            return null;
        return discountType is null && !StorefrontCouponRules.HasDiscountType(coupon.DiscountValue)
            ? "Siteniz indirimin yüzde mi tutar mı olduğunu bildirmiyor; türünü seçin."
            : "Kuponun indirimi okunamadı.";
    }

    private async Task<StorefrontCouponUsageResponse> GetUsageAsync(Guid companyId, string code, CancellationToken cancellationToken)
    {
        var since = DateTime.UtcNow.AddDays(-UsageDays);
        var offered = await offerRepository
            .GetWhere(o => o.CompanyId == companyId && o.Code == code && o.CreatedDate >= since, tracking: false)
            .CountAsync(cancellationToken);
        var discounts = await orderRepository
            .GetWhere(o => o.CompanyId == companyId && o.CouponCode == code && o.CreatedDate >= since
                && o.StatusCode == StorefrontCodes.OrderStatuses.Sent, tracking: false)
            .Select(o => o.DiscountTotal)
            .ToListAsync(cancellationToken);
        return new StorefrontCouponUsageResponse(offered, discounts.Count, discounts.Sum());
    }

    private static string? ReadCode(string? value)
    {
        var code = value?.Trim();
        if (string.IsNullOrEmpty(code))
            return null;
        return code.Length <= MaxCodeLength && !code.Any(c => char.IsControl(c) || char.IsWhiteSpace(c))
            ? code
            : throw StorefrontErrors.CouponCodeInvalid(MaxCodeLength);
    }

    private static string? ReadDiscountType(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        return StorefrontCodes.CouponDiscountTypes.All.Contains(value) ? value : throw StorefrontErrors.CouponDiscountTypeInvalid;
    }
}
