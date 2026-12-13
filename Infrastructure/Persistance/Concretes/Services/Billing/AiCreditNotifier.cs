#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.MailSetting;
using Application.DTOs.PushNotification;
using Application.DTOs.RoleUser;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Persistance.Context;

namespace Persistance.Concretes.Services.Billing
{
    /// <summary>Aboneliğim'in telefon bildirimi tipleri.</summary>
    public static class BillingPushTypes
    {
        public const string AppCode = "BILLING";
        public const string MenuUrl = "/subscription";
        public const string AiCredit = "BL_AI_CREDIT";
    }

    /// <summary>Kredi bildirimini Aboneliğim menüsüne yetkili kullanıcılar alır.</summary>
    public sealed class BillingPushNotificationTypeProvider : IPushNotificationTypeProvider
    {
        public string AppCode => BillingPushTypes.AppCode;

        public string AppName => "Abonelik";

        public int SortOrder => 90;

        public IReadOnlyList<PushNotificationTypeDefinition> Types { get; } =
        [
            new(BillingPushTypes.AiCredit,
                "AI krediniz azaldı / bitti",
                "AI krediniz azaldığında ve bittiğinde birer kez gelir. Kredi bitince yapay zekâ cevap vermez; Aboneliğim'den kredi yükleyince yeniden çalışır.",
                BillingPushTypes.MenuUrl,
                IsDefaultEnabled: true,
                SortOrder: 1)
        ];
    }

    /// <inheritdoc />
    public sealed class AiCreditNotifier(
        AIMessageDbContext context,
        IMailSettingService mailSettingService,
        IPushNotificationPublisher pushPublisher,
        IOptions<PayTrOptions> payTrOptions,
        ILogger<AiCreditNotifier> logger) : IAiCreditNotifier
    {
        private const int MaxMailRecipients = 5;

        /// <inheritdoc />
        public async Task NotifyAsync(Guid companyId, byte alertLevel, AiCreditStatus status, CancellationToken cancellationToken = default)
        {
            var isExhausted = alertLevel == AiCreditAlertLevels.Exhausted;
            var title = isExhausted ? "AI krediniz bitti" : "AI krediniz azalıyor";
            var body = isExhausted
                ? "Yapay zekâ şu an cevap vermiyor. Kredi yükleyince hemen yeniden çalışır."
                : $"Kalan krediniz {BillingText.Credits(status.RemainingCredits)}. Kredi bitince yapay zekâ cevap vermeyi durdurur.";

            try
            {
                await pushPublisher.PublishAsync(new PushNotificationMessage(
                    companyId, BillingPushTypes.AiCredit, title, body, BillingPushTypes.MenuUrl, "bl-ai-credit"), cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "AI kredisi bildirimi gönderilemedi. CompanyId={CompanyId}", companyId);
            }

            await SendMailsAsync(companyId, title, body, cancellationToken);
        }

        private async Task SendMailsAsync(Guid companyId, string title, string body, CancellationToken cancellationToken)
        {
            var mailSetting = (await mailSettingService.GetAllAsync()).FirstOrDefault(m => m.IsFirst && !m.IsBlocked);
            if (mailSetting is null)
                return;

            var recipients = await context.RoleUsers.AsNoTracking()
                .Where(r => r.Role.RoleDescription == RoleNames.CompanyAdmin && r.User.CompanyId == companyId && !r.User.IsBlocked)
                .Select(r => new { r.User.Email, r.User.Name })
                .Distinct()
                .OrderBy(r => r.Email)
                .Take(MaxMailRecipients)
                .ToListAsync(cancellationToken);

            var panelUrl = payTrOptions.Value.ReturnBaseUrl.TrimEnd('/');
            var action = panelUrl.Length == 0
                ? "<p>Krediyi paneldeki Aboneliğim ekranından yükleyebilirsiniz.</p>"
                : $"<p><a href=\"{panelUrl}{BillingPushTypes.MenuUrl}\">Aboneliğim ekranını açın</a></p>";
            foreach (var recipient in recipients.Where(r => !string.IsNullOrWhiteSpace(r.Email)))
            {
                var result = await mailSettingService.SendMailAsync(new SendMailRequest(
                    mailSetting.Id, recipient.Email, title, $"<p>Merhaba {WebUtility.HtmlEncode(recipient.Name)},</p><p>{body}</p>{action}"));
                if (!result.IsSent)
                    logger.LogWarning("AI kredisi e-postası gönderilemedi. CompanyId={CompanyId}, Neden={Message}", companyId, result.Message);
            }
        }
    }
}
