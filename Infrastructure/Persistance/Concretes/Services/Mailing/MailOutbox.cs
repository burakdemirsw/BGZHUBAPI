#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Mailing;
using Application.DTOs.RoleUser;
using Application.Services;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Persistance.Context;

namespace Persistance.Concretes.Services.Mailing
{
    /// <inheritdoc />
    internal sealed partial class MailOutbox(
        IServiceScopeFactory scopeFactory, IOptions<MailingOptions> options, ILogger<MailOutbox> logger) : IMailOutbox
    {
        private const int MaxRecipients = 5;
        private const int MaxGreetingNameLength = 40;

        private sealed record Recipient(Guid Id, string Email, string Name);

        [GeneratedRegex(@"[^\p{L}\p{M}\s'’-]")]
        private static partial Regex NotNamePattern();

        /// <inheritdoc />
        public Task<int> EnqueueAsync(AccountMail mail, CancellationToken cancellationToken = default) =>
            GuardAsync(mail.TemplateCode, async services =>
            {
                var admins = await services.GetRequiredService<AIMessageDbContext>().RoleUsers.AsNoTracking()
                    .Where(r => r.Role.RoleDescription == RoleNames.CompanyAdmin && r.User.CompanyId == mail.CompanyId && !r.User.IsBlocked && r.User.Email != "")
                    .Select(r => new { r.User.Id, r.User.Email, r.User.Name })
                    .Distinct()
                    .OrderBy(r => r.Email)
                    .Take(MaxRecipients)
                    .ToListAsync(cancellationToken);
                return await WriteAsync(
                    services, mail.CompanyId, admins.ConvertAll(a => new Recipient(a.Id, a.Email, a.Name)),
                    mail.TemplateCode, mail.Variables, mail.DedupKey, cancellationToken);
            });

        /// <inheritdoc />
        public Task<int> EnqueueAsync(UserMail mail, CancellationToken cancellationToken = default) =>
            GuardAsync(mail.TemplateCode, async services =>
            {
                var user = await services.GetRequiredService<AIMessageDbContext>().Users.AsNoTracking()
                    .Where(u => u.Id == mail.UserId && !u.IsBlocked && u.Email != "")
                    .Select(u => new { u.Id, u.Email, u.Name, u.CompanyId })
                    .FirstOrDefaultAsync(cancellationToken);
                if (user is null)
                    return 0;
                return await WriteAsync(
                    services, user.CompanyId, [new Recipient(user.Id, user.Email, user.Name)],
                    mail.TemplateCode, mail.Variables, mail.DedupKey, cancellationToken);
            });

        /// <inheritdoc />
        public Task<int> EnqueueAsync(CompanyUsersMail mail, CancellationToken cancellationToken = default) =>
            GuardAsync(mail.TemplateCode, async services =>
            {
                var context = services.GetRequiredService<AIMessageDbContext>();
                var repeatKey = mail.Repeat is { Minutes: > 0 } repeat ? RepeatKeyOf(mail.TemplateCode, repeat.Key) : null;
                var userIds = mail.UserIds.ToHashSet();
                if (repeatKey is not null)
                    userIds.ExceptWith(await RecentRecipientsAsync(context, mail.CompanyId, repeatKey, mail.Repeat!.Minutes, cancellationToken));
                if (userIds.Count == 0 || await IsDailyLimitReachedAsync(context, mail, cancellationToken))
                    return 0;

                var users = await context.Users.AsNoTracking()
                    .Where(u => userIds.Contains(u.Id) && u.CompanyId == mail.CompanyId && !u.IsBlocked && u.Email != "")
                    .Select(u => new { u.Id, u.Email, u.Name })
                    .ToListAsync(cancellationToken);
                // Anahtara dakika eklenir: süre dolunca aynı haber yeniden yazılabilsin, aynı anda gelen iki haber tek mail olsun
                var newsKey = repeatKey is null ? null : $"{repeatKey}:{DateTime.UtcNow.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture)}";
                return await WriteAsync(
                    services, mail.CompanyId, users.ConvertAll(u => new Recipient(u.Id, u.Email, u.Name)),
                    mail.TemplateCode, mail.Variables, newsKey, cancellationToken, mail.ButtonUrl);
            });

        private static async Task<List<Guid>> RecentRecipientsAsync(
            AIMessageDbContext context, Guid companyId, string repeatKey, int minutes, CancellationToken cancellationToken)
        {
            var since = DateTime.UtcNow.AddMinutes(-minutes);
            var prefix = repeatKey + ":";
            return await context.MailDeliveries
                .Where(d => d.CompanyId == companyId && d.CreatedDate > since && d.UserId != null && d.DedupKey!.StartsWith(prefix))
                .Select(d => d.UserId!.Value)
                .Distinct()
                .ToListAsync(cancellationToken);
        }

        private async Task<bool> IsDailyLimitReachedAsync(AIMessageDbContext context, CompanyUsersMail mail, CancellationToken cancellationToken)
        {
            var since = DateTime.UtcNow.AddDays(-1);
            var written = await context.MailDeliveries.CountAsync(
                d => d.CompanyId == mail.CompanyId && d.TemplateCode == mail.TemplateCode && d.CreatedDate > since, cancellationToken);
            if (written < options.Value.NotificationDailyLimit)
                return false;

            logger.LogInformation("Şirketin günlük bildirim maili sınırı dolu, mail yazılmadı. CompanyId={CompanyId}", mail.CompanyId);
            return true;
        }

        /// <summary>DedupKey kolonu kısadır (150); konu ne kadar uzun olursa olsun anahtar sabit uzunluktadır.</summary>
        private static string RepeatKeyOf(string templateCode, string key) =>
            $"{templateCode}:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..32]}";

        private async Task<int> GuardAsync(string templateCode, Func<IServiceProvider, Task<int>> write)
        {
            try
            {
                // Kendi scope'u: yazılamayan mail, çağıranın DbContext'inde izlenip sonraki kaydını bozmasın
                await using var scope = scopeFactory.CreateAsyncScope();
                return await write(scope.ServiceProvider);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Mail kuyruğa yazılamadı. Şablon={Template}", templateCode);
                return 0;
            }
        }

        private static async Task<int> WriteAsync(
            IServiceProvider services, Guid? companyId, IReadOnlyList<Recipient> recipients,
            string templateCode, IReadOnlyDictionary<string, string> variables, string? newsKey, CancellationToken cancellationToken,
            string? buttonUrl = null)
        {
            var context = services.GetRequiredService<AIMessageDbContext>();
            var template = await services.GetRequiredService<IMailTemplateService>().GetByCodeAsync(templateCode, cancellationToken);
            if (!template.IsActive)
                return 0;

            var content = buttonUrl is null ? template.Content : template.Content with { ButtonUrl = buttonUrl };
            var companyName = await context.Companies.Where(c => c.Id == companyId).Select(c => c.Name).FirstOrDefaultAsync(cancellationToken);
            // Anahtar haberindir, şablonun değil: denemesi "hoş geldiniz" mailinde yazılan üyeye "deneme başladı" gitmez
            var keyPrefix = newsKey + ":";
            var written = newsKey is null
                ? []
                : await context.MailDeliveries
                    .Where(d => d.CompanyId == companyId && d.DedupKey!.StartsWith(keyPrefix))
                    .Select(d => d.DedupKey!)
                    .ToHashSetAsync(cancellationToken);

            var renderer = services.GetRequiredService<MailRenderer>();
            var now = DateTime.UtcNow;
            foreach (var recipient in recipients)
            {
                var dedupKey = newsKey is null ? null : $"{keyPrefix}{recipient.Id:N}";
                if (dedupKey is not null && written.Contains(dedupKey))
                    continue;

                var values = new Dictionary<string, string>(variables)
                {
                    [MailVariables.UserName] = GreetingName(recipient.Name),
                    [MailVariables.CompanyName] = companyName ?? string.Empty
                };
                context.MailDeliveries.Add(new MailDelivery
                {
                    Id = Guid.NewGuid(),
                    TemplateCode = templateCode,
                    Category = template.Category,
                    CompanyId = companyId,
                    UserId = recipient.Id,
                    Email = recipient.Email.Trim(),
                    RecipientName = recipient.Name,
                    Subject = MailRenderer.RenderSubject(content, values),
                    HtmlBody = renderer.RenderHtml(content, template.Category, values, unsubscribeUrl: null),
                    Status = MailDeliveryStatuses.Pending,
                    NextAttemptDate = now,
                    DedupKey = dedupKey,
                    CreatedDate = now,
                    UpdatedDate = now
                });
            }

            return await context.SaveChangesAsync(cancellationToken);
        }

        /// <summary>
        /// Adı kayıt olan yazar ve adres doğrulanmış olmayabilir: ada yazılan bağlantı başkasının adresine mail olarak gitmesin.
        /// </summary>
        private static string GreetingName(string? name)
        {
            var text = NotNamePattern().Replace(name ?? string.Empty, string.Empty).Trim();
            return text.Length > MaxGreetingNameLength ? text[..MaxGreetingNameLength].Trim() : text;
        }
    }
}
