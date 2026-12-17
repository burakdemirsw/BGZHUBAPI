using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CartReminder.Application.DTOs;
using CartReminder.Application.Repositories;
using CartReminder.Application.Services;
using CartReminder.Domain.Constants;
using CartReminder.Domain.Entities;
using CartReminder.Domain.Exceptions;
using CartReminder.Persistance.Concretes.Services.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CartReminder.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class CartReminderVoucherService(
    ICartReminderReferenceRepository referenceRepository,
    ICartReminderRepository<CartReminderVoucherSetting> voucherRepository,
    CartReminderSourceResolver sourceResolver,
    ILogger<CartReminderVoucherService> logger) : ICartReminderVoucherService
{
    private const decimal MaxPercent = 100m;

    /// <inheritdoc />
    public async Task<CartReminderVoucherScopesResponse> GetScopesAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        return await ReadScopesAsync(companyId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<CartReminderVoucherSettingResponse> SaveAsync(Guid userId, SaveCartReminderVoucherRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        // Site seçilmemişse bütün seçenekler denetlenir; seçiliyse yalnız sitede karşılığı olanlar.
        var site = await sourceResolver.FindSelectedSiteAsync(companyId, cancellationToken);
        var options = site is null ? null : sourceResolver.GetFeatures(site.Code)?.VoucherOptions;
        var codePrefix = Validate(request, options);

        var now = DateTime.UtcNow;
        var setting = await voucherRepository.GetWhere(v => v.CompanyId == companyId).FirstOrDefaultAsync(cancellationToken);
        if (setting is null)
        {
            setting = new CartReminderVoucherSetting { Id = Guid.NewGuid(), CompanyId = companyId, CreatedDate = now };
            await voucherRepository.AddAsync(setting);
        }

        await ApplyScopesAsync(companyId, setting, request, options, cancellationToken);

        setting.IsEnabled = request.IsEnabled;
        setting.DiscountType = request.DiscountType;
        setting.DiscountValue = request.DiscountValue;
        setting.MinimumAmount = request.MinimumAmount;
        setting.ValidDays = request.ValidDays;
        setting.UsageCount = request.UsageCount;
        setting.CodePrefix = codePrefix;
        setting.AllowDiscountedProducts = request.AllowDiscountedProducts;
        setting.IsCombinable = request.IsCombinable;
        setting.HasFreeShipping = request.HasFreeShipping;
        setting.IsWebActive = request.IsWebActive;
        setting.IsMobileActive = request.IsMobileActive;
        setting.IsAndroidActive = request.IsAndroidActive;
        setting.IsIosActive = request.IsIosActive;
        setting.LastUpdatedUserId = userId;
        setting.UpdatedDate = now;
        await voucherRepository.SaveChangesAsync();

        logger.LogInformation(
            "Sepet Hatırlatma hediye çeki ayarı kaydedildi. CompanyId={CompanyId}, IsEnabled={IsEnabled}, Discount={DiscountValue} ({DiscountType}), UserId={UserId}",
            companyId, setting.IsEnabled, setting.DiscountValue, setting.DiscountType, userId);

        return CartReminderVoucherMapper.ToResponse(setting);
    }

    /// <summary>İsteği denetler; kodun başını temizlenmiş hâliyle döner.</summary>
    /// <param name="siteOptions">Seçili sitenin çek seçenekleri; site seçilmemişse null (hepsi denetlenir).</param>
    private static string Validate(SaveCartReminderVoucherRequest request, IReadOnlyCollection<string>? siteOptions)
    {
        if (request.DiscountType is not (CartReminderCodes.DiscountTypes.Amount or CartReminderCodes.DiscountTypes.Percent))
            throw CartReminderErrors.DiscountTypeInvalid;

        var maxValue = request.DiscountType == CartReminderCodes.DiscountTypes.Percent ? MaxPercent : CartReminderCodes.Defaults.MaxAmount;
        if (request.DiscountValue <= 0 || request.DiscountValue > maxValue)
            throw CartReminderErrors.DiscountValueInvalid;

        if (request.MinimumAmount is < 0 or > CartReminderCodes.Defaults.MaxAmount)
            throw CartReminderErrors.AmountInvalid;

        if (request.ValidDays is < 1 or > CartReminderCodes.Voucher.MaxValidDays)
            throw CartReminderErrors.ValidDaysInvalid(CartReminderCodes.Voucher.MaxValidDays);

        if (request.UsageCount is < 1 or > CartReminderCodes.Voucher.MaxUsageCount)
            throw CartReminderErrors.UsageCountInvalid(CartReminderCodes.Voucher.MaxUsageCount);

        var codePrefix = request.CodePrefix?.Trim().ToUpperInvariant() ?? string.Empty;
        if (codePrefix.Length is 0 or > CartReminderCodes.Voucher.MaxCodePrefixLength || !codePrefix.All(char.IsAsciiLetterOrDigit))
            throw CartReminderErrors.CodePrefixInvalid(CartReminderCodes.Voucher.MaxCodePrefixLength);

        if (Supports(siteOptions, CartReminderCodes.VoucherOptions.Platforms)
            && request is { IsWebActive: false, IsMobileActive: false, IsAndroidActive: false, IsIosActive: false })
            throw CartReminderErrors.VoucherPlatformRequired;

        return codePrefix;
    }

    /// <summary>
    /// Değişen kategori / marka siteden doğrulanır ve adı saklanır; değişmediyse siteye gidilmez. Sitede karşılığı olmayan seçim
    /// (Shopify'da marka) saklanmaz.
    /// </summary>
    private async Task ApplyScopesAsync(
        Guid companyId, CartReminderVoucherSetting setting, SaveCartReminderVoucherRequest request,
        IReadOnlyCollection<string>? siteOptions, CancellationToken cancellationToken)
    {
        var categoryCode = Supports(siteOptions, CartReminderCodes.VoucherOptions.Category) ? CartReminderText.TrimToNull(request.CategoryCode) : null;
        var brandCode = Supports(siteOptions, CartReminderCodes.VoucherOptions.Brand) ? CartReminderText.TrimToNull(request.BrandCode) : null;
        var isCategoryNew = categoryCode is not null && categoryCode != setting.CategoryCode;
        var isBrandNew = brandCode is not null && brandCode != setting.BrandCode;

        var scopes = isCategoryNew || isBrandNew ? await ReadScopesAsync(companyId, cancellationToken) : null;
        if (isCategoryNew)
            setting.CategoryName = FindName(scopes!.Categories, categoryCode!);
        if (isBrandNew)
            setting.BrandName = FindName(scopes!.Brands, brandCode!);

        setting.CategoryCode = categoryCode;
        setting.BrandCode = brandCode;
        setting.CategoryName = categoryCode is null ? null : setting.CategoryName;
        setting.BrandName = brandCode is null ? null : setting.BrandName;
    }

    private static bool Supports(IReadOnlyCollection<string>? siteOptions, string option)
        => siteOptions is null || siteOptions.Contains(option);

    private static string? FindName(List<CartReminderVoucherScope> scopes, string code)
        => CartReminderText.Fit((scopes.FirstOrDefault(s => s.Code == code) ?? throw CartReminderErrors.VoucherScopeInvalid).Name, 300);

    private async Task<CartReminderVoucherScopesResponse> ReadScopesAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var site = await sourceResolver.GetSelectedSiteAsync(companyId, cancellationToken);
        return await sourceResolver.GetVoucherProvider(site.Code).GetScopesAsync(companyId, cancellationToken);
    }
}
