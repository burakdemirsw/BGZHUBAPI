using System;

namespace Application.DTOs.MailSetting;

public record MailSettingResponse(
    Guid Id,
    string UserName,
    string Password,
    string? ApplicationPassword,
    string SmtpAddress,
    int SmtpPort,
    bool IsFirst,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateMailSettingRequest(
    string UserName,
    string Password,
    string? ApplicationPassword,
    string SmtpAddress,
    int SmtpPort,
    bool IsFirst);

public record UpdateMailSettingRequest(
    string UserName,
    string Password,
    string? ApplicationPassword,
    string SmtpAddress,
    int SmtpPort,
    bool IsFirst,
    bool IsBlocked);

public record SendMailRequest(
    Guid MailSettingId,
    string To,
    string Subject,
    string Body,
    bool IsHtml = true);

public record SendMailResponse(
    bool IsSent,
    string Message);
