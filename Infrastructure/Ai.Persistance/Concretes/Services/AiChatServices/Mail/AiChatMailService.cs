#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Ai.Application.DTOs.Report;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.Reports;
using Application.DTOs.MailSetting;
using Application.Repositories;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Mail;

/// <inheritdoc />
internal sealed class AiChatMailService(
    IConversationService conversationService,
    IMessageRepository messageRepository,
    IUserRepository userRepository,
    IAiChatExportService exportService,
    IAiReportService reportService,
    IAiChatAttachmentService attachmentService,
    AiCompanyMailLimit mailLimit,
    AiChatMailer mailer,
    ILogger<AiChatMailService> logger) : IAiChatMailService
{
    private const int NoteMaxLength = 500;
    private const int SubjectQuestionLength = 80;
    private const int MaxAttachmentBytes = 10 * 1024 * 1024;
    private const string DefaultSubject = "AI Sohbet cevabı";
    private const string ArchiveName = "dosyalar.zip";

    private sealed record Answer(string? Text, string? PayloadJson, DateTime CreatedDate);

    /// <inheritdoc />
    public async Task<AiChatMailResponse> SendAnswerAsync(Guid userId, SendAiChatAnswerMailRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyId = await conversationService.GetAccessibleConversationCompanyIdAsync(userId, request.ConversationId);
        var answer = await FindAnswerAsync(request, cancellationToken) ?? throw AppErrors.AiChatMailAnswerNotFound;
        var note = ValidateNote(request.Note);
        var sender = await userRepository.GetWhere(user => user.Id == userId, tracking: false).FirstAsync(cancellationToken);
        var recipients = request.ToSelf
            ? [SelfAddress(sender)]
            : await ValidateRecipientsAsync(companyId, request.Recipients, request.AllowExternal, cancellationToken);
        await mailLimit.EnsureAsync(companyId, recipients.Count, cancellationToken);

        var preparedFiles = await attachmentService.GetFilesAsync(companyId, request.MessageId, cancellationToken);
        var attachment = preparedFiles.Count > 0
            ? ToAttachment(preparedFiles)
            : await TryExportAsync(userId, request, answer.PayloadJson, cancellationToken);
        if (string.IsNullOrWhiteSpace(answer.Text) && attachment is null)
            throw AppErrors.AiChatMailAnswerNotFound;

        var question = await FindQuestionAsync(request.ConversationId, answer.CreatedDate, cancellationToken);
        var body = AiChatMailComposer.Compose(new AiChatMailContent(answer.Text ?? string.Empty, AiReportMapper.FullName(sender), note, question, DescribeAttachment(attachment, preparedFiles.Count)));
        var subject = BuildSubject(request.Subject, question);

        var mail = await mailer.SendAsync(
            new AiChatMailRequest(companyId, request.ConversationId, request.MessageId, AiChatMailKinds.Answer, sender, recipients, subject, body, attachment),
            cancellationToken);

        return mail.SentCount == 0
            ? throw AppErrors.AiChatMailFailed
            : new AiChatMailResponse(mail.Status, mail.SentCount, mail.HasAttachment, mail.ErrorMessage);
    }

    private async Task<Answer?> FindAnswerAsync(SendAiChatAnswerMailRequest request, CancellationToken cancellationToken)
    {
        var source = nameof(AiMessageSource.assistant);
        return await messageRepository
            .GetWhere(message => message.Id == request.MessageId && message.ConversationId == request.ConversationId && message.Source == source, tracking: false)
            .Select(message => new Answer(message.MessageContent, message.RenderPayloadJson, message.CreatedDate))
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>Cevabın sorusu: cevaptan önceki son kullanıcı mesajı.</summary>
    private async Task<string?> FindQuestionAsync(Guid conversationId, DateTime answerDate, CancellationToken cancellationToken)
    {
        var source = nameof(AiMessageSource.user);
        var question = await messageRepository
            .GetWhere(message => message.ConversationId == conversationId && message.Source == source && message.CreatedDate <= answerDate, tracking: false)
            .OrderByDescending(message => message.CreatedDate)
            .Select(message => message.MessageContent)
            .FirstOrDefaultAsync(cancellationToken);

        return string.IsNullOrWhiteSpace(question) ? null : question.Trim();
    }

    private static string? DescribeAttachment(OutgoingMailAttachment? attachment, int preparedFileCount) => (attachment, preparedFileCount) switch
    {
        (null, _) => null,
        (_, 0) => "Listenin tamamı ekteki Excel dosyasındadır.",
        (_, 1) => "Hazırlanan dosya ektedir.",
        _ => "Hazırlanan dosyalar ekteki arşivdedir."
    };

    /// <summary>AI'nın hazırladığı dosya; birden çoksa hepsi tek arşivde. Mail sınırını aşan dosya eklenmez.</summary>
    private static OutgoingMailAttachment? ToAttachment(List<AiChatAttachmentFile> files)
    {
        var attachment = files is [var file]
            ? new OutgoingMailAttachment(file.FileName, file.ContentType, file.Content)
            : new OutgoingMailAttachment(ArchiveName, "application/zip", Zip(files));
        return attachment.Content.Length <= MaxAttachmentBytes ? attachment : null;
    }

    private static byte[] Zip(List<AiChatAttachmentFile> files)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var file in files)
            {
                using var entry = archive.CreateEntry(file.FileName).Open();
                entry.Write(file.Content);
            }
        }
        return buffer.ToArray();
    }

    /// <summary>
    /// Cevaptaki rapor ya da liste bütün kayıtlarıyla Excel olarak eklenir; okunamazsa (eklenti kapandı, liste boşaldı) mail
    /// eksiz gider, yanıtta <see cref="AiChatMailResponse.HasAttachment"/> false döner.
    /// </summary>
    private async Task<OutgoingMailAttachment?> TryExportAsync(Guid userId, SendAiChatAnswerMailRequest request, string? payloadJson, CancellationToken cancellationToken)
    {
        var payload = ReadPayload(payloadJson);
        if (payload is null || (payload.Report is null && payload.Export is null))
            return null;

        try
        {
            var file = payload.Report is not null
                ? await reportService.ExportMessageAsync(userId, new AiReportMessageRequest(request.ConversationId, request.MessageId), cancellationToken)
                : await exportService.ExportAsync(userId, new AiChatExportRequest(request.ConversationId, request.MessageId), cancellationToken);

            return file.Content.Length <= MaxAttachmentBytes ? new OutgoingMailAttachment(file.FileName, file.ContentType, file.Content) : null;
        }
        catch (AppException ex)
        {
            logger.LogInformation("Cevap mailine liste eklenemedi: {ErrorCode}", ex.ErrorCode);
            return null;
        }
    }

    private static AiChatRenderPayload? ReadPayload(string? payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
            return null;

        try
        {
            return JsonSerializer.Deserialize<AiChatRenderPayload>(payloadJson);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Konu yazılmadıysa sorudan üretilir.</summary>
    private static string BuildSubject(string? requested, string? question)
    {
        var subject = AiChatMailer.NormalizeSubject(requested);
        if (subject.Length > 0)
            return subject;

        var asked = AiChatMailer.NormalizeSubject(question);
        if (asked.Length == 0)
            return DefaultSubject;

        return $"AI Sohbet: {(asked.Length <= SubjectQuestionLength ? asked : $"{asked[..SubjectQuestionLength].TrimEnd()}…")}";
    }

    /// <summary>"Bana gönder": adres istekten değil kullanıcının kaydından okunur.</summary>
    private static string SelfAddress(User sender)
    {
        var email = sender.Email?.Trim().ToLowerInvariant();
        return email is not null && AiReportRecipients.IsValid(email)
            ? email
            : throw AppErrors.AiChatMailInvalid("Hesabınızda geçerli bir mail adresi yok; alıcı seçerek gönderin.");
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
            throw AppErrors.AiChatMailInvalid($"Not en fazla {NoteMaxLength} karakter olabilir.");

        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
