#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Persistance.Context;

namespace Persistance.Concretes.Services.Billing
{
    /// <inheritdoc />
    public sealed class AiCreditAdminService(
        AIMessageDbContext context,
        IAiCreditService creditService,
        IAiCreditSettingsService settingsService,
        ISubscriptionMailer mailer,
        IAiCreditLoadMailer creditLoadMailer,
        IOptions<BillingOptions> billingOptions) : IAiCreditAdminService
    {
        private const string LocalCurrency = "TRY";
        private const decimal MaxAmount = 10_000_000;

        /// <inheritdoc />
        public async Task AddAsync(AddAiCreditRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            var isPaid = request.AmountTry is > 0 and <= MaxAmount && request.Credits is null;
            var isManual = request.AmountTry is null && request.Credits is not null and not 0 and >= -MaxAmount and <= MaxAmount;
            if (!isPaid && !isManual)
                throw AppErrors.AiCreditEntryInvalid;
            if (!await context.Companies.AnyAsync(c => c.Id == request.CompanyId, cancellationToken))
                throw AppErrors.CompanyNotFound;

            var quote = isPaid ? await settingsService.QuoteAsync(request.AmountTry!.Value, cancellationToken) : null;
            var setting = await settingsService.GetAsync(cancellationToken);
            var creditUsd = quote?.CreditUsd ?? AiCreditCalculator.ToUsd(request.Credits!.Value, setting);

            SubscriptionPayment? payment = null;
            await context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                context.ChangeTracker.Clear();
                await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

                payment = quote is null ? null : BuildPayment(request, quote, userId);
                if (payment is not null)
                {
                    // hareket kaydıyla birlikte yazılır
                    context.SubscriptionPayments.Add(payment);
                    context.SubscriptionPaymentItems.Add(SubscriptionPaymentItems.ForCredit(payment, quote!, setting.ProductCode));
                }

                await creditService.AddAsync(new AiCreditEntry(
                    request.CompanyId,
                    quote is null ? AiCreditTransactionTypes.Manual : AiCreditTransactionTypes.Load,
                    creditUsd,
                    payment?.Id,
                    request.Note,
                    userId), cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            });

            if (payment is not null)
                await mailer.PaymentReceivedAsync(payment.Id, cancellationToken);
            await creditLoadMailer.LoadedAsync(request.CompanyId, creditUsd, cancellationToken);
        }

        private SubscriptionPayment BuildPayment(AddAiCreditRequest request, AiCreditQuote quote, Guid userId)
        {
            var now = DateTime.Now;
            var vatRate = billingOptions.Value.VatRate;
            var net = Math.Round(quote.AmountTry, 2, MidpointRounding.AwayFromZero);
            return new SubscriptionPayment
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                Description = BillingText.CreditDescription(quote.Credits),
                AiCreditUsd = quote.CreditUsd,
                AiCreditMarginPercent = quote.MarginPercent,
                AiCreditUsdRate = quote.UsdRate,
                ListPrice = net,
                ListCurrency = LocalCurrency,
                ExchangeRate = 1,
                VatRate = vatRate,
                NetAmount = net,
                Amount = net + Math.Round(net * vatRate / 100, 2, MidpointRounding.AwayFromZero),
                Currency = LocalCurrency,
                PaymentMethod = BillingText.ManualPaymentMethod(request.PaymentMethod),
                PaymentDate = now,
                Status = SubscriptionPaymentStatuses.Paid,
                IsSuccess = true,
                UserId = userId,
                CreatedDate = now,
                UpdatedDate = now
            };
        }
    }
}
