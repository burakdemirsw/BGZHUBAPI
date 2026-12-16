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
    /// bildirimi gelince başlar. Deneme ortamındaki kullanıcıda PayTR'ye gidilmez, sonucu kullanıcı seçer (SimulateResultAsync);
    /// lisans ve kredi yine aynı yoldan (CompleteAsync) tanımlanır.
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
        /// <summary>Deneme ortamında açılan ödemenin yöntemi; sonucu yalnız bu ödemelere verilebilir.</summary>
        private const string SimulatedPaymentMethod = "Deneme ödemesi (para alınmadı)";
        private const string SimulatedFailureReason = "Kart reddedildi (deneme ödemesi).";
        private const int MinPhoneDigits = 10;
        private const int MinAddressLength = 10;
        private const int MaxErrorLength = 500;
        private const int MyPaymentsLimit = 50;

        private sealed record CheckoutItem(
            string Description, decimal Price, string Currency, IReadOnlyList<Plan> Plans, string? BillingPeriod, AiCreditQuote? Credit);

        /// <inheritdoc />
        public async Task<CheckoutQuoteResponse> GetQuoteAsync(Guid userId, CheckoutItemRequest request, CancellationToken cancellationToken = default)
        {
            var companyId = await CompanyIdOfAsync(userId, cancellationToken) ?? throw AppErrors.CompanyNotFound;
            return await BuildQuoteAsync(await ResolveItemAsync(companyId, request, cancellationToken), cancellationToken);
        }

        /// <inheritdoc />
        public async Task<StartCheckoutResponse> StartAsync(Guid userId, StartCheckoutRequest request, string userIp, CancellationToken cancellationToken = default)
        {
            var isSystemAdmin = await roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);
            var payTr = await payTrSettings.GetAsync(cancellationToken);
            var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
                ?? throw AppErrors.UserNotFound;
            var isSimulation = payTr.IsSimulationFor(user.Email);
            if (!isSimulation && !payTr.IsOpenFor(isSystemAdmin))
                throw AppErrors.CardPaymentNotConfigured;

            var phone = (request.Phone ?? string.Empty).Trim();
            var address = (request.Address ?? string.Empty).Trim();
            if (phone.Count(char.IsDigit) < MinPhoneDigits || address.Length < MinAddressLength)
                throw AppErrors.BillingContactRequired;

            if (user.CompanyId is not { } companyId || companyId == Guid.Empty)
                throw AppErrors.CompanyNotFound;
            if (!isSystemAdmin && !await roleUserService.IsInRoleAsync(userId, RoleNames.CompanyAdmin, cancellationToken))
                throw AppErrors.SubscriptionPurchaseDenied;

            var item = await ResolveItemAsync(
                companyId, new CheckoutItemRequest(request.PlanIds, request.BillingPeriod, request.CreditAmount), cancellationToken);
            var now = DateTime.Now;
            var quote = await BuildQuoteAsync(item, cancellationToken);
            await FillCompanyContactAsync(companyId, phone, address, cancellationToken);

            var payment = new SubscriptionPayment
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                UserId = userId,
                PlanId = item.Plans.Count == 1 ? item.Plans[0].Id : null,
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
                PaymentMethod = isSimulation ? SimulatedPaymentMethod : PaymentMethod,
                PaymentDate = now,
                Status = SubscriptionPaymentStatuses.Pending,
                CreatedDate = now,
                UpdatedDate = now
            };
            context.SubscriptionPayments.Add(payment);
            context.SubscriptionPaymentItems.AddRange(item.Plans.Select(p => SubscriptionLifecycleService.BuildItem(payment, p, item.BillingPeriod!)));
            await context.SaveChangesAsync(cancellationToken);
            if (isSimulation)
                return new StartCheckoutResponse(payment.Id, string.Empty, quote, IsSimulation: true);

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

        /// <inheritdoc />
        public async Task<CheckoutStatusResponse> SimulateResultAsync(
            Guid userId, Guid paymentId, SimulatePaymentRequest request, CancellationToken cancellationToken = default)
        {
            var companyId = await RequireSimulationCompanyAsync(userId, cancellationToken);
            var payment = await context.SubscriptionPayments.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == paymentId && p.CompanyId == companyId && p.PaymentMethod == SimulatedPaymentMethod, cancellationToken)
                ?? throw AppErrors.SubscriptionPaymentNotFound;

            // Sonuçlanmış ödeme yeniden sonuçlanmaz (PayTR bildiriminin tekrarındaki gibi)
            if (payment.Status == SubscriptionPaymentStatuses.Pending)
            {
                if (request.IsSuccess)
                    await CompleteAsync(payment, cancellationToken);
                else
                    await RejectAsync(payment.Id, FailureText(request.FailureReason), cancellationToken);
            }
            return await GetStatusAsync(userId, paymentId, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<AiCreditStatus?> SimulateCreditUsageAsync(
            Guid userId, SimulateCreditUsageRequest request, CancellationToken cancellationToken = default)
        {
            if (!SimulatedCreditUsageLevels.IsValid(request.Level))
                throw AppErrors.PaymentSimulationLevelInvalid;
            var companyId = await RequireSimulationCompanyAsync(userId, cancellationToken);
            return await creditService.SpendForTestAsync(companyId, request.Level == SimulatedCreditUsageLevels.Low, cancellationToken);
        }

        /// <summary>Deneme ortamındaki kullanıcının şirketi; ortam kapalıysa ya da kullanıcı listede değilse hata.</summary>
        private async Task<Guid> RequireSimulationCompanyAsync(Guid userId, CancellationToken cancellationToken)
        {
            var user = await context.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.Email, u.CompanyId })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.UserNotFound;
            if (!(await payTrSettings.GetAsync(cancellationToken)).IsSimulationFor(user.Email))
                throw AppErrors.PaymentSimulationClosed;
            return user.CompanyId is { } companyId && companyId != Guid.Empty ? companyId : throw AppErrors.CompanyNotFound;
        }

        private static string FailureText(string? reason)
        {
            var text = string.IsNullOrWhiteSpace(reason) ? SimulatedFailureReason : reason.Trim();
            return text.Length > MaxErrorLength ? text[..MaxErrorLength] : text;
        }

        private async Task CompleteAsync(SubscriptionPayment payment, CancellationToken cancellationToken)
        {
            var isCompleted = false;
            var startedSubscriptionIds = new List<Guid>();
            await context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                context.ChangeTracker.Clear();
                startedSubscriptionIds.Clear();
                await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

                // Aynı bildirim birden çok kez gelebilir: satırı PAID yapan ilk istek lisansları / krediyi verir, diğerleri bir şey yapmaz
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

                var items = await context.SubscriptionPaymentItems.AsNoTracking().Where(i => i.PaymentId == payment.Id).ToListAsync(cancellationToken);
                foreach (var item in items)
                {
                    var subscriptionId = await lifecycle.ApplyPlanAsync(
                        payment.CompanyId, item.PlanId, payment.BillingPeriod ?? SubscriptionBillingPeriods.Monthly, cancellationToken: cancellationToken);
                    await context.SubscriptionPaymentItems
                        .Where(i => i.Id == item.Id)
                        .ExecuteUpdateAsync(s => s.SetProperty(i => i.SubscriptionId, subscriptionId), cancellationToken);
                    startedSubscriptionIds.Add(subscriptionId);
                }
                if (startedSubscriptionIds.Count == 1)
                {
                    var subscriptionId = startedSubscriptionIds[0];
                    await context.SubscriptionPayments
                        .Where(p => p.Id == payment.Id)
                        .ExecuteUpdateAsync(s => s.SetProperty(p => p.SubscriptionId, subscriptionId), cancellationToken);
                }
                if (payment.AiCreditUsd is { } creditUsd)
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
            if (startedSubscriptionIds.Count > 0)
                await mailer.PlansAppliedAsync(startedSubscriptionIds, cancellationToken);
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

        private async Task<CheckoutItem> ResolveItemAsync(Guid companyId, CheckoutItemRequest request, CancellationToken cancellationToken)
        {
            if (request.CreditAmount is { } creditAmount)
            {
                await EnsureUsesAiAsync(companyId, cancellationToken);
                var setting = await creditSettings.GetAsync(cancellationToken);
                if (creditAmount < setting.MinLoadAmount || creditAmount > setting.MaxLoadAmount)
                    throw AppErrors.AiCreditAmountInvalid(setting.MinLoadAmount, setting.MaxLoadAmount);

                var credit = await creditSettings.QuoteAsync(Math.Round(creditAmount, 2, MidpointRounding.AwayFromZero), cancellationToken);
                return new CheckoutItem(BillingText.CreditDescription(credit.Credits), credit.AmountTry, LocalCurrency, [], null, credit);
            }

            if (!SubscriptionBillingPeriods.IsPayable(request.BillingPeriod))
                throw AppErrors.BillingPeriodInvalid;

            var plans = await lifecycle.ResolvePlansAsync(companyId, request.PlanIds, cancellationToken);
            if (plans.Any(p => !p.IsActive || p.IsTrial || p.IsCustomPrice || SubscriptionLifecycleService.PriceOf(p, request.BillingPeriod!) <= 0))
                throw AppErrors.PlanNotPurchasable;
            if (plans.Select(p => p.CurrencyCode.ToUpperInvariant()).Distinct().Count() > 1)
                throw AppErrors.LicenceCurrencyMismatch;
            return new CheckoutItem(
                BillingText.PlanDescription(plans.Select(p => p.Name), request.BillingPeriod!),
                plans.Sum(p => SubscriptionLifecycleService.PriceOf(p, request.BillingPeriod!)),
                plans[0].CurrencyCode, plans, request.BillingPeriod, null);
        }

        /// <summary>Krediyi yalnız AI kullanan bir uygulamanın süren lisansı olan şirket yükleyebilir; yoksa harcayacak yeri olmaz.</summary>
        private async Task EnsureUsesAiAsync(Guid companyId, CancellationToken cancellationToken)
        {
            var now = DateTime.Now;
            var appCodes = await context.Subscriptions
                .Where(s => s.CompanyId == companyId && s.IsActive && !s.IsCancelled && s.EndDate > now)
                .SelectMany(s => s.Plan!.PlanApps)
                .Select(a => a.AppCode)
                .ToListAsync(cancellationToken);
            if (!appCodes.Any(AppCodes.UsesAi))
                throw AppErrors.AiLicenceRequired;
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
            return new CheckoutQuoteResponse(item.Description, item.Price, currency, rate, net, vatRate, vat, net + vat,
                item.Plans.Select(p => new CheckoutLineResponse(p.Name, SubscriptionLifecycleService.PriceOf(p, item.BillingPeriod!))).ToList(),
                item.Credit?.Credits);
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
