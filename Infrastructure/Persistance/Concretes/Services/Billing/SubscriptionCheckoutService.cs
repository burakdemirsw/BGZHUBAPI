#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.RoleUser;
using Application.DTOs.SubscriptionPayment;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Persistance.Context;

namespace Persistance.Concretes.Services.Billing
{
    /// <summary>
    /// Kartla ödeme. Tutarı her zaman sunucu hesaplar; abonelik müşterinin dönüş sayfasında değil, yalnız PayTR'nin imzalı
    /// bildirimi gelince başlar.
    /// </summary>
    public sealed class SubscriptionCheckoutService(
        AIMessageDbContext context,
        ISubscriptionLifecycleService lifecycle,
        IExchangeRateService exchangeRates,
        IAiCreditService creditService,
        IAiCreditSettingsService creditSettings,
        ISubscriptionMailer mailer,
        IRoleUserService roleUserService,
        IPayTrClient payTrClient,
        IPayTrSettingsService payTrSettings,
        IClientAppUrlResolver clientAppUrlResolver,
        IOptions<BillingOptions> billingOptions,
        ILogger<SubscriptionCheckoutService> logger) : ISubscriptionCheckoutService
    {
        private const string LocalCurrency = "TRY";
        private const string PaymentMethod = "Kredi Kartı (PayTR)";
        private const int MinPhoneDigits = 10;
        private const int MinAddressLength = 10;
        private const int MaxErrorLength = 500;
        private const int MyPaymentsLimit = 50;

        private sealed record CheckoutItem(
            string Description, decimal Price, string Currency, Guid? PlanId, string? BillingPeriod, AiCreditQuote? Credit);

        /// <inheritdoc />
        public async Task<CheckoutQuoteResponse> GetQuoteAsync(CheckoutItemRequest request, CancellationToken cancellationToken = default) =>
            await BuildQuoteAsync(await ResolveItemAsync(request, cancellationToken), cancellationToken);

        /// <inheritdoc />
        public async Task<StartCheckoutResponse> StartAsync(Guid userId, StartCheckoutRequest request, string userIp, CancellationToken cancellationToken = default)
        {
            var isSystemAdmin = await roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);
            var payTr = await payTrSettings.GetAsync(cancellationToken);
            if (!payTr.IsOpenFor(isSystemAdmin))
                throw AppErrors.CardPaymentNotConfigured;

            var phone = (request.Phone ?? string.Empty).Trim();
            var address = (request.Address ?? string.Empty).Trim();
            if (phone.Count(char.IsDigit) < MinPhoneDigits || address.Length < MinAddressLength)
                throw AppErrors.BillingContactRequired;

            var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
                ?? throw AppErrors.UserNotFound;
            if (user.CompanyId is not { } companyId || companyId == Guid.Empty)
                throw AppErrors.CompanyNotFound;
            if (!isSystemAdmin && !await roleUserService.IsInRoleAsync(userId, RoleNames.CompanyAdmin, cancellationToken))
                throw AppErrors.SubscriptionPurchaseDenied;

            var item = await ResolveItemAsync(new CheckoutItemRequest(request.PlanId, request.BillingPeriod, request.CreditAmount), cancellationToken);
            var now = DateTime.Now;
            if (item.Credit is not null && !await context.Subscriptions.AnyAsync(
                    s => s.CompanyId == companyId && s.IsActive && !s.IsCancelled && s.EndDate > now, cancellationToken))
                throw AppErrors.NoActiveSubscription;

            var quote = await BuildQuoteAsync(item, cancellationToken);
            await FillCompanyContactAsync(companyId, phone, address, cancellationToken);

            var payment = new SubscriptionPayment
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                UserId = userId,
                PlanId = item.PlanId,
                BillingPeriod = item.BillingPeriod,
                AiCreditUsd = item.Credit?.CreditUsd,
                AiCreditMarginPercent = item.Credit?.MarginPercent,
                AiCreditUsdRate = item.Credit?.UsdRate,
                Description = item.Description,
                ListPrice = quote.ListPrice,
                ListCurrency = quote.ListCurrency,
                ExchangeRate = quote.ExchangeRate,
                VatRate = quote.VatRate,
                NetAmount = quote.NetAmount,
                Amount = quote.TotalAmount,
                Currency = LocalCurrency,
                PaymentMethod = PaymentMethod,
                PaymentDate = now,
                Status = SubscriptionPaymentStatuses.Pending,
                CreatedDate = now,
                UpdatedDate = now
            };
            context.SubscriptionPayments.Add(payment);
            await context.SaveChangesAsync(cancellationToken);

