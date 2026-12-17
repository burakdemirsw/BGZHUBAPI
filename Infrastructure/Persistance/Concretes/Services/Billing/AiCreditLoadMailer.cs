#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Mailing;
using Application.Services;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Billing
{
    /// <inheritdoc />
    internal sealed class AiCreditLoadMailer(
        IAiCreditService creditService,
        IAiCreditSettingsService settingsService,
        IMailOutbox outbox,
        ILogger<AiCreditLoadMailer> logger) : IAiCreditLoadMailer
    {
        /// <inheritdoc />
        public async Task LoadedAsync(Guid companyId, decimal creditUsd, CancellationToken cancellationToken = default)
        {
            if (creditUsd <= 0)
                return;

            try
            {
                var loaded = AiCreditCalculator.ToCredits(creditUsd, await settingsService.GetAsync(cancellationToken));
                var status = await creditService.GetStatusAsync(companyId, cancellationToken);
                await outbox.EnqueueAsync(new AccountMail(companyId, MailTemplateCodes.AiCreditLoaded, new Dictionary<string, string>
                {
                    [MailVariables.LoadedCredits] = BillingText.Credits(loaded),
                    // Kredisi sınırsız şirkette toplam satırı yazılmaz
                    [MailVariables.RemainingCredits] = status is { IsUnlimited: false } ? BillingText.Credits(status.RemainingCredits) : string.Empty
                }), cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Kredi yüklendi maili hazırlanamadı. CompanyId={CompanyId}", companyId);
            }
        }
    }
}
