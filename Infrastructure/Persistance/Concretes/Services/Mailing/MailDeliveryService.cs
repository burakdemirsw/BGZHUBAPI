#nullable enable

using System;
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
    internal sealed class MailDeliveryService(AIMessageDbContext context) : IMailDeliveryService
    {
        private const int MaxPageSize = 100;

        /// <inheritdoc />
        public async Task<PagedResult<MailDeliveryResponse>> GetPagedAsync(MailDeliveryListRequest request, CancellationToken cancellationToken = default)
        {
            var query = context.MailDeliveries.AsNoTracking();
            if (request.CampaignId is { } campaignId)
                query = query.Where(d => d.CampaignId == campaignId);
            if (!string.IsNullOrWhiteSpace(request.Status))
                query = query.Where(d => d.Status == request.Status);
            if (!string.IsNullOrWhiteSpace(request.Category))
                query = query.Where(d => d.Category == request.Category);
            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var term = request.SearchTerm.Trim();
                query = query.Where(d => d.Email.Contains(term) || d.Subject.Contains(term) || d.Company!.Name.Contains(term));
            }

            var page = Math.Max(1, request.PageNumber);
            var size = Math.Clamp(request.PageSize, 1, MaxPageSize);
            var total = await query.CountAsync(cancellationToken);
            var rows = await query
                .OrderByDescending(d => d.CreatedDate).ThenBy(d => d.Email)
                .Skip((page - 1) * size).Take(size)
                .Select(d => new
                {
                    d.Id, d.CompanyId, CompanyName = d.Company!.Name, d.Email, d.RecipientName, d.Subject, d.Category,
                    CampaignName = d.Campaign!.Name, d.TemplateCode, d.Status, d.ErrorMessage, d.CreatedDate, d.SentDate
                })
                .ToListAsync(cancellationToken);
            return PagedResult<MailDeliveryResponse>.Create(
                rows.Select(d => new MailDeliveryResponse(
                    d.Id, d.CompanyId, d.CompanyName, d.Email, d.RecipientName, d.Subject, d.Category,
                    d.CampaignName ?? MailTemplateCatalog.Find(d.TemplateCode)?.Name ?? string.Empty,
                    d.Status, d.ErrorMessage, d.CreatedDate, d.SentDate)).ToList(),
                page, size, total);
        }

        /// <inheritdoc />
        public async Task<MailUnsubscribeResponse> GetUnsubscribeStateAsync(Guid token, CancellationToken cancellationToken = default)
        {
            var email = await EmailOfAsync(token, cancellationToken);
            var key = MailAddresses.Normalize(email);
            return new MailUnsubscribeResponse(MailAddresses.Mask(email), await context.MailUnsubscribes.AnyAsync(u => u.Email == key, cancellationToken));
        }

        /// <inheritdoc />
        public async Task<MailUnsubscribeResponse> SetUnsubscribedAsync(Guid token, bool isUnsubscribed, CancellationToken cancellationToken = default)
        {
            var email = await EmailOfAsync(token, cancellationToken);
            var key = MailAddresses.Normalize(email);
            if (!isUnsubscribed)
            {
                await context.MailUnsubscribes.Where(u => u.Email == key).ExecuteDeleteAsync(cancellationToken);
            }
            else if (!await context.MailUnsubscribes.AnyAsync(u => u.Email == key, cancellationToken))
            {
                context.MailUnsubscribes.Add(new MailUnsubscribe { Email = key, CreatedDate = DateTime.UtcNow });
                await context.SaveChangesAsync(cancellationToken);
            }

            return new MailUnsubscribeResponse(MailAddresses.Mask(email), isUnsubscribed);
        }

        private async Task<string> EmailOfAsync(Guid token, CancellationToken cancellationToken) =>
            await context.MailDeliveries.Where(d => d.Id == token).Select(d => d.Email).FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.MailUnsubscribeLinkInvalid;
    }
}
