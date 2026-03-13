using System;

namespace Application.DTOs.MailSetting;

public record MailSettingResponse(
    Guid Id,
    Guid ApplicationId,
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
    Guid ApplicationId,
    string UserName,
    string Password,
    string? ApplicationPassword,
    string SmtpAddress,
    int SmtpPort,
    bool IsFirst);

public record UpdateMailSettingRequest(
    Guid ApplicationId,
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
