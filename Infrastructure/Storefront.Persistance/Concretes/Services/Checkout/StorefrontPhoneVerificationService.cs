using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.Sms;

namespace Storefront.Persistance.Concretes.Services.Checkout;

/// <inheritdoc />
public class StorefrontPhoneVerificationService(
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    StorefrontSmsSender smsSender,
    ILogger<StorefrontPhoneVerificationService> logger) : IStorefrontPhoneVerificationService
{
    private const int CodeLength = 6;
    private const int MaxAttempts = 5;
    private const int MaxSends = 3;
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan RecentVerification = TimeSpan.FromMinutes(30);

    /// <inheritdoc />
    public bool IsVerified(StorefrontChatSession session, string phone)
        => string.Equals(session.VerifiedPhone, phone, StringComparison.Ordinal);

    /// <inheritdoc />
    public bool IsRecentlyVerified(StorefrontChatSession session, string phone)
        => IsVerified(session, phone) && session.PhoneVerifiedDate >= DateTime.UtcNow - RecentVerification;

    /// <inheritdoc />
    public bool HasPendingCode(StorefrontChatSession session, string phone)
        => session.PhoneCodeHash is not null
            && string.Equals(session.PhoneCodePhone, phone, StringComparison.Ordinal)
            && session.PhoneCodeExpireDate > DateTime.UtcNow
            && session.PhoneCodeAttemptCount < MaxAttempts;

    /// <inheritdoc />
    public async Task<StorefrontPhoneVerificationCard> SendCodeAsync(StorefrontWidget widget, StorefrontChatSession session, string phone, string? smsProviderCode = null, CancellationToken cancellationToken = default)
    {
        if (session.PhoneCodeSentCount >= MaxSends)
            throw StorefrontErrors.VerificationSendLimitReached;

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var site = StorefrontDomainRules.Split(widget.AllowedDomains).FirstOrDefault() ?? widget.Title;
        var message = $"{site} sipariş doğrulama kodunuz: {code}. Kod {(int)CodeLifetime.TotalMinutes} dakika geçerlidir. Kodu kimseyle paylaşmayın.";

        var result = await smsSender.SendAsync(
            new StorefrontSms(widget.CompanyId, session.Id, StorefrontCodes.SmsTypes.VerificationCode, phone, message, smsProviderCode, Secret: code),
            cancellationToken);
        if (!result.IsSuccess)
        {
            // Telefon ve kod loga yazılmaz.
            logger.LogWarning("Storefront doğrulama SMS'i gönderilemedi: SessionId={SessionId}, ErrorCode={ErrorCode}, Error={Error}",
                session.Id, result.ErrorCode, result.ErrorMessage);
            throw StorefrontErrors.VerificationSendFailed;
        }

        var now = DateTime.UtcNow;
        session.PhoneCodeHash = HashCode(session.Id, code);
        session.PhoneCodePhone = phone;
        session.PhoneCodeExpireDate = now.Add(CodeLifetime);
        session.PhoneCodeAttemptCount = 0;
        session.PhoneCodeSentCount++;
        session.UpdatedDate = now;
        await sessionRepository.SaveChangesAsync();

        return GetPendingCard(session);
    }

    /// <inheritdoc />
    public StorefrontPhoneVerificationCard GetPendingCard(StorefrontChatSession session)
    {
        var remaining = session.PhoneCodeExpireDate is { } expire ? (int)Math.Max(0, (expire - DateTime.UtcNow).TotalSeconds) : 0;
        return new StorefrontPhoneVerificationCard(
            StorefrontContactRules.MaskMobile(session.PhoneCodePhone ?? string.Empty),
            remaining,
            session.PhoneCodeSentCount < MaxSends);
    }

    /// <inheritdoc />
    public async Task VerifyAsync(StorefrontChatSession session, string? code, CancellationToken cancellationToken = default)
    {
        if (session.PhoneCodeHash is null || session.PhoneCodePhone is null || session.PhoneCodeExpireDate is null)
            throw StorefrontErrors.VerificationCodeExpired;
        if (session.PhoneCodeAttemptCount >= MaxAttempts)
            throw StorefrontErrors.VerificationAttemptsExceeded;
        if (session.PhoneCodeExpireDate <= DateTime.UtcNow)
            throw StorefrontErrors.VerificationCodeExpired;

        var digits = new string((code ?? string.Empty).Where(char.IsDigit).ToArray());
        var matches = digits.Length == CodeLength
            && CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(HashCode(session.Id, digits)),
                Encoding.ASCII.GetBytes(session.PhoneCodeHash));

        var now = DateTime.UtcNow;
        session.UpdatedDate = now;
        if (!matches)
        {
            session.PhoneCodeAttemptCount++;
            await sessionRepository.SaveChangesAsync();
            throw session.PhoneCodeAttemptCount >= MaxAttempts
                ? StorefrontErrors.VerificationAttemptsExceeded
                : StorefrontErrors.VerificationCodeInvalid;
        }

        session.VerifiedPhone = session.PhoneCodePhone;
        session.PhoneVerifiedDate = now;
        session.PhoneCodeHash = null;
        session.PhoneCodePhone = null;
        session.PhoneCodeExpireDate = null;
        session.PhoneCodeAttemptCount = 0;
    }

    /// <summary>Kod oturuma bağlanarak özetlenir; aynı kod başka oturumda geçerli olmaz.</summary>
    private static string HashCode(Guid sessionId, string code)
        => StorefrontContactRules.Hash($"{sessionId:N}:{code}");
}