            try
            {
                var form = await payTrClient.CreateFormAsync(AccountOf(payTr), new PayTrFormRequest(
                    payment.Id.ToString("N"),
                    userIp,
                    user.Email,
                    $"{user.Name} {user.LastName}".Trim(),
                    phone,
                    address,
                    item.Description,
                    quote.TotalAmount,
                    clientAppUrlResolver.BuildUrl($"/subscription?payment={payment.Id}")), cancellationToken);
                return new StartCheckoutResponse(payment.Id, form.Url ?? throw AppErrors.PaymentFormUnavailable, quote);
            }
            catch (AppException ex)
            {
                payment.Status = SubscriptionPaymentStatuses.Failed;
                payment.ErrorMessage = ex.Message;
                payment.UpdatedDate = DateTime.Now;
                await context.SaveChangesAsync(CancellationToken.None);
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<CheckoutStatusResponse> GetStatusAsync(Guid userId, Guid paymentId, CancellationToken cancellationToken = default)
        {
            var companyId = await CompanyIdOfAsync(userId, cancellationToken);
            var payment = await context.SubscriptionPayments.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == paymentId && p.CompanyId == companyId, cancellationToken)
                ?? throw AppErrors.SubscriptionPaymentNotFound;
            return new CheckoutStatusResponse(SubscriptionPaymentMapper.StatusOf(payment), payment.Description, payment.ErrorMessage);
        }

