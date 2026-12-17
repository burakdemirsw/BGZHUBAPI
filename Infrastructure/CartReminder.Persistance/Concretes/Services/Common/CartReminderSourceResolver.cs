using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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

    /// <summary>Şirketin ayarında seçili ve şirkette açık olan site; yoksa hata.</summary>
    public async Task<CartReminderCompanyExtensionInfo> GetSelectedSiteAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var sourceId = await settingRepository
            .GetWhere(s => s.CompanyId == companyId, tracking: false)
            .Select(s => s.SourceCompanyExtensionId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw CartReminderErrors.SourceNotSelected;

        return await FindUsableAsync(companyId, sourceId, CartReminderCodes.ExtensionCategories.Website, SupportedCodes, cancellationToken)
               ?? throw CartReminderErrors.SourceExtensionInvalid;
    }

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

    private async Task<CartReminderCompanyExtensionInfo?> FindUsableAsync(
        Guid companyId, Guid companyExtensionId, string categoryCode, IReadOnlyCollection<string> supportedCodes, CancellationToken cancellationToken)
    {
        var extension = await referenceRepository.GetCompanyExtensionAsync(companyExtensionId, cancellationToken);
        return IsValid(extension, companyId, categoryCode, supportedCodes, requireUsable: true) ? extension : null;
    }
}
