using System;
using System.Collections.Generic;
using System.Globalization;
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
public sealed class CartReminderSettingService(
    ICartReminderReferenceRepository referenceRepository,
    ICartReminderRepository<CartReminderSetting> settingRepository,
    ICartReminderRepository<CartReminderVoucherSetting> voucherRepository,
    CartReminderSourceResolver sourceResolver,
    ILogger<CartReminderSettingService> logger) : ICartReminderSettingService
{
    private const int MaxStoreUrlLength = 300;

    /// <inheritdoc />
    public async Task<CartReminderSettingsResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var setting = await settingRepository.GetWhere(s => s.CompanyId == companyId, tracking: false).FirstOrDefaultAsync(cancellationToken);
        return await BuildResponseAsync(companyId, setting, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<CartReminderSettingsResponse> SaveAsync(Guid userId, SaveCartReminderSettingsRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);

        if (request.IsEnabled && (request.SourceCompanyExtensionId is null || request.SmsCompanyExtensionId is null))
            throw CartReminderErrors.SettingsIncomplete;

        // Kapatırken eklentinin şirkette kapanmış olması engel değildir; açarken ikisi de kullanılabilir olmalıdır.
        if (!await IsValidExtensionAsync(
                companyId, request.SourceCompanyExtensionId, CartReminderCodes.ExtensionCategories.Website, sourceResolver.SupportedCodes, request.IsEnabled, cancellationToken))
            throw CartReminderErrors.SourceExtensionInvalid;
        if (!await IsValidExtensionAsync(
                companyId, request.SmsCompanyExtensionId, CartReminderCodes.ExtensionCategories.SmsTerminal, CartReminderCodes.SmsProviders.All, request.IsEnabled, cancellationToken))
            throw CartReminderErrors.SmsExtensionInvalid;

        return await UpdateAsync(companyId, userId, async setting =>
        {
            // Kapalıdan açığa geçişte ya da site değişince gönderim o andan başlar: önceki siparişlere toplu SMS gitmez.
            var sourceChanged = setting.SourceCompanyExtensionId != request.SourceCompanyExtensionId;
            if (request.IsEnabled && (!setting.IsEnabled || sourceChanged))
                setting.ActivatedDate = DateTime.UtcNow;
            if (sourceChanged)
                await ClearVoucherScopesAsync(companyId, cancellationToken);

            setting.IsEnabled = request.IsEnabled;
            setting.SourceCompanyExtensionId = request.SourceCompanyExtensionId;
            setting.SmsCompanyExtensionId = request.SmsCompanyExtensionId;
        }, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<CartReminderSettingsResponse> SaveRulesAsync(Guid userId, SaveCartReminderRulesRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);

        if (request.DelayMinutes is < CartReminderCodes.Defaults.MinDelayMinutes or > CartReminderCodes.Defaults.MaxDelayMinutes)
            throw CartReminderErrors.DelayInvalid(CartReminderCodes.Defaults.MinDelayMinutes, CartReminderCodes.Defaults.MaxDelayMinutes);
        if (request.PhoneCooldownDays is < 0 or > CartReminderCodes.Defaults.MaxPhoneCooldownDays)
            throw CartReminderErrors.CooldownInvalid(CartReminderCodes.Defaults.MaxPhoneCooldownDays);
        if (request.MinimumOrderAmount is < 0 or > CartReminderCodes.Defaults.MaxAmount)
            throw CartReminderErrors.AmountInvalid;

        var (start, end) = (ParseTime(request.SendStart), ParseTime(request.SendEnd));
        if (start >= end)
            throw CartReminderErrors.SendHoursInvalid;

        return await UpdateAsync(companyId, userId, setting =>
        {
            setting.DelayMinutes = request.DelayMinutes;
            setting.SendStart = start;
            setting.SendEnd = end;
            setting.RequiresSmsPermission = request.RequiresSmsPermission;
            setting.MinimumOrderAmount = request.MinimumOrderAmount;
            setting.PhoneCooldownDays = request.PhoneCooldownDays;
            return Task.CompletedTask;
        }, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<CartReminderSettingsResponse> SaveTemplatesAsync(Guid userId, SaveCartReminderTemplatesRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);

        var template = ParseTemplate(request.Template);
        if (CartReminderMessageRenderer.UsesVoucher(template))
            throw CartReminderErrors.VoucherPlaceholderNotAllowed;

        var voucherTemplate = ParseTemplate(request.VoucherTemplate);
        if (!voucherTemplate.Contains(CartReminderCodes.Placeholders.VoucherCode, StringComparison.Ordinal))
            throw CartReminderErrors.VoucherCodePlaceholderMissing;

        var storeUrl = CartReminderText.TrimToNull(request.StoreUrl);
        if (storeUrl is not null && !IsWebAddress(storeUrl))
            throw CartReminderErrors.StoreUrlInvalid;

        return await UpdateAsync(companyId, userId, setting =>
        {
            setting.Template = template;
            setting.VoucherTemplate = voucherTemplate;
            setting.StoreUrl = storeUrl;
            return Task.CompletedTask;
        }, cancellationToken);
    }

    private async Task<CartReminderSettingsResponse> UpdateAsync(
        Guid companyId, Guid userId, Func<CartReminderSetting, Task> apply, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var setting = await settingRepository.GetWhere(s => s.CompanyId == companyId).FirstOrDefaultAsync(cancellationToken);
        if (setting is null)
        {
            setting = new CartReminderSetting { Id = Guid.NewGuid(), CompanyId = companyId, CreatedUserId = userId, CreatedDate = now };
            await settingRepository.AddAsync(setting);
        }

        await apply(setting);
        setting.LastUpdatedUserId = userId;
        setting.UpdatedDate = now;
        await settingRepository.SaveChangesAsync();

        logger.LogInformation(
            "Sepet Hatırlatma ayarı kaydedildi. CompanyId={CompanyId}, IsEnabled={IsEnabled}, DelayMinutes={DelayMinutes}, UserId={UserId}",
            companyId, setting.IsEnabled, setting.DelayMinutes, userId);
        return await BuildResponseAsync(companyId, setting, cancellationToken);
    }

    /// <summary>Kategori ve marka kodları siteye aittir; site değişince çek yanlış kategoriye açılmasın.</summary>
    private async Task ClearVoucherScopesAsync(Guid companyId, CancellationToken cancellationToken)
    {
        // Aynı bağlamda izlenir; ayarla birlikte kaydedilir.
        var voucher = await voucherRepository.GetWhere(v => v.CompanyId == companyId).FirstOrDefaultAsync(cancellationToken);
        if (voucher is null)
            return;

        voucher.CategoryCode = null;
        voucher.CategoryName = null;
        voucher.BrandCode = null;
        voucher.BrandName = null;
    }

    private async Task<CartReminderSettingsResponse> BuildResponseAsync(Guid companyId, CartReminderSetting? setting, CancellationToken cancellationToken)
    {
        var sourceCodes = sourceResolver.SupportedCodes;
        var smsCodes = CartReminderCodes.SmsProviders.All;
        var current = setting ?? new CartReminderSetting();
        var voucher = await voucherRepository.GetWhere(v => v.CompanyId == companyId, tracking: false).FirstOrDefaultAsync(cancellationToken);

        return new CartReminderSettingsResponse(
            current.IsEnabled,
            current.SourceCompanyExtensionId,
            current.SmsCompanyExtensionId,
            current.ActivatedDate,
            current.DelayMinutes,
            FormatTime(current.SendStart),
            FormatTime(current.SendEnd),
            current.RequiresSmsPermission,
            current.MinimumOrderAmount,
            current.PhoneCooldownDays,
            current.Template,
            current.VoucherTemplate,
            current.StoreUrl,
            CartReminderVoucherMapper.ToResponse(voucher),
            (await referenceRepository.GetExtensionOptionsAsync(companyId, CartReminderCodes.ExtensionCategories.Website, sourceCodes, cancellationToken))
                .Select(o => o.IsSupported ? o with { Features = sourceResolver.GetFeatures(o.Code) } : o)
                .ToList(),
            await referenceRepository.GetExtensionOptionsAsync(companyId, CartReminderCodes.ExtensionCategories.SmsTerminal, smsCodes, cancellationToken),
            (await referenceRepository.GetAddableExtensionsAsync(companyId, CartReminderCodes.ExtensionCategories.Website, sourceCodes, cancellationToken))
                .Select(o => o with { Features = sourceResolver.GetFeatures(o.Code) })
                .ToList(),
            await referenceRepository.GetAddableExtensionsAsync(companyId, CartReminderCodes.ExtensionCategories.SmsTerminal, smsCodes, cancellationToken),
            CartReminderMessageRenderer.Placeholders.ToList());
    }

    /// <summary>Seçim boşsa geçerlidir (uygulama kapalıyken site ya da SMS terminali seçilmemiş olabilir).</summary>
    private async Task<bool> IsValidExtensionAsync(
        Guid companyId, Guid? companyExtensionId, string categoryCode, IReadOnlyCollection<string> supportedCodes, bool requireUsable, CancellationToken cancellationToken)
        => companyExtensionId is not { } id
           || CartReminderSourceResolver.IsValid(
               await referenceRepository.GetCompanyExtensionAsync(id, cancellationToken), companyId, categoryCode, supportedCodes, requireUsable);

    private static string ParseTemplate(string? value)
    {
        var template = CartReminderText.TrimToNull(value) ?? throw CartReminderErrors.TemplateRequired;
        return template.Length <= CartReminderMessageRenderer.MaxLength
            ? template
            : throw CartReminderErrors.TemplateTooLong(CartReminderMessageRenderer.MaxLength);
    }

    private static bool IsWebAddress(string value)
        => value.Length <= MaxStoreUrlLength
           && Uri.TryCreate(value, UriKind.Absolute, out var uri)
           && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static TimeOnly ParseTime(string? value)
        => TimeOnly.TryParseExact(value, CartReminderCodes.Defaults.TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time
            : throw CartReminderErrors.SendHoursInvalid;

    private static string FormatTime(TimeOnly time)
        => time.ToString(CartReminderCodes.Defaults.TimeFormat, CultureInfo.InvariantCulture);
}
