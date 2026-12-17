#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Mailing;
using Application.DTOs.MailSetting;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Persistance.Context;

namespace Persistance.Concretes.Services.Mailing
{
    /// <summary>Zamanı gelen toplu maillerin alıcılarını kuyruğa yazar ve kuyruktaki mailleri gönderir.</summary>
    internal sealed class MailQueueProcessor(
        AIMessageDbContext context,
        IMailAudienceService audienceService,
        IMailSettingService mailSettingService,
        MailRenderer renderer,
        IOptions<MailingOptions> options,
        ILogger<MailQueueProcessor> logger)
    {
        private const int MaxAttempts = 3;
        private const int MaxErrorLength = 500;

        /// <summary>Üst üste bu kadar mail gidemezse sorun alıcıda değil mail hesabındadır; kalanlar sonraki tura bırakılır.</summary>
        private const int MaxConsecutiveFailures = 5;
        private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(10);
        private static readonly TimeSpan StuckAfter = TimeSpan.FromMinutes(15);

        public async Task StartDueCampaignsAsync(CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            var dueIds = await context.MailCampaigns
                .Where(c => c.Status == MailCampaignStatuses.Scheduled && c.ScheduledDate <= now)
                .Select(c => c.Id)
                .ToListAsync(cancellationToken);
            foreach (var id in dueIds)
                await StartCampaignAsync(id, cancellationToken);
        }

        /// <summary>Gönderilen mail sayısı döner.</summary>
        public async Task<int> SendPendingAsync(int batchSize, int dailyLimit, CancellationToken cancellationToken)
        {
            await CloseStuckAsync(cancellationToken);

            var deliveries = await ReadBatchAsync(batchSize, dailyLimit, cancellationToken);
            if (deliveries.Count > 0 && !await context.MailSettings.AnyAsync(m => m.IsFirst && !m.IsBlocked, cancellationToken))
                throw AppErrors.MailDefaultAccountMissing;

            var sent = 0;
            var consecutiveFailures = 0;
            foreach (var delivery in deliveries)
            {
                var result = await ProcessAsync(delivery, cancellationToken);
                if (result == MailDeliveryStatuses.Sent)
                {
                    sent++;
                    consecutiveFailures = 0;
                }
                else if (result == MailDeliveryStatuses.Failed && ++consecutiveFailures >= MaxConsecutiveFailures)
                {
                    logger.LogWarning("Üst üste {Count} mail gönderilemedi; kalanlar sonraki tura bırakıldı.", consecutiveFailures);
                    break;
                }
            }

            await CompleteCampaignsAsync(cancellationToken);
            return sent;
        }

        private async Task StartCampaignAsync(Guid id, CancellationToken cancellationToken)
        {
            context.ChangeTracker.Clear();
            var campaign = await context.MailCampaigns.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
            if (campaign is null || campaign.Status != MailCampaignStatuses.Scheduled)
                return;

            var members = await audienceService.GetMembersAsync(
                new MailAudienceRequest(campaign.Category, MailCampaignService.AudienceOf(campaign)), cancellationToken);
            var now = DateTime.UtcNow;
            context.MailDeliveries.AddRange(members.Select(member => new MailDelivery
            {
                Id = Guid.NewGuid(),
                CampaignId = campaign.Id,
                Category = campaign.Category,
                CompanyId = member.CompanyId,
                UserId = member.UserId,
                Email = member.Email,
                RecipientName = member.Name,
                Subject = MailRenderer.RenderSubject(campaign, ValuesOf(member.Name, member.CompanyName)),
                Status = MailDeliveryStatuses.Pending,
                NextAttemptDate = now,
                DedupKey = $"CAMPAIGN:{campaign.Id:N}:{member.UserId:N}",
                CreatedDate = now,
                UpdatedDate = now
            }));
            campaign.Status = MailCampaignStatuses.Sending;
            campaign.StartedDate = now;
            campaign.UpdatedDate = now;

            try
            {
                // Alıcılar ve durum tek transaction'da yazılır: yarım liste oluşmaz
                await context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Bu arada gönderimden vazgeçildi
            }
            finally
            {
                context.ChangeTracker.Clear();
            }
        }

        /// <summary>
        /// Hesap mailleri önce ve sınırsız (aralarında uygulama bildirimleri sonda: ödeme ve kayıt maili onları beklemez); toplu
        /// mailler günlük sınırın kalanı kadar.
        /// </summary>
        private async Task<List<MailDelivery>> ReadBatchAsync(int batchSize, int dailyLimit, CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            var due = context.MailDeliveries.AsNoTracking()
                .Include(d => d.Campaign)
                .Include(d => d.Company)
                .Where(d => d.Status == MailDeliveryStatuses.Pending && d.NextAttemptDate <= now);
            var batch = await due.Where(d => d.CampaignId == null)
                .OrderBy(d => d.TemplateCode == MailTemplateCodes.AppNotification ? 1 : 0)
                .ThenBy(d => d.CreatedDate)
                .Take(batchSize)
                .ToListAsync(cancellationToken);

            var since = now.AddDays(-1);
            var sentInDay = await context.MailDeliveries.CountAsync(d => d.Status == MailDeliveryStatuses.Sent && d.SentDate > since, cancellationToken);
            var bulkCount = Math.Min(batchSize - batch.Count, dailyLimit - sentInDay - batch.Count);
            if (bulkCount > 0)
                batch.AddRange(await due
                    .Where(d => d.Campaign!.Status == MailCampaignStatuses.Sending)
                    .OrderBy(d => d.CreatedDate)
                    .Take(bulkCount)
                    .ToListAsync(cancellationToken));
            return batch;
        }

        /// <summary>Sonuç: gitti (SENT), gidemedi (FAILED; hakkı varsa yeniden denenir) ya da gönderilmedi (SKIPPED).</summary>
        private async Task<string> ProcessAsync(MailDelivery delivery, CancellationToken cancellationToken)
        {
            // Satırı yalnız bir gönderici alır: mail iki kez gitmez
            var claimed = await context.MailDeliveries
                .Where(d => d.Id == delivery.Id && d.Status == MailDeliveryStatuses.Pending)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(d => d.Status, MailDeliveryStatuses.Sending)
                    .SetProperty(d => d.AttemptCount, d => d.AttemptCount + 1)
                    .SetProperty(d => d.UpdatedDate, DateTime.UtcNow), cancellationToken);
            if (claimed == 0)
                return MailDeliveryStatuses.Skipped;

            if (await IsUnsubscribedAsync(delivery, cancellationToken))
            {
                await SetResultAsync(delivery.Id, MailDeliveryStatuses.Skipped, "Alıcı duyuru ve tanıtım listesinden çıkmış.");
                return MailDeliveryStatuses.Skipped;
            }

            var error = await TrySendAsync(delivery, cancellationToken);
            if (error is null)
            {
                await SetResultAsync(delivery.Id, MailDeliveryStatuses.Sent, null);
                return MailDeliveryStatuses.Sent;
            }

            var hasAttemptLeft = delivery.AttemptCount + 1 < MaxAttempts;
            await SetResultAsync(delivery.Id, hasAttemptLeft ? MailDeliveryStatuses.Pending : MailDeliveryStatuses.Failed, error);
            return MailDeliveryStatuses.Failed;
        }

