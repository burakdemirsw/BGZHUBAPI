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

// ══════════════════════════════════════════════════════════════════════════════
// TEMPLATE MAIL REQUEST DTO'LARI
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>Kayıt hoş geldin maili gönderim isteği.</summary>
public record SendRegisterMailRequest(
    Guid MailSettingId,
    string To,
    string UserName,
    string Email,
    string RegisterDate,
    string LoginUrl);

/// <summary>Ticimax sipariş alındı maili gönderim isteği.</summary>
public record SendOrderReceivedMailRequest(
    Guid MailSettingId,
    string To,
    string UserName,
    string OrderNumber,
    string CustomerName,
    string OrderTotal,
    string OrderDate,
    string DetailUrl);

/// <summary>Talep alındı maili gönderim isteği.</summary>
public record SendRequestReceivedMailRequest(
    Guid MailSettingId,
    string To,
    string UserName,
    string RequestNumber,
    string RequestCategory,
    string RequestPriority,
    string RequestDate,
    string DetailUrl);

/// <summary>Sosyal medya hesabı bağlandı maili gönderim isteği.</summary>
public record SendSocialMediaConnectedMailRequest(
    Guid MailSettingId,
    string To,
    string UserName,
    string Platform,
    string AccountName,
    string ConnectedDate,
    string DetailUrl);

/// <summary>Entegrasyon hesabı bağlandı maili gönderim isteği.</summary>
public record SendIntegrationConnectedMailRequest(
    Guid MailSettingId,
    string To,
    string UserName,
    string IntegrationName,
    string AccountName,
    string ConnectedDate,
    string DetailUrl);

/// <summary>Abonelik değiştirildi maili gönderim isteği.</summary>
public record SendSubsChangedMailRequest(
    Guid MailSettingId,
    string To,
    string UserName,
    string PreviousPlan,
    string NewPlan,
    string EffectiveDate,
    string DetailUrl);

/// <summary>Abonelik iptal edildi maili gönderim isteği.</summary>
public record SendSubsCancelledMailRequest(
    Guid MailSettingId,
    string To,
    string UserName,
    string PlanName,
    string CancellationDate,
    string EndDate,
    string DetailUrl);

/// <summary>Ödeme alındı maili gönderim isteği.</summary>
public record SendPaymentReceivedMailRequest(
    Guid MailSettingId,
    string To,
    string UserName,
    string TransactionId,
    string PlanName,
    string Amount,
    string PaymentDate,
    string DetailUrl);