        /// <inheritdoc />
        public async Task<List<SubscriptionPaymentResponse>> GetMyPaymentsAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            var companyId = await CompanyIdOfAsync(userId, cancellationToken);
            // Formu açıp vazgeçilen denemeler müşteriye gösterilmez
            var payments = await context.SubscriptionPayments.AsNoTracking()
                .Include(p => p.Company)
                .Where(p => p.CompanyId == companyId && p.Status != SubscriptionPaymentStatuses.Pending)
                .OrderByDescending(p => p.PaymentDate)
                .Take(MyPaymentsLimit)
                .ToListAsync(cancellationToken);
            return payments.Select(SubscriptionPaymentMapper.ToResponse).ToList();
        }

        /// <inheritdoc />
        public async Task<bool> HandleCallbackAsync(PayTrCallback callback, CancellationToken cancellationToken = default)
        {
            // Kartla ödeme sonradan kapatılsa da açılmış formun bildirimi işlenir
            var payTr = await payTrSettings.GetAsync(cancellationToken);
            if (!payTrClient.IsCallbackValid(AccountOf(payTr), callback))
            {
                logger.LogWarning("PayTR bildirimi reddedildi: imza doğrulanamadı");
                return false;
            }

            var payment = Guid.TryParseExact(callback.MerchantOid, "N", out var paymentId)
                ? await context.SubscriptionPayments.AsNoTracking().FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken)
                : null;
            if (payment is null)
            {
                // İmza doğru ama kayıt bizde yok: yeniden denenmesi sonucu değiştirmez
                logger.LogError("PayTR bildirimi bilinmeyen ödeme için geldi: {MerchantOid}", callback.MerchantOid);
                return true;
            }

            var rejection = RejectionOf(callback, payment, payTr.IsTestMode);
            if (rejection is null)
                await CompleteAsync(payment, cancellationToken);
            else
                await RejectAsync(payment.Id, rejection, cancellationToken);
            return true;
        }

        private async Task CompleteAsync(SubscriptionPayment payment, CancellationToken cancellationToken)
        {
            var isCompleted = false;
            Guid? startedSubscriptionId = null;
            await context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                context.ChangeTracker.Clear();
                await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

                // Aynı bildirim birden çok kez gelebilir: satırı PAID yapan ilk istek paketi / krediyi verir, diğerleri bir şey yapmaz
                var now = DateTime.Now;
                var claimed = await context.SubscriptionPayments
                    .Where(p => p.Id == payment.Id && p.Status != SubscriptionPaymentStatuses.Paid)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(p => p.Status, SubscriptionPaymentStatuses.Paid)
                        .SetProperty(p => p.IsSuccess, true)
                        .SetProperty(p => p.ErrorMessage, (string?)null)
                        .SetProperty(p => p.PaymentDate, now)
                        .SetProperty(p => p.UpdatedDate, now), cancellationToken);
                if (claimed == 0)
                    return;

                if (payment.PlanId is { } planId)
                {
                    var subscriptionId = await lifecycle.ApplyPlanAsync(
                        payment.CompanyId, planId, payment.BillingPeriod ?? SubscriptionBillingPeriods.Monthly, cancellationToken: cancellationToken);
                    await context.SubscriptionPayments
                        .Where(p => p.Id == payment.Id)
                        .ExecuteUpdateAsync(s => s.SetProperty(p => p.SubscriptionId, subscriptionId), cancellationToken);
                    startedSubscriptionId = subscriptionId;
                }
                else if (payment.AiCreditUsd is { } creditUsd)
                {
                    await creditService.AddAsync(new AiCreditEntry(
                        payment.CompanyId, AiCreditTransactionTypes.Load, creditUsd, payment.Id, UserId: payment.UserId), cancellationToken);
                }

                await transaction.CommitAsync(cancellationToken);
                isCompleted = true;
            });

            if (!isCompleted)
                return;
            await mailer.PaymentReceivedAsync(payment.Id, cancellationToken);
            if (startedSubscriptionId is { } id)
                await mailer.PlanAppliedAsync(id, cancellationToken);
        }

        private async Task RejectAsync(Guid paymentId, string reason, CancellationToken cancellationToken) =>
            await context.SubscriptionPayments
                .Where(p => p.Id == paymentId && p.Status == SubscriptionPaymentStatuses.Pending)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Status, SubscriptionPaymentStatuses.Failed)
                    .SetProperty(p => p.ErrorMessage, reason)
                    .SetProperty(p => p.UpdatedDate, DateTime.Now), cancellationToken);

        private static PayTrAccount AccountOf(PayTrSetting setting) =>
            new(setting.MerchantId, setting.MerchantKey, setting.MerchantSalt, setting.IsTestMode);

        /// <summary>Ödeme kabul edilmeyecekse nedeni, kabul edilecekse null.</summary>
        private string? RejectionOf(PayTrCallback callback, SubscriptionPayment payment, bool isTestMode)
        {
            if (callback.Status != "success")
            {
                var reason = string.IsNullOrWhiteSpace(callback.FailedReasonMessage) ? "Ödeme tamamlanmadı." : callback.FailedReasonMessage.Trim();
                return reason.Length > MaxErrorLength ? reason[..MaxErrorLength] : reason;
            }

            if (callback.TestMode == "1" && !isTestMode)
            {
                logger.LogWarning("Canlı kipte deneme ödemesi bildirimi geldi, abonelik başlatılmadı: {PaymentId}", payment.Id);
                return "Deneme ödemesi.";
            }

            // Tahsil edilen tutar eksikse imza doğru olsa da abonelik başlamaz
            if (!long.TryParse(callback.TotalAmount, NumberStyles.None, CultureInfo.InvariantCulture, out var total)
                || total < PayTrClient.ToKurus(payment.Amount))
            {
                logger.LogError("PayTR tutarı beklenenden düşük: {PaymentId}, gelen {Total}, beklenen {Amount}",
                    payment.Id, callback.TotalAmount, payment.Amount);
                return "Tahsil edilen tutar eksik.";
            }

            return null;
        }

        private async Task<CheckoutItem> ResolveItemAsync(CheckoutItemRequest request, CancellationToken cancellationToken)
        {
            if (request.CreditAmount is { } creditAmount)
            {
                var setting = await creditSettings.GetAsync(cancellationToken);
                if (creditAmount < setting.MinLoadAmount || creditAmount > setting.MaxLoadAmount)
                    throw AppErrors.AiCreditAmountInvalid(setting.MinLoadAmount, setting.MaxLoadAmount);

                var credit = await creditSettings.QuoteAsync(Math.Round(creditAmount, 2, MidpointRounding.AwayFromZero), cancellationToken);
                return new CheckoutItem(BillingText.CreditDescription(credit.Credits), credit.AmountTry, LocalCurrency, null, null, credit);
            }

            if (!SubscriptionBillingPeriods.IsPayable(request.BillingPeriod))
                throw AppErrors.BillingPeriodInvalid;

            var plan = await context.Plans.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.PlanId && p.IsActive, cancellationToken)
                ?? throw AppErrors.PlanNotFound;
            var price = request.BillingPeriod == SubscriptionBillingPeriods.Yearly ? plan.PriceYearly : plan.PriceMonthly;
            if (plan.IsTrial || plan.IsCustomPrice || price <= 0)
                throw AppErrors.PlanNotPurchasable;
            return new CheckoutItem(
                BillingText.PlanDescription(plan.Name, request.BillingPeriod!), price, plan.CurrencyCode, plan.Id, request.BillingPeriod, null);
        }

        private async Task<CheckoutQuoteResponse> BuildQuoteAsync(CheckoutItem item, CancellationToken cancellationToken)
        {
            var currency = item.Currency.Trim().ToUpperInvariant();
            var rate = 1m;
            if (currency != LocalCurrency)
            {
                var latest = await exchangeRates.GetLatestAsync(currency, cancellationToken);
                rate = latest is { ForexSelling: > 0 } ? latest.ForexSelling : throw AppErrors.ExchangeRateUnavailable;
            }

            var vatRate = billingOptions.Value.VatRate;
            var net = Math.Round(item.Price * rate, 2, MidpointRounding.AwayFromZero);
            var vat = Math.Round(net * vatRate / 100, 2, MidpointRounding.AwayFromZero);
            return new CheckoutQuoteResponse(item.Description, item.Price, currency, rate, net, vatRate, vat, net + vat, item.Credit?.Credits);
        }

        /// <summary>Şirket kaydında boş olan telefon / adres doldurulur; dolu olan değiştirilmez (ödeme kaydıyla birlikte yazılır).</summary>
        private async Task FillCompanyContactAsync(Guid companyId, string phone, string address, CancellationToken cancellationToken)
        {
            var company = await context.Companies.FirstOrDefaultAsync(c => c.Id == companyId, cancellationToken) ?? throw AppErrors.CompanyNotFound;
            if (string.IsNullOrWhiteSpace(company.Phone)) company.Phone = phone;
            if (string.IsNullOrWhiteSpace(company.Address)) company.Address = address;
        }

        private Task<Guid?> CompanyIdOfAsync(Guid userId, CancellationToken cancellationToken) =>
            context.Users.Where(u => u.Id == userId).Select(u => u.CompanyId).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>Ödeme kaydının yanıtı; Status'u olmayan eski kayıtta IsSuccess'e bakılır.</summary>
    internal static class SubscriptionPaymentMapper
    {
        public static string StatusOf(SubscriptionPayment p) =>
            p.Status ?? (p.IsSuccess ? SubscriptionPaymentStatuses.Paid : SubscriptionPaymentStatuses.Failed);

        public static SubscriptionPaymentResponse ToResponse(SubscriptionPayment p) => new(
            p.Id, p.CompanyId, p.Company?.Name, p.SubscriptionId, p.Amount, p.Currency, p.PaymentMethod, p.PaymentDate, p.IsSuccess,
            p.ErrorMessage, p.CreatedDate, p.UpdatedDate, StatusOf(p), p.Description, p.NetAmount, p.VatRate);
    }
}
