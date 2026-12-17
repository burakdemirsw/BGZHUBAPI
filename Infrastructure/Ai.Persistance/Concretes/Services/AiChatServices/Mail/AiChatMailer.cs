#nullable enable
using System;
using System.Collections.Generic;
using System.Net.Mail;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Report;
using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Ai.Persistance.Concretes.Services.Reports;
using Application.DTOs.MailSetting;
using Application.Services;
using Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Mail;

/// <summary><see cref="AiChatMail.Kind"/> değerleri.</summary>
internal static class AiChatMailKinds
{
    /// <summary>Cevabın altındaki "Mail ile gönder".</summary>
    internal const string Answer = "answer";

    /// <summary>Sohbette AI'ya yazdırılan mail (<c>send_mail</c>).</summary>
    internal const string Chat = "chat";
}

/// <summary>Gönderilecek AI Sohbet maili.</summary>
/// <param name="CompanyId">Sohbetin şirketi; günlük sınır ona sayılır.</param>
/// <param name="ConversationId">Sohbet.</param>
/// <param name="MessageId">Gönderilen cevap; AI'nın yazdığı mailde null.</param>
/// <param name="Kind"><see cref="AiChatMailKinds"/> değeri.</param>
/// <param name="Sender">Gönderen kullanıcı; alıcı yanıtlayınca mail ona gider.</param>
/// <param name="Recipients">Denetlenmiş adresler.</param>
/// <param name="Subject">Konu.</param>
/// <param name="HtmlBody">Mailin gövdesi (<see cref="AiChatMailComposer"/>).</param>
/// <param name="Attachment">Cevaptaki listenin Excel'i ya da AI'nın hazırladığı dosya; yoksa null.</param>
internal sealed record AiChatMailRequest(
    Guid CompanyId,
    Guid ConversationId,
    Guid? MessageId,
    string Kind,
    User Sender,
    List<string> Recipients,
    string Subject,
    string HtmlBody,
    OutgoingMailAttachment? Attachment = null);

/// <summary>
/// AI Sohbet mailini varsayılan mail hesabından gönderir ve gönderimi kaydeder (<see cref="AiChatMail"/>). Her alıcıya ayrı
/// mail gider: alıcılar birbirinin adresini görmez, birinin hatası diğerini durdurmaz. Gönderen adı kullanıcınındır, yanıt
/// adresi kullanıcının mailidir.
/// </summary>
internal sealed partial class AiChatMailer(IMailSettingService mailSettingService, IAiChatMailRepository mailRepository, ILogger<AiChatMailer> logger)
{
    internal const int MaxSubjectLength = 150;

    private const string FallbackSenderName = "BGZHUB AI Sohbet";
    private const int MaxErrorLength = 500;
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(45);

    /// <summary>Konu tek satırdır (satır sonu mail başlığını bozar) ve kısaltılır.</summary>
    internal static string NormalizeSubject(string? subject)
    {
        var line = WhitespacePattern().Replace(subject ?? string.Empty, " ").Trim();
        return line.Length <= MaxSubjectLength ? line : $"{line[..(MaxSubjectLength - 1)].TrimEnd()}…";
    }

    internal async Task<AiChatMail> SendAsync(AiChatMailRequest request, CancellationToken cancellationToken)
    {
        var senderName = AiReportMapper.FullName(request.Sender);
        var displayName = string.IsNullOrEmpty(senderName) ? FallbackSenderName : $"{senderName} (BGZHUB)";
        var replyTo = MailAddress.TryCreate(request.Sender.Email, out _) ? request.Sender.Email : null;
        var failed = new List<string>();

        foreach (var recipient in request.Recipients)
        {
            var mail = new OutgoingMail(recipient, request.Subject, request.HtmlBody, displayName, replyTo, request.Attachment);
            if (!await TryDeliverAsync(mail, cancellationToken))
                failed.Add(recipient);
        }

        var now = DateTime.UtcNow;
        var error = failed.Count == 0 ? null : $"Ulaşmayan adresler: {string.Join(", ", failed)}";
        var record = new AiChatMail
        {
            Id = Guid.NewGuid(),
            CompanyId = request.CompanyId,
            UserId = request.Sender.Id,
            ConversationId = request.ConversationId,
            MessageId = request.MessageId,
            Kind = request.Kind,
            Subject = request.Subject,
            Status = ResolveStatus(request.Recipients.Count, failed.Count),
            Recipients = AiReportRecipients.Join(request.Recipients),
            SentCount = request.Recipients.Count - failed.Count,
            HasAttachment = request.Attachment is not null,
            ErrorMessage = error?.Length > MaxErrorLength ? error[..MaxErrorLength] : error,
            CreatedDate = now,
            UpdatedDate = now
        };

        await mailRepository.AddAsync(record);
        await mailRepository.SaveChangesAsync();
        return record;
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
                logger.LogWarning("AI Sohbet maili gönderilemedi: {Message}", result.Message);

            return result.IsSent;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("AI Sohbet maili {Seconds} saniyede gönderilemedi.", SendTimeout.TotalSeconds);
            return false;
        }
        catch (Exception ex) when (ex is SmtpException or FormatException or InvalidOperationException)
        {
            logger.LogWarning(ex, "AI Sohbet maili gönderilemedi.");
            return false;
        }
    }

    private static string ResolveStatus(int recipientCount, int failedCount)
    {
        if (failedCount == 0)
            return AiReportDeliveryStatuses.Sent;

        return failedCount == recipientCount ? AiReportDeliveryStatuses.Failed : AiReportDeliveryStatuses.Partial;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespacePattern();
}
