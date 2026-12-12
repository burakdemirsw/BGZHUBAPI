using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Report;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Application.Repositories;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <inheritdoc />
internal sealed class AiReportMailService(
    AiReportAccess access,
    AiReportMailer mailer,
    IAiReportRunner reportRunner,
    IAiReportScheduleRepository scheduleRepository,
    IAiReportDeliveryRepository deliveryRepository,
    IUserRepository userRepository) : IAiReportMailService
{
    private const string SendTimeFormat = "HH:mm";
    private const int NoteMaxLength = 500;
    private const int MaxDeliveries = 20;

    /// <inheritdoc />
    public async Task<List<AiReportRecipientResponse>> GetRecipientsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await access.GetCompanyIdAsync(userId, cancellationToken);
        var users = await userRepository
            .GetWhere(user => user.CompanyId == companyId && !user.IsBlocked && user.Email != null, tracking: false)
            .OrderBy(user => user.Name)
            .ThenBy(user => user.LastName)
            .ToListAsync(cancellationToken);

        return [.. users
            .Where(user => AiReportRecipients.IsValid(user.Email.Trim()))
            .Select(user => new AiReportRecipientResponse(AiReportMapper.FullName(user), user.Email.Trim().ToLowerInvariant()))];
    }

    /// <inheritdoc />
    public async Task<AiReportDeliveryResponse> SendAsync(Guid userId, Guid reportId, SendAiReportRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var report = await access.FindVisibleAsync(userId, reportId, cancellationToken);
        var note = ValidateNote(request.Note);
        var recipients = await ValidateRecipientsAsync(report.CompanyId, request.Recipients, request.AllowExternal, cancellationToken);
        await mailer.EnsureWithinDailyLimitAsync(report.CompanyId, recipients.Count, cancellationToken);

        var period = AiReportPeriodGuard.ValidateOverride(request.Period, report.SupportsPeriod);
        var run = await reportRunner.RunSavedAsync(report, new AiReportRunOptions(period), cancellationToken);
        if (run.Table.Sheet.Rows.Count == 0)
            throw AppErrors.AiReportEmpty;

        var sender = await userRepository.GetWhere(user => user.Id == userId, tracking: false).FirstAsync(cancellationToken);
        var delivery = await mailer.SendAsync(new AiReportMailRequest(report, sender, recipients, note, run, IsScheduled: false), cancellationToken);
        return delivery.SentCount == 0 ? throw AppErrors.AiReportMailFailed : ToResponse(delivery, AiReportMapper.FullName(sender));
    }

    /// <inheritdoc />
    public async Task<List<AiReportDeliveryResponse>> GetDeliveriesAsync(Guid userId, Guid reportId, CancellationToken cancellationToken = default)
    {
        var report = await access.FindVisibleAsync(userId, reportId, cancellationToken);
        var isOwner = report.CreatedUserId == userId;

        // Alıcı adreslerini yalnız raporu yazan görür; paylaşılan raporda kullanıcı kendi gönderimlerini görür.
        var deliveries = await deliveryRepository
            .GetWhere(delivery => delivery.ReportId == reportId && (isOwner || delivery.UserId == userId), tracking: false)
            .OrderByDescending(delivery => delivery.CreatedDate)
            .Take(MaxDeliveries)
            .ToListAsync(cancellationToken);

        var userIds = deliveries.Select(delivery => delivery.UserId).Distinct().ToList();
        var names = await userRepository
            .GetWhere(user => userIds.Contains(user.Id), tracking: false)
            .ToDictionaryAsync(user => user.Id, AiReportMapper.FullName, cancellationToken);

        return deliveries.ConvertAll(delivery => ToResponse(delivery, names.GetValueOrDefault(delivery.UserId, string.Empty)));
    }

    /// <inheritdoc />
    public async Task<AiReportScheduleResponse> SaveScheduleAsync(Guid userId, Guid reportId, SaveAiReportScheduleRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var report = await access.FindOwnAsync(userId, reportId, cancellationToken);
        if (report.SupportsPeriod && AiReportAccess.ReadDefinition(report).Period is null)
            throw AppErrors.AiReportInvalidRequest("Sabit tarihli rapor zamanlanamaz; önce raporun dönemini seçin (ör. Dün, Geçen hafta).");

        var recipients = await ValidateRecipientsAsync(report.CompanyId, request.Recipients, request.AllowExternal, cancellationToken);
        var now = DateTime.UtcNow;
        var schedule = report.Schedule ?? new AiReportSchedule { Id = Guid.NewGuid(), ReportId = report.Id, CreatedDate = now };

        ApplyTiming(schedule, request);
        schedule.Recipients = AiReportRecipients.Join(recipients);
        schedule.Note = ValidateNote(request.Note);
        schedule.SkipIfEmpty = request.SkipIfEmpty;
        schedule.IsActive = request.IsActive;
        schedule.FailedAttempts = 0;
        schedule.NextRunDate = AiReportScheduleCalculator.Next(schedule, now);
        schedule.UpdatedDate = now;

        if (report.Schedule is null)
            await scheduleRepository.AddAsync(schedule);

        await scheduleRepository.SaveChangesAsync();
        return AiReportMapper.ToResponse(schedule);
    }

    /// <inheritdoc />
    public async Task DeleteScheduleAsync(Guid userId, Guid reportId, CancellationToken cancellationToken = default)
    {
        var report = await access.FindOwnAsync(userId, reportId, cancellationToken);
        if (report.Schedule is null)
            return;

        scheduleRepository.Remove(report.Schedule);
        await scheduleRepository.SaveChangesAsync();
    }

    /// <summary>Şirket kullanıcısı olmayan adres, kullanıcı açıkça onaylamadıysa kabul edilmez.</summary>
    private async Task<List<string>> ValidateRecipientsAsync(Guid companyId, List<string>? requested, bool allowExternal, CancellationToken cancellationToken)
    {
        var recipients = AiReportRecipients.Normalize(requested);
        var companyEmails = await userRepository
            .GetWhere(user => user.CompanyId == companyId && !user.IsBlocked && recipients.Contains(user.Email), tracking: false)
            .Select(user => user.Email)
            .ToListAsync(cancellationToken);

        var external = recipients.FindAll(recipient => !companyEmails.Contains(recipient, StringComparer.OrdinalIgnoreCase));
        return external.Count == 0 || allowExternal ? recipients : throw AppErrors.AiReportExternalRecipients(string.Join(", ", external));
    }

    private static string? ValidateNote(string? note)
    {
        var trimmed = note?.Trim();
        if (trimmed?.Length > NoteMaxLength)
            throw AppErrors.AiReportInvalidRequest($"Not en fazla {NoteMaxLength} karakter olabilir.");

        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static void ApplyTiming(AiReportSchedule schedule, SaveAiReportScheduleRequest request)
    {
        if (!TimeOnly.TryParseExact(request.SendTime, SendTimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var sendTime))
            throw AppErrors.AiReportInvalidRequest("Gönderim saatini seçin (ör. 08:30).");

        var (dayOfWeek, dayOfMonth) = request.Frequency switch
        {
            AiReportFrequencies.Daily => ((int?)null, (int?)null),
            AiReportFrequencies.Weekly => (EnsureInRange(request.DayOfWeek, 7, "Haftanın gününü seçin."), null),
            AiReportFrequencies.Monthly => (null, EnsureInRange(request.DayOfMonth, 31, "Ayın gününü seçin.")),
            _ => throw AppErrors.AiReportInvalidRequest("Gönderim sıklığını seçin.")
        };

        schedule.Frequency = request.Frequency;
        schedule.DayOfWeek = dayOfWeek;
        schedule.DayOfMonth = dayOfMonth;
        schedule.SendMinute = sendTime.Hour * 60 + sendTime.Minute;
    }

    private static int? EnsureInRange(int? day, int max, string message)
        => day >= 1 && day <= max ? day : throw AppErrors.AiReportInvalidRequest(message);

    private static AiReportDeliveryResponse ToResponse(AiReportDelivery delivery, string userName)
        => new(
            delivery.CreatedDate,
            delivery.Status,
            AiReportRecipients.Split(delivery.Recipients),
            delivery.IsScheduled,
            userName,
            delivery.RowCount,
            delivery.ErrorMessage);
}
