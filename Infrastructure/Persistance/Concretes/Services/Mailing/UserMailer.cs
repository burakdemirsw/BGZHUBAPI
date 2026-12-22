#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.Mailing;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Persistance.Concretes.Services.Billing;
using Persistance.Context;

namespace Persistance.Concretes.Services.Mailing
{
    /// <inheritdoc />
    internal sealed class UserMailer(AIMessageDbContext context, IMailOutbox outbox, ILogger<UserMailer> logger) : IUserMailer
    {
        /// <inheritdoc />
        public Task WelcomeAsync(Guid userId, CancellationToken cancellationToken = default) => GuardAsync(async () =>
        {
            var now = DateTime.Now;
            var companyId = await context.Users.Where(u => u.Id == userId).Select(u => u.CompanyId).FirstOrDefaultAsync(cancellationToken);
            var trial = await context.Subscriptions.AsNoTracking()
                .Where(s => s.CompanyId == companyId && s.IsActive && !s.IsCancelled && s.EndDate > now
                    && s.BillingPeriod == SubscriptionBillingPeriods.Trial)
                .Select(s => new { s.Id, s.EndDate })
                .FirstOrDefaultAsync(cancellationToken);

            var variables = await AccountVariablesAsync(userId, cancellationToken);
            variables[MailVariables.TrialEndDate] = trial?.EndDate.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) ?? string.Empty;
            await outbox.EnqueueAsync(new UserMail(
                userId, MailTemplateCodes.Welcome, variables, trial is null ? null : SubscriptionMailer.TrialDedupKey(trial.Id)), cancellationToken);
        });

        /// <inheritdoc />
        public Task AddedToCompanyAsync(Guid userId, CancellationToken cancellationToken = default) => GuardAsync(async () =>
            await outbox.EnqueueAsync(
                new UserMail(userId, MailTemplateCodes.UserAdded, await AccountVariablesAsync(userId, cancellationToken)), cancellationToken));

        /// <inheritdoc />
        public Task PasswordChangedAsync(Guid userId, CancellationToken cancellationToken = default) => GuardAsync(async () =>
        {
            var variables = await AccountVariablesAsync(userId, cancellationToken);
            variables[MailVariables.ChangeDate] = DateTime.Now.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
            await outbox.EnqueueAsync(new UserMail(userId, MailTemplateCodes.PasswordChanged, variables), cancellationToken);
        });

        /// <inheritdoc />
        public Task LoginAttemptsExceededAsync(Guid userId, TimeSpan wait, CancellationToken cancellationToken = default) => GuardAsync(async () =>
        {
            var variables = await AccountVariablesAsync(userId, cancellationToken);
            variables[MailVariables.AttemptDate] = DateTime.Now.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
            // Beklemeler dakika katıdır (LoginAttemptGuard)
            variables[MailVariables.WaitTime] = $"{Math.Max(1, (int)Math.Ceiling(wait.TotalMinutes))} dakika";
            await outbox.EnqueueAsync(new UserMail(userId, MailTemplateCodes.LoginAttemptsExceeded, variables), cancellationToken);
        });

        private async Task<Dictionary<string, string>> AccountVariablesAsync(Guid userId, CancellationToken cancellationToken) => new()
        {
            [MailVariables.Email] = await context.Users.Where(u => u.Id == userId).Select(u => u.Email).FirstOrDefaultAsync(cancellationToken) ?? string.Empty
        };

        private async Task GuardAsync(Func<Task> action)
        {
            try
            {
                await action();
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Hesap maili hazırlanamadı.");
            }
        }
    }
}
