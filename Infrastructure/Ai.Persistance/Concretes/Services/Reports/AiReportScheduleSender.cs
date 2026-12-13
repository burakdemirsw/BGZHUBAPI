using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Report;
using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Application.DTOs.Billing;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>Saati gelen zamanlanmış raporları hazırlayıp gönderir.</summary>
/// <remarks>
/// Oturum yoktur: rapor, yazan kullanıcı adına ve şirketin araç izinleriyle okunur (izinler kullanıcı değil şirket
/// bazındadır). Şirket aracı ya da eklentiyi kapatırsa rapor hazırlanmaz; yazan kullanıcı engellenir ya da şirketten
/// ayrılırsa zamanlama kapanır.
/// </remarks>
internal sealed class AiReportScheduleSender(
    AiReportMailer mailer,
    IAiReportRunner reportRunner,
    IAiReportScheduleRepository scheduleRepository,
    IUserRepository userRepository,
    ISubscriptionServiceGate serviceGate,
    ILogger<AiReportScheduleSender> logger)
{
    private const int MaxAttempts = 3;
    private const string OwnerInactiveMessage = "Raporu yazan kullanıcı artık etkin değil; zamanlama kapatıldı.";
    private const string AllBlockedMessage = "Zamanlamadaki alıcıların hepsi engellenmiş kullanıcı.";
    private const string UnexpectedMessage = "Rapor hazırlanırken beklenmeyen bir hata oluştu.";
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(15);

    /// <summary>İşlenen rapor adedini döner.</summary>
    internal async Task<int> SendDueAsync(int maxReports, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var stoppedCompanyIds = await serviceGate.GetStoppedCompanyIdsAsync(AppCodes.AiChat, cancellationToken);
        var dueIds = await scheduleRepository
            .GetWhere(schedule => schedule.IsActive && schedule.NextRunDate <= now
                && !stoppedCompanyIds.Contains(schedule.Report.CompanyId), tracking: false)
            .OrderBy(schedule => schedule.NextRunDate)
            .Select(schedule => schedule.Id)
            .Take(maxReports)
            .ToListAsync(cancellationToken);

        var processed = 0;
        foreach (var scheduleId in dueIds)
        {
            if (await ProcessAsync(scheduleId, cancellationToken))
                processed++;
        }

        return processed;
    }

    /// <summary>Tek zamanlamayı işler; bu arada değiştirilmiş ya da silinmişse false.</summary>
    private async Task<bool> ProcessAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        var schedule = await scheduleRepository
            .GetWhere(item => item.Id == scheduleId && item.IsActive, tracking: false)
            .Include(item => item.Report).ThenInclude(report => report.CreatedUser)
            .Include(item => item.Report).ThenInclude(report => report.Company)
            .FirstOrDefaultAsync(cancellationToken);

        // Rapor hazırlanırken API kapanırsa ya da kaynak okunamazsa 15 dakika sonra yeniden denenir.
        if (schedule is null || !await MoveNextAsync(schedule, DateTime.UtcNow + RetryDelay, schedule.FailedAttempts + 1, cancellationToken))
            return false;

        var report = schedule.Report;
        if (report.CreatedUser is not { IsBlocked: false } owner || owner.CompanyId != report.CompanyId || report.Company is not { IsBlocked: false })
        {
            await DeactivateAsync(schedule, cancellationToken);
            return true;
        }

        try
        {
            await SendAsync(schedule, owner, cancellationToken);
        }
        catch (AppException ex)
        {
            await HandleFailureAsync(schedule, owner, ex.Message, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Zamanlanmış rapor gönderilemedi. ScheduleId={ScheduleId}", scheduleId);
            await HandleFailureAsync(schedule, owner, UnexpectedMessage, cancellationToken);
        }

        return true;
    }

    private async Task SendAsync(AiReportSchedule schedule, User owner, CancellationToken cancellationToken)
    {
        var report = schedule.Report;
        var recipients = await ExcludeBlockedUsersAsync(report.CompanyId, AiReportRecipients.Split(schedule.Recipients), cancellationToken);
        if (recipients.Count == 0)
            throw AppErrors.AiReportInvalidRequest(AllBlockedMessage);

        await mailer.EnsureWithinDailyLimitAsync(report.CompanyId, recipients.Count, cancellationToken);
        var run = await reportRunner.RunSavedAsync(report, new AiReportRunOptions(Refresh: true), cancellationToken);

        // Mail gitmeye başlamadan zamanlama tamamlanır: yarıda kalan gönderim aynı raporu ikinci kez yollamaz.
        if (!await CompleteAsync(schedule, cancellationToken))
            return;

        if (run.Table.Sheet.Rows.Count == 0 && schedule.SkipIfEmpty)
        {
            await mailer.RecordAsync(report, owner.Id, isScheduled: true, new AiReportDelivery
            {
                Status = AiReportDeliveryStatuses.Skipped,
                Recipients = AiReportRecipients.Join(recipients),
                RowCount = 0
            });
            return;
        }

        await mailer.SendAsync(new AiReportMailRequest(report, owner, recipients, schedule.Note, run, IsScheduled: true), cancellationToken);
    }

    /// <summary>Üç denemeden sonra bu gönderimden vazgeçilir; kayıt yazılır ve raporun sahibine haber verilir.</summary>
    private async Task HandleFailureAsync(AiReportSchedule schedule, User owner, string reason, CancellationToken cancellationToken)
    {
        // Sıra asıl zamanına alınmışsa (deneme sayısı sıfırlanmışsa) yeniden denenmez.
        var isWaitingRetry = schedule.FailedAttempts > 0;
        if (isWaitingRetry && schedule.FailedAttempts < MaxAttempts)
            return;

        if (isWaitingRetry && !await CompleteAsync(schedule, cancellationToken))
            return;

        await RecordFailureAsync(schedule, reason);
        await mailer.NotifyOwnerAsync(schedule.Report, owner, reason, AiReportScheduleTiming.IsRepeating(schedule.Frequency), cancellationToken);
    }

    /// <summary>
    /// Bu gönderimin sırasını kapatır: düzenli gönderim sıradaki zamanına alınır, tek seferlik zamanlama silinir. Zamanlama
    /// bu arada değiştiyse false.
    /// </summary>
    private async Task<bool> CompleteAsync(AiReportSchedule schedule, CancellationToken cancellationToken)
    {
        if (AiReportScheduleTiming.IsRepeating(schedule.Frequency))
            return await MoveNextAsync(schedule, AiReportScheduleCalculator.Next(schedule, DateTime.UtcNow), failedAttempts: 0, cancellationToken);

        schedule.FailedAttempts = 0;
        return await Unchanged(schedule).ExecuteDeleteAsync(cancellationToken) > 0;
    }

    /// <summary>Zamanlama okunduğundan beri değişmediyse sırasını yazar.</summary>
    private async Task<bool> MoveNextAsync(AiReportSchedule schedule, DateTime nextRunDate, int failedAttempts, CancellationToken cancellationToken)
    {
        var updated = await Unchanged(schedule)
            .ExecuteUpdateAsync(set => set
                .SetProperty(item => item.NextRunDate, nextRunDate)
                .SetProperty(item => item.FailedAttempts, failedAttempts), cancellationToken);

        if (updated == 0)
            return false;

        schedule.NextRunDate = nextRunDate;
        schedule.FailedAttempts = failedAttempts;
        return true;
    }

    private IQueryable<AiReportSchedule> Unchanged(AiReportSchedule schedule)
    {
        var (id, expected) = (schedule.Id, schedule.NextRunDate);
        return scheduleRepository.GetWhere(item => item.Id == id && item.IsActive && item.NextRunDate == expected);
    }

    private async Task DeactivateAsync(AiReportSchedule schedule, CancellationToken cancellationToken)
    {
        await scheduleRepository
            .GetWhere(item => item.Id == schedule.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.IsActive, false), cancellationToken);
        await RecordFailureAsync(schedule, OwnerInactiveMessage);
    }

    private Task RecordFailureAsync(AiReportSchedule schedule, string reason)
        => mailer.RecordAsync(schedule.Report, schedule.Report.CreatedUserId, isScheduled: true, new AiReportDelivery
        {
            Status = AiReportDeliveryStatuses.Failed,
            Recipients = schedule.Recipients,
            ErrorMessage = reason
        });

    /// <summary>Zamanlama kurulduktan sonra engellenen şirket kullanıcısına rapor gitmez.</summary>
    private async Task<List<string>> ExcludeBlockedUsersAsync(Guid companyId, List<string> recipients, CancellationToken cancellationToken)
    {
        var blocked = await userRepository
            .GetWhere(user => user.CompanyId == companyId && user.IsBlocked && recipients.Contains(user.Email), tracking: false)
            .Select(user => user.Email)
            .ToListAsync(cancellationToken);

        return recipients.FindAll(recipient => !blocked.Contains(recipient, StringComparer.OrdinalIgnoreCase));
    }
}