        /// <summary>Gidemediyse nedeni, gittiyse null.</summary>
        private async Task<string?> TrySendAsync(MailDelivery delivery, CancellationToken cancellationToken)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(SendTimeout);
            try
            {
                var unsubscribeUrl = MailCategories.CanUnsubscribe(delivery.Category)
                    ? renderer.ToAbsoluteUrl(MailLinks.Unsubscribe(delivery.Id))
                    : null;
                var html = delivery.Campaign is { } campaign
                    ? renderer.RenderHtml(campaign, campaign.Category, ValuesOf(delivery.RecipientName, delivery.Company?.Name), unsubscribeUrl)
                    : delivery.HtmlBody ?? string.Empty;
                var result = await mailSettingService.SendFromDefaultAsync(
                    new OutgoingMail(delivery.Email, delivery.Subject, html, options.Value.SenderName, UnsubscribeUrl: unsubscribeUrl), timeout.Token);
                return result.IsSent ? null : result.Message;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return "Mail sunucusu zamanında cevap vermedi.";
            }
            catch (Exception ex) when (ex is SmtpException or FormatException or InvalidOperationException)
            {
                return ex.Message;
            }
        }

        private async Task<bool> IsUnsubscribedAsync(MailDelivery delivery, CancellationToken cancellationToken)
        {
            if (!MailCategories.CanUnsubscribe(delivery.Category))
                return false;
            var email = MailAddresses.Normalize(delivery.Email);
            return await context.MailUnsubscribes.AnyAsync(u => u.Email == email, cancellationToken);
        }

        // İptal edilemez: mail gittiyse sonucu mutlaka yazılır
        private async Task SetResultAsync(Guid id, string status, string? error)
        {
            var now = DateTime.UtcNow;
            var message = error?.Length > MaxErrorLength ? error[..MaxErrorLength] : error;
            DateTime? sentDate = status == MailDeliveryStatuses.Sent ? now : null;
            var isSent = sentDate is not null;
            await context.MailDeliveries.Where(d => d.Id == id).ExecuteUpdateAsync(s => s
                .SetProperty(d => d.Status, status)
                .SetProperty(d => d.ErrorMessage, message)
                .SetProperty(d => d.SentDate, sentDate)
                .SetProperty(d => d.HtmlBody, d => isSent ? null : d.HtmlBody)
                .SetProperty(d => d.NextAttemptDate, now + RetryDelay)
                .SetProperty(d => d.UpdatedDate, now), CancellationToken.None);
        }

        /// <summary>Gönderirken API kapanmışsa mailin gidip gitmediği bilinmez; iki kez gitmesin diye yeniden denenmez.</summary>
        private async Task CloseStuckAsync(CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            var stuckBefore = now - StuckAfter;
            await context.MailDeliveries
                .Where(d => d.Status == MailDeliveryStatuses.Sending && d.UpdatedDate < stuckBefore)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(d => d.Status, MailDeliveryStatuses.Failed)
                    .SetProperty(d => d.ErrorMessage, "Gönderim yarıda kesildi; mailin ulaşıp ulaşmadığı bilinmiyor.")
                    .SetProperty(d => d.UpdatedDate, now), cancellationToken);
        }

        private async Task CompleteCampaignsAsync(CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            await context.MailCampaigns
                .Where(c => c.Status == MailCampaignStatuses.Sending && !context.MailDeliveries.Any(d => d.CampaignId == c.Id
                    && (d.Status == MailDeliveryStatuses.Pending || d.Status == MailDeliveryStatuses.Sending)))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(c => c.Status, MailCampaignStatuses.Sent)
                    .SetProperty(c => c.CompletedDate, now)
                    .SetProperty(c => c.UpdatedDate, now), cancellationToken);
        }

        private static Dictionary<string, string> ValuesOf(string? userName, string? companyName) => new()
        {
            [MailVariables.UserName] = userName ?? string.Empty,
            [MailVariables.CompanyName] = companyName ?? string.Empty
        };
    }
}
