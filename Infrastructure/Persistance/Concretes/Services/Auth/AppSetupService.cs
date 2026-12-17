#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.Mailing;
using Application.Services;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Persistance.Context;

namespace Persistance.Concretes.Services
{
    /// <inheritdoc />
    public sealed class AppSetupService(AIMessageDbContext context, IAppService appService, IMailOutbox outbox) : IAppSetupService
    {
        /// <inheritdoc />
        public async Task ReportCompletedAsync(Guid userId, string? appCode, CancellationToken cancellationToken = default)
        {
            var code = (appCode ?? string.Empty).Trim().ToUpperInvariant();
            if (AppCodes.NameOf(code) is null)
                throw AppErrors.InvalidApplication;
            await appService.EnsureUserCanAccessAsync(userId, code);

            var companyId = await context.Users.Where(u => u.Id == userId).Select(u => u.CompanyId).FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.CompanyNotFound;
            await NotifyCompletedAsync(companyId, code, cancellationToken);
        }

        /// <inheritdoc />
        public async Task NotifyCompletedAsync(Guid companyId, string appCode, CancellationToken cancellationToken = default)
        {
            if (AppCodes.NameOf(appCode) is not { } appName)
                return;
            await outbox.EnqueueAsync(new AccountMail(
                companyId,
                MailTemplateCodes.SetupCompleted,
                new Dictionary<string, string> { [MailVariables.AppName] = appName },
                $"SETUP:{appCode}"), cancellationToken);
        }
    }
}
