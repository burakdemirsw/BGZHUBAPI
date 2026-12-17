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
using Microsoft.EntityFrameworkCore;

namespace CartReminder.Persistance.Concretes.Services.Common;

/// <summary>
/// Sitenin kaynağını ve çek sağlayıcısını eklentinin koduyla seçer. Desteklenen siteler DI'a kayıtlı kaynaklardır; yeni site
/// (ikas, Shopify) eklenince burada ve panelde bir şey değişmez.
/// </summary>
public sealed class CartReminderSourceResolver(
    ICartReminderReferenceRepository referenceRepository,
    ICartReminderRepository<CartReminderSetting> settingRepository,
    IEnumerable<ICartReminderOrderSource> sources,
    IEnumerable<ICartReminderVoucherProvider> voucherProviders)
{
    /// <summary>Uygulamanın çalışabildiği e-ticaret siteleri.</summary>
    public IReadOnlyCollection<string> SupportedCodes { get; } = sources.Select(s => s.ProviderCode).Distinct().ToArray();

    public ICartReminderOrderSource GetSource(string providerCode)
        => sources.FirstOrDefault(s => s.ProviderCode == providerCode) ?? throw CartReminderErrors.SourceExtensionInvalid;

    public ICartReminderVoucherProvider GetVoucherProvider(string providerCode)
        => voucherProviders.FirstOrDefault(p => p.ProviderCode == providerCode) ?? throw CartReminderErrors.VoucherNotSupported;

    /// <summary>Sitenin uygulamada desteklediği özellikler (panel alanları buna göre gösterir); desteklenmeyen sitede null.</summary>
    public CartReminderSiteFeatures? GetFeatures(string providerCode)
    {
        var code = CartReminderText.NormalizeCode(providerCode);
        if (sources.FirstOrDefault(s => s.ProviderCode == code) is not { } source)
            return null;

        var voucher = voucherProviders.FirstOrDefault(p => p.ProviderCode == code);
        return new CartReminderSiteFeatures(
            source.HasOrderNumber,
            source.CanSendByNumber,
            voucher is not null,
            voucher?.Options ?? [],
            voucher?.CategoryLabel ?? CartReminderCustomerCoupons.Category,
            voucher?.Note);
    }

    /// <summary>Şirketin ayarında seçili ve şirkette açık olan site; yoksa hata.</summary>
    public async Task<CartReminderCompanyExtensionInfo> GetSelectedSiteAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var sourceId = await GetSelectedSiteIdAsync(companyId, cancellationToken) ?? throw CartReminderErrors.SourceNotSelected;
        return await FindUsableAsync(companyId, sourceId, CartReminderCodes.ExtensionCategories.Website, SupportedCodes, cancellationToken)
               ?? throw CartReminderErrors.SourceExtensionInvalid;
    }

    /// <summary>Şirketin ayarında seçili ve şirkette açık olan site; seçilmemişse ya da kullanılamıyorsa null.</summary>
    public async Task<CartReminderCompanyExtensionInfo?> FindSelectedSiteAsync(Guid companyId, CancellationToken cancellationToken)
        => await GetSelectedSiteIdAsync(companyId, cancellationToken) is { } sourceId
            ? await FindUsableAsync(companyId, sourceId, CartReminderCodes.ExtensionCategories.Website, SupportedCodes, cancellationToken)
            : null;

    /// <summary>Şirketin ayarında seçili ve şirkette açık olan SMS terminalinin kodu; yoksa hata.</summary>
    public async Task<string> GetSelectedSmsProviderAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var smsId = await settingRepository
            .GetWhere(s => s.CompanyId == companyId, tracking: false)
            .Select(s => s.SmsCompanyExtensionId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw CartReminderErrors.SmsExtensionInvalid;

        var extension = await FindUsableAsync(
            companyId, smsId, CartReminderCodes.ExtensionCategories.SmsTerminal, CartReminderCodes.SmsProviders.All, cancellationToken);
        return extension?.Code ?? throw CartReminderErrors.SmsExtensionInvalid;
    }

    /// <summary>Eklenti şirketin mi, istenen kategoride ve desteklenen kodda mı; istenirse şirkette açık mı.</summary>
    public static bool IsValid(
        CartReminderCompanyExtensionInfo? extension, Guid companyId, string categoryCode, IReadOnlyCollection<string> supportedCodes, bool requireUsable)
        => extension is not null
           && extension.CompanyId == companyId
           && string.Equals(extension.CategoryCode, categoryCode, StringComparison.OrdinalIgnoreCase)
           && supportedCodes.Contains(extension.Code)
           && (!requireUsable || extension.IsUsable);

    private Task<Guid?> GetSelectedSiteIdAsync(Guid companyId, CancellationToken cancellationToken)
        => settingRepository
            .GetWhere(s => s.CompanyId == companyId, tracking: false)
            .Select(s => s.SourceCompanyExtensionId)
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<CartReminderCompanyExtensionInfo?> FindUsableAsync(
        Guid companyId, Guid companyExtensionId, string categoryCode, IReadOnlyCollection<string> supportedCodes, CancellationToken cancellationToken)
    {
        var extension = await referenceRepository.GetCompanyExtensionAsync(companyExtensionId, cancellationToken);
        return IsValid(extension, companyId, categoryCode, supportedCodes, requireUsable: true) ? extension : null;
    }
}
