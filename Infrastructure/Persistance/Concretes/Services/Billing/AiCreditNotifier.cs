#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.PushNotification;
using Application.Services;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Billing
{
    /// <summary>Abonelik ve Kredi'nin telefon bildirimi tipleri.</summary>
    public static class BillingPushTypes
    {
        public const string AppCode = "BILLING";
        public const string MenuUrl = "/subscription";
        /// <summary>Bildirime basınca açılan bölüm (AI Kredisi).</summary>
        public const string CreditUrl = MenuUrl + "?section=credit";
        public const string AiCredit = "BL_AI_CREDIT";
    }

    /// <summary>Kredi bildirimini Abonelik ve Kredi menüsüne yetkili kullanıcılar alır.</summary>
    public sealed class BillingPushNotificationTypeProvider : IPushNotificationTypeProvider
    {
        public string AppCode => BillingPushTypes.AppCode;

        public string AppName => "Abonelik";

        public int SortOrder => 90;

        public IReadOnlyList<PushNotificationTypeDefinition> Types { get; } =
        [
            new(BillingPushTypes.AiCredit,
                "AI krediniz azaldı / bitti",
                "AI krediniz azaldığında ve bittiğinde birer kez gelir. Kredi bitince yapay zekâ cevap vermez; Abonelik ve Kredi ekranından kredi yükleyince yeniden çalışır.",
                BillingPushTypes.MenuUrl,
                IsDefaultEnabled: true,
                SortOrder: 1)
        ];
    }

    /// <inheritdoc />
    public sealed class AiCreditNotifier(
        ISubscriptionMailer subscriptionMailer,
        IPushNotificationPublisher pushPublisher,
        ILogger<AiCreditNotifier> logger) : IAiCreditNotifier
    {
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
                    companyId, BillingPushTypes.AiCredit, title, body, BillingPushTypes.CreditUrl, "bl-ai-credit"), cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "AI kredisi bildirimi gönderilemedi. CompanyId={CompanyId}", companyId);
            }

            await subscriptionMailer.AiCreditAlertAsync(companyId, alertLevel, status, cancellationToken);
        }
    }
}
