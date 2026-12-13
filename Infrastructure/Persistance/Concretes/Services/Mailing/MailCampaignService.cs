#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Mailing;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Persistance.Context;

namespace Persistance.Concretes.Services.Mailing
{
    /// <inheritdoc />
    internal sealed class MailCampaignService(AIMessageDbContext context, IMailAudienceService audienceService) : IMailCampaignService
    {
        private const int MaxPageSize = 100;
        private static readonly TimeSpan MaxScheduleAhead = TimeSpan.FromDays(365);

        /// <inheritdoc />
        public async Task<PagedResult<MailCampaignResponse>> GetPagedAsync(MailCampaignListRequest request, CancellationToken cancellationToken = default)
        {
            var query = context.MailCampaigns.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(request.Status))
                query = query.Where(c => c.Status == request.Status);
            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var term = request.SearchTerm.Trim();
                query = query.Where(c => c.Name.Contains(term) || c.Subject.Contains(term));
            }

            var page = Math.Max(1, request.PageNumber);
            var size = Math.Clamp(request.PageSize, 1, MaxPageSize);
            var total = await query.CountAsync(cancellationToken);
            var campaigns = await query.OrderByDescending(c => c.CreatedDate).Skip((page - 1) * size).Take(size).ToListAsync(cancellationToken);

