using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Report;
using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Application.DTOs.MailSetting;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <param name="Sender">Gönderen kullanıcı; alıcı yanıtlayınca mail ona gider.</param>
internal sealed record AiReportMailRequest(AiReport Report, User Sender, List<string> Recipients, string? Note, AiReportRun Run, bool IsScheduled);

/// <summary>
/// Hazırlanmış raporu alıcılara gönderir ve gönderimi kaydeder. Her alıcıya ayrı mail gider: alıcılar birbirinin adresini
/// görmez, birinin hatası diğerini durdurmaz.
/// </summary>
internal sealed class AiReportMailer(
    IMailSettingService mailSettingService,
    IUserRepository userRepository,
    IAiReportDeliveryRepository deliveryRepository,
    IClientAppUrlResolver clientAppUrlResolver,
    AiReportPushNotifier pushNotifier,
    ILogger<AiReportMailer> logger)
{
    private const string SenderName = "BGZHUB Raporlar";
    private const string ReportPath = "ai-chat/saved-reports/";
    private const int DailyMailLimit = 200;
    private const int MaxErrorLength = 500;
    private const int MaxAttachmentBytes = 10 * 1024 * 1024;
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(45);

    /// <summary>Şirketin son 24 saatte gönderdiği mailler sınırı aşacaksa hata verir.</summary>
    internal async Task EnsureWithinDailyLimitAsync(Guid companyId, int recipientCount, CancellationToken cancellationToken)
    {
        var since = DateTime.UtcNow.AddDays(-1);
        var sent = await deliveryRepository
            .GetWhere(delivery => delivery.CompanyId == companyId && delivery.CreatedDate >= since, tracking: false)
            .SumAsync(delivery => delivery.SentCount, cancellationToken);

        if (sent + recipientCount > DailyMailLimit)
            throw AppErrors.AiReportMailLimitReached(DailyMailLimit);
    }

    internal async Task<AiReportDelivery> SendAsync(AiReportMailRequest request, CancellationToken cancellationToken)
    {
        var attachment = BuildAttachment(request);
        var viewers = await GetViewerEmailsAsync(request.Report, cancellationToken);
        var failed = new List<string>();

        foreach (var recipient in request.Recipients)
        {
            if (!await TrySendAsync(request, recipient, viewers.Contains(recipient), attachment, cancellationToken))
                failed.Add(recipient);
        }

        var delivery = await RecordAsync(request.Report, request.Sender.Id, request.IsScheduled, new AiReportDelivery
        {
            Status = ResolveStatus(request.Recipients.Count, failed.Count),
            Recipients = AiReportRecipients.Join(request.Recipients),
            SentCount = request.Recipients.Count - failed.Count,
            RowCount = request.Run.Table.Sheet.Rows.Count,
            ErrorMessage = failed.Count == 0 ? null : $"Ulaşmayan adresler: {string.Join(", ", failed)}"
        });

        await pushNotifier.NotifyDeliveryAsync(request.Report, request.Sender, request.Recipients.FindAll(recipient => !failed.Contains(recipient)), failed, request.IsScheduled, cancellationToken);
        return delivery;
    }

    /// <summary>Gönderimin sonucunu yazar; rapor, kullanıcı ve tarih alanları burada doldurulur.</summary>
    internal async Task<AiReportDelivery> RecordAsync(AiReport report, Guid userId, bool isScheduled, AiReportDelivery delivery)
    {
        var now = DateTime.UtcNow;
        delivery.Id = Guid.NewGuid();
        delivery.ReportId = report.Id;
        delivery.CompanyId = report.CompanyId;
        delivery.UserId = userId;
        delivery.IsScheduled = isScheduled;
        delivery.CreatedDate = now;
        delivery.UpdatedDate = now;
        if (delivery.ErrorMessage?.Length > MaxErrorLength)
            delivery.ErrorMessage = delivery.ErrorMessage[..MaxErrorLength];

        await deliveryRepository.AddAsync(delivery);
        await deliveryRepository.SaveChangesAsync();
        return delivery;
    }

    /// <summary>Gönderilemeyen zamanlanmış raporun sahibine bildirim ve mail ile haber verir; gönderilemezse yalnız loglanır.</summary>
    /// <param name="willRetry">Düzenli gönderim: sıradaki zamanında yeniden denenir.</param>
    internal async Task NotifyOwnerAsync(AiReport report, User owner, string reason, bool willRetry, CancellationToken cancellationToken)
    {
        await pushNotifier.NotifyFailureAsync(report, owner.Id, reason, cancellationToken);
        if (!AiReportRecipients.IsValid(owner.Email))
            return;

        var next = willRetry ? "Sıradaki gönderim zamanında yeniden denenecek." : "Göndermek için raporu yeniden zamanlayın.";
        var body = $"<p>Zamanlanmış \"{WebUtility.HtmlEncode(report.Name)}\" raporunuz gönderilemedi.</p>"
            + $"<p>{WebUtility.HtmlEncode(reason)}</p><p>{next}</p>";
        await TryDeliverAsync(new OutgoingMail(owner.Email, $"Rapor gönderilemedi: {report.Name}", body, SenderName), cancellationToken);
    }

    private async Task<bool> TrySendAsync(AiReportMailRequest request, string recipient, bool canOpen, OutgoingMailAttachment? attachment, CancellationToken cancellationToken)
    {
        var body = AiReportMailComposer.Compose(new AiReportMailContent(
            request.Report.Name,
            request.Run,
            AiReportMapper.FullName(request.Sender),
            request.Note,
            request.IsScheduled,
            attachment is not null,
            canOpen ? clientAppUrlResolver.BuildUrl($"{ReportPath}{request.Report.Id}") : null));

        var subject = request.Run.Range is { } range ? $"{request.Report.Name} ({range})" : request.Report.Name;
        var replyTo = MailAddress.TryCreate(request.Sender.Email, out _) ? request.Sender.Email : null;
        return await TryDeliverAsync(new OutgoingMail(recipient, subject, body, SenderName, replyTo, attachment), cancellationToken);
    }

    private async Task<bool> TryDeliverAsync(OutgoingMail mail, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(SendTimeout);
        try
        {
            // Alıcı adresi kişisel veridir, loga yazılmaz.
            var result = await mailSettingService.SendFromDefaultAsync(mail, timeout.Token);
            if (!result.IsSent)
                logger.LogWarning("Rapor maili gönderilemedi: {Message}", result.Message);

            return result.IsSent;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Rapor maili {Seconds} saniyede gönderilemedi.", SendTimeout.TotalSeconds);
            return false;
        }
        catch (Exception ex) when (ex is SmtpException or FormatException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Rapor maili gönderilemedi.");
            return false;
        }
    }

    /// <summary>Raporu panelde açabilen adresler: yazanın kendisi, rapor paylaşılmışsa şirketin kullanıcıları.</summary>
    private async Task<HashSet<string>> GetViewerEmailsAsync(AiReport report, CancellationToken cancellationToken)
    {
        var emails = await userRepository
            .GetWhere(user => user.CompanyId == report.CompanyId && !user.IsBlocked && (report.IsShared || user.Id == report.CreatedUserId), tracking: false)
            .Select(user => user.Email)
            .ToListAsync(cancellationToken);

        return emails.Where(email => !string.IsNullOrWhiteSpace(email)).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static string ResolveStatus(int recipientCount, int failedCount)
    {
        if (failedCount == 0)
            return AiReportDeliveryStatuses.Sent;

        return failedCount == recipientCount ? AiReportDeliveryStatuses.Failed : AiReportDeliveryStatuses.Partial;
    }

    private static OutgoingMailAttachment? BuildAttachment(AiReportMailRequest request)
    {
        if (request.Run.Table.Sheet.Rows.Count == 0)
            return null;

        var file = AiReportMapper.ToFile(request.Run, request.Report.Name);
        return file.Content.Length <= MaxAttachmentBytes ? new OutgoingMailAttachment(file.FileName, file.ContentType, file.Content) : null;
    }
}
