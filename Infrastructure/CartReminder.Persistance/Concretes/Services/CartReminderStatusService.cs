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
using CartReminder.Persistance.Concretes.Services.Common;
using Microsoft.EntityFrameworkCore;
using Statuses = CartReminder.Domain.Constants.CartReminderCodes.MessageStatuses;

namespace CartReminder.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class CartReminderStatusService(
    ICartReminderReferenceRepository referenceRepository,
    ICartReminderRepository<CartReminderSetting> settingRepository,
    ICartReminderRepository<CartReminderVoucherSetting> voucherRepository,
    ICartReminderRepository<CartReminderMessage> messageRepository,
    ICartReminderRepository<CartReminderSyncState> stateRepository,
    CartReminderSourceResolver sourceResolver) : ICartReminderStatusService
{
    /// <summary>Gönderim sayılarının dönemi (gün).</summary>
    private const int CountDays = 7;

    /// <inheritdoc />
    public async Task<CartReminderStatusResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var setting = await settingRepository.GetWhere(s => s.CompanyId == companyId, tracking: false).FirstOrDefaultAsync(cancellationToken);

        var warnings = new List<string>();
        var isEnabled = setting?.IsEnabled ?? false;
        if (!isEnabled)
            warnings.Add("Uygulama kapalı; ödemesi bulunmayan siparişlere SMS gönderilmiyor.");

        var isSourceReady = await CheckExtensionAsync(
            companyId, setting?.SourceCompanyExtensionId, CartReminderCodes.ExtensionCategories.Website, sourceResolver.SupportedCodes,
            "E-ticaret sitesi", warnings, cancellationToken);
        var isSmsReady = await CheckExtensionAsync(
            companyId, setting?.SmsCompanyExtensionId, CartReminderCodes.ExtensionCategories.SmsTerminal, CartReminderCodes.SmsProviders.All,
            "SMS terminali", warnings, cancellationToken);

        var state = setting?.SourceCompanyExtensionId is { } sourceId
            ? await stateRepository.GetWhere(s => s.SourceCompanyExtensionId == sourceId, tracking: false).FirstOrDefaultAsync(cancellationToken)
            : null;
        if (isEnabled && state?.LastRunStatus == CartReminderCodes.SyncStatuses.Failed)
            warnings.Add($"Son taramada siteden siparişler okunamadı: {state.LastErrorMessage}");

        var isVoucherEnabled = await voucherRepository
            .GetWhere(v => v.CompanyId == companyId, tracking: false)
            .Select(v => v.IsEnabled)
            .FirstOrDefaultAsync(cancellationToken);

        var messages = messageRepository.GetWhere(m => m.CompanyId == companyId, tracking: false);
        var since = DateTime.UtcNow.AddDays(-CountDays);
        var todayStart = CartReminderTime.TodayStartUtc();
        var counts = (await messages
                .Where(m => m.CreatedDate >= since)
                .GroupBy(m => m.StatusCode)
                .Select(g => new { StatusCode = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken))
            .ToDictionary(c => c.StatusCode, c => c.Count);
        var sentTodayCount = await messages.CountAsync(m => m.StatusCode == Statuses.Sent && m.SentDate >= todayStart, cancellationToken);

        var voucherFailures = messages.Where(m => m.CreatedDate >= since && m.VoucherError != null);
        var voucherFailedCount = await voucherFailures.CountAsync(cancellationToken);
        var lastVoucherError = voucherFailedCount == 0
            ? null
            : await voucherFailures.OrderByDescending(m => m.UpdatedDate).Select(m => m.VoucherError).FirstOrDefaultAsync(cancellationToken);

        return new CartReminderStatusResponse(
            warnings.Count == 0,
            isEnabled,
            isSourceReady,
            isSmsReady,
            isVoucherEnabled,
            state?.LastRunDate,
            state?.LastRunStatus switch
            {
                CartReminderCodes.SyncStatuses.Succeeded => "succeeded",
                CartReminderCodes.SyncStatuses.Failed => "failed",
                _ => null,
            },
            state?.LastErrorMessage,
            counts.GetValueOrDefault(Statuses.Waiting),
            sentTodayCount,
            counts.GetValueOrDefault(Statuses.Sent),
            counts.GetValueOrDefault(Statuses.Failed),
            counts.GetValueOrDefault(Statuses.Skipped),
            voucherFailedCount,
            lastVoucherError,
            warnings);
    }

    /// <summary>Eklentinin hazır olup olmadığını söyler; değilse nedenini uyarılara ekler.</summary>
    private async Task<bool> CheckExtensionAsync(
        Guid companyId,
        Guid? companyExtensionId,
        string categoryCode,
        IReadOnlyCollection<string> supportedCodes,
        string label,
        List<string> warnings,
        CancellationToken cancellationToken)
    {
        if (companyExtensionId is not { } id)
        {
            warnings.Add($"{label} seçilmedi.");
            return false;
        }

        var extension = await referenceRepository.GetCompanyExtensionAsync(id, cancellationToken);
        var warning = extension switch
        {
            _ when !CartReminderSourceResolver.IsValid(extension, companyId, categoryCode, supportedCodes, requireUsable: false)
                => $"{label}: seçili eklenti artık kullanılamıyor; ayarlardan yeniden seçin.",
            { IsUsable: false } => $"{label} ({extension.Name}) şirkette kapalı; Eklentiler ekranından açılmalıdır.",
            // Testi geçmeyen bağlantıdan veri alınmaz (MarketplaceCredentialProvider); sipariş okunamadan SMS gitmez.
            { IsConnectionReady: false, IsConnectionTestPassed: false }
                => $"{label} ({extension.Name}): bağlantı testi başarısız; Kurulum Sihirbazı'ndan yeniden test edin.",
            { IsConnectionReady: false } => $"{label} ({extension.Name}): bağlantı test edilmedi; Kurulum Sihirbazı'ndan test edin.",
            _ => null,
        };

        if (warning is not null)
            warnings.Add(warning);
        return warning is null;
    }
}