            var ids = campaigns.Select(c => c.Id).ToList();
            var counts = await context.MailDeliveries.AsNoTracking()
                .Where(d => d.CampaignId != null && ids.Contains(d.CampaignId.Value))
                .GroupBy(d => new { d.CampaignId, d.Status })
                .Select(g => new StatusCount(g.Key.CampaignId!.Value, g.Key.Status, g.Count()))
                .ToListAsync(cancellationToken);
            return PagedResult<MailCampaignResponse>.Create(
                campaigns.Select(c => ToResponse(c, counts.Where(x => x.CampaignId == c.Id).ToList())).ToList(), page, size, total);
        }

        /// <inheritdoc />
        public async Task<Guid> SaveAsync(Guid userId, SaveMailCampaignRequest request, CancellationToken cancellationToken = default)
        {
            var name = MailContentRules.NormalizeName(request.Name);
            var content = MailContentRules.Normalize(request.Content, MailTemplateCatalog.CommonVariables);
            if (!MailCategories.IsValid(request.Category))
                throw AppErrors.MailCategoryInvalid;
            // Alıcı seçimi geçersizse burada hata verir
            await audienceService.GetSummaryAsync(new MailAudienceRequest(request.Category, request.Audience), cancellationToken);

            var now = DateTime.UtcNow;
            MailCampaign campaign;
            if (request.Id is { } id)
            {
                campaign = await FindAsync(id, cancellationToken);
                if (campaign.Status != MailCampaignStatuses.Draft)
                    throw AppErrors.MailCampaignNotDraft;
            }
            else
            {
                campaign = new MailCampaign { Id = Guid.NewGuid(), Status = MailCampaignStatuses.Draft, CreatedUserId = userId, CreatedDate = now };
                context.MailCampaigns.Add(campaign);
            }

            campaign.Name = name;
            campaign.Category = request.Category;
            campaign.Subject = content.Subject;
            campaign.Heading = content.Heading;
            campaign.Body = content.Body;
            campaign.ImageUrl = content.ImageUrl;
            campaign.ButtonText = content.ButtonText;
            campaign.ButtonUrl = content.ButtonUrl;
            campaign.AudienceCode = request.Audience.Code;
            campaign.IsAllUsers = request.Audience.IsAllUsers;
            campaign.PlanId = request.Audience.Code == MailAudiences.Plan ? request.Audience.PlanId : null;
            campaign.CompanyIds = request.Audience.Code == MailAudiences.Selected ? string.Join(',', request.Audience.CompanyIds!.Distinct()) : null;
            campaign.UpdatedDate = now;
            await SaveChangesAsync(cancellationToken);
            return campaign.Id;
        }

        /// <inheritdoc />
        public async Task SendAsync(SendMailCampaignRequest request, CancellationToken cancellationToken = default)
        {
            var campaign = await FindAsync(request.Id, cancellationToken);
            if (campaign.Status != MailCampaignStatuses.Draft)
                throw AppErrors.MailCampaignNotDraft;

            var now = DateTime.UtcNow;
            var date = request.ScheduledDate?.ToUniversalTime();
            if (date <= now || date > now + MaxScheduleAhead)
                throw AppErrors.MailScheduleInvalid;
            var audience = await audienceService.GetSummaryAsync(new MailAudienceRequest(campaign.Category, AudienceOf(campaign)), cancellationToken);
            if (audience.RecipientCount == 0)
                throw AppErrors.MailAudienceEmpty;

            campaign.Status = MailCampaignStatuses.Scheduled;
            campaign.ScheduledDate = date ?? now;
            campaign.UpdatedDate = now;
            await SaveChangesAsync(cancellationToken);
        }

        /// <inheritdoc />
        public async Task CancelAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var campaign = await FindAsync(id, cancellationToken);
            var now = DateTime.UtcNow;
            switch (campaign.Status)
            {
                case MailCampaignStatuses.Scheduled:
                    campaign.Status = MailCampaignStatuses.Draft;
                    campaign.ScheduledDate = null;
                    break;
                case MailCampaignStatuses.Sending:
                    campaign.Status = MailCampaignStatuses.Cancelled;
                    campaign.CompletedDate = now;
                    break;
                default:
                    throw AppErrors.MailCampaignNotCancellable;
            }

            campaign.UpdatedDate = now;
            await SaveChangesAsync(cancellationToken);
            await context.MailDeliveries
                .Where(d => d.CampaignId == id && d.Status == MailDeliveryStatuses.Pending)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(d => d.Status, MailDeliveryStatuses.Skipped)
                    .SetProperty(d => d.ErrorMessage, "Gönderim durduruldu.")
                    .SetProperty(d => d.UpdatedDate, now), cancellationToken);
        }

        /// <inheritdoc />
        public async Task RetryFailedAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var campaign = await FindAsync(id, cancellationToken);
            if (campaign.Status != MailCampaignStatuses.Sent)
                throw AppErrors.MailCampaignNotRetryable;

            // Önce alıcılar: durum önce değişirse gönderim servisi bekleyen alıcı görmeyip gönderimi tamamlanmış sayabilir
            var now = DateTime.UtcNow;
            await context.MailDeliveries
                .Where(d => d.CampaignId == id && d.Status == MailDeliveryStatuses.Failed)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(d => d.Status, MailDeliveryStatuses.Pending)
                    .SetProperty(d => d.AttemptCount, 0)
                    .SetProperty(d => d.NextAttemptDate, now)
                    .SetProperty(d => d.ErrorMessage, (string?)null)
                    .SetProperty(d => d.UpdatedDate, now), cancellationToken);
            campaign.Status = MailCampaignStatuses.Sending;
            campaign.CompletedDate = null;
            campaign.UpdatedDate = now;
            await SaveChangesAsync(cancellationToken);
        }

        /// <inheritdoc />
        public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var campaign = await FindAsync(id, cancellationToken);
            if (campaign.Status != MailCampaignStatuses.Draft)
                throw AppErrors.MailCampaignNotDraft;

            context.MailCampaigns.Remove(campaign);
            await SaveChangesAsync(cancellationToken);
        }

        internal static MailAudienceDto AudienceOf(MailCampaign campaign) => new(
            campaign.AudienceCode,
            campaign.IsAllUsers,
            campaign.PlanId,
            campaign.CompanyIds?.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Guid.Parse).ToList());

        private async Task<MailCampaign> FindAsync(Guid id, CancellationToken cancellationToken) =>
            await context.MailCampaigns.FirstOrDefaultAsync(c => c.Id == id, cancellationToken) ?? throw AppErrors.MailCampaignNotFound;

        // Durum, gönderim servisiyle aynı anda değişmiş olabilir (Status eşzamanlılık kolonudur)
        private async Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            try
            {
                await context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw AppErrors.MailCampaignChanged;
            }
        }

        private sealed record StatusCount(Guid CampaignId, string Status, int Count);

        private static MailCampaignResponse ToResponse(MailCampaign campaign, List<StatusCount> counts)
        {
            int CountOf(string status) => counts.Where(c => c.Status == status).Sum(c => c.Count);
            return new MailCampaignResponse(
                campaign.Id, campaign.Name, campaign.Category, MailTemplateService.ToContent(campaign), AudienceOf(campaign), campaign.Status,
                campaign.ScheduledDate, campaign.StartedDate, campaign.CompletedDate,
                counts.Sum(c => c.Count), CountOf(MailDeliveryStatuses.Sent), CountOf(MailDeliveryStatuses.Failed), CountOf(MailDeliveryStatuses.Skipped),
                campaign.CreatedDate);
        }
    }
}
