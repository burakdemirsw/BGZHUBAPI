#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Mailing;
using Application.DTOs.RoleUser;
using Application.Services;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Persistance.Context;

namespace Persistance.Concretes.Services.Mailing
{
    /// <inheritdoc />
    internal sealed class MailOutbox(IServiceScopeFactory scopeFactory, ILogger<MailOutbox> logger) : IMailOutbox
    {
        private const int MaxRecipients = 5;

        /// <inheritdoc />
        public async Task<int> EnqueueAsync(AccountMail mail, CancellationToken cancellationToken = default)
        {
            try
            {
                // Kendi scope'u: yazılamayan mail, çağıranın DbContext'inde izlenip sonraki kaydını bozmasın
                await using var scope = scopeFactory.CreateAsyncScope();
                return await EnqueueAsync(scope.ServiceProvider, mail, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Mail kuyruğa yazılamadı. Şablon={Template}, CompanyId={CompanyId}", mail.TemplateCode, mail.CompanyId);
                return 0;
            }
        }

        private static async Task<int> EnqueueAsync(IServiceProvider services, AccountMail mail, CancellationToken cancellationToken)
        {
            var context = services.GetRequiredService<AIMessageDbContext>();
            var template = await services.GetRequiredService<IMailTemplateService>().GetByCodeAsync(mail.TemplateCode, cancellationToken);
            if (!template.IsActive)
                return 0;

            var companyName = await context.Companies.Where(c => c.Id == mail.CompanyId).Select(c => c.Name).FirstOrDefaultAsync(cancellationToken);
            var recipients = await context.RoleUsers.AsNoTracking()
                .Where(r => r.Role.RoleDescription == RoleNames.CompanyAdmin && r.User.CompanyId == mail.CompanyId && !r.User.IsBlocked && r.User.Email != "")
                .Select(r => new { r.User.Id, r.User.Email, r.User.Name })
                .Distinct()
                .OrderBy(r => r.Email)
                .Take(MaxRecipients)
                .ToListAsync(cancellationToken);
            var written = mail.DedupKey is null
                ? []
                : await context.MailDeliveries
                    .Where(d => d.CompanyId == mail.CompanyId && d.TemplateCode == mail.TemplateCode && d.DedupKey != null)
                    .Select(d => d.DedupKey!)
                    .ToHashSetAsync(cancellationToken);

            var renderer = services.GetRequiredService<MailRenderer>();
            var now = DateTime.UtcNow;
            foreach (var recipient in recipients)
            {
                var dedupKey = mail.DedupKey is null ? null : $"{mail.DedupKey}:{recipient.Id:N}";
                if (dedupKey is not null && written.Contains(dedupKey))
                    continue;

                var values = new Dictionary<string, string>(mail.Variables)
                {
                    [MailVariables.UserName] = recipient.Name,
                    [MailVariables.CompanyName] = companyName ?? string.Empty
                };
                context.MailDeliveries.Add(new MailDelivery
                {
                    Id = Guid.NewGuid(),
                    TemplateCode = mail.TemplateCode,
                    Category = template.Category,
                    CompanyId = mail.CompanyId,
                    UserId = recipient.Id,
                    Email = recipient.Email.Trim(),
                    RecipientName = recipient.Name,
                    Subject = MailRenderer.RenderSubject(template.Content, values),
                    HtmlBody = renderer.RenderHtml(template.Content, template.Category, values, unsubscribeUrl: null),
                    Status = MailDeliveryStatuses.Pending,
                    NextAttemptDate = now,
                    DedupKey = dedupKey,
                    CreatedDate = now,
                    UpdatedDate = now
                });
            }

            return await context.SaveChangesAsync(cancellationToken);
        }
    }
}
