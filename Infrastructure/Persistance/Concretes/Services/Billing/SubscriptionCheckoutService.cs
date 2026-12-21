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
using SubscriptionEntity = Domain.Entities.Subscription;

namespace Persistance.Concretes.Services.Billing
{
    /// <summary>
    /// Kartla ödeme: sepetteki lisanslar ve AI kredisi tek ödemeyle alınır. Tutarı her zaman sunucu hesaplar; abonelik müşterinin dönüş sayfasında değil, yalnız PayTR'nin imzalı
    /// bildirimi gelince başlar. Deneme ortamındaki kullanıcıda PayTR'ye gidilmez, sonucu kullanıcı seçer (SimulateResultAsync);
    /// lisans ve kredi yine aynı yoldan (CompleteAsync) tanımlanır. Havaleyle ödemede müşteri havaleyi bildirir
    /// (ReportBankTransferAsync), ödeme Sistem Yöneticisi onaylayınca aynı yoldan tamamlanır. Müşteri kartının kaydedilmesini
    /// isterse ödeme PayTR Direkt API'yle alınır, kart bildirimle birlikte kaydedilir; otomatik yenileme ödemesi
    /// (ChargeRenewalAsync) kayıtlı karttan çekilir ve yine aynı yoldan tamamlanır.
    /// </summary>
    public sealed class SubscriptionCheckoutService(
        AIMessageDbContext context,
        ISubscriptionLifecycleService lifecycle,
        IExchangeRateService exchangeRates,
        IAiCreditService creditService,
        IAiCreditSettingsService creditSettings,
        ISubscriptionMailer mailer,
        IAiCreditLoadMailer creditLoadMailer,
        IRoleUserService roleUserService,
        IPayTrClient payTrClient,
        IPayTrSettingsService payTrSettings,
        ISubscriptionCardService cards,
        ISubscriptionBankAccountService bankAccounts,
        ISubscriptionVoucherService vouchers,
        IClientAppUrlResolver clientAppUrlResolver,
        IOptions<BillingOptions> billingOptions,
        ILogger<SubscriptionCheckoutService> logger) : ISubscriptionCheckoutService
    {
        private const string LocalCurrency = "TRY";
        private const string CreditCurrency = "USD";
        private const string PaymentMethod = "Kredi Kartı (PayTR)";
        /// <summary>Deneme ortamında açılan ödemenin yöntemi; sonucu yalnız bu ödemelere verilebilir.</summary>
        private const string SimulatedPaymentMethod = "Deneme ödemesi (para alınmadı)";
        private const string SimulatedFailureReason = "Kart reddedildi (deneme ödemesi).";
        private const string BankTransferRejectedReason = "Havale hesabımıza ulaşmadı.";
        private const int MinPhoneDigits = 10;
        private const int MinAddressLength = 10;
        private const int MaxErrorLength = 500;
        private const int MyPaymentsLimit = 50;
        private const string RenewalUnknownReason = "Ödemenin sonucu PayTR'den alınamadı.";

        /// <summary>Sepetteki lisans; NetAmount KDV hariç TL karşılığıdır.</summary>
        private sealed record CartLicence(Plan Plan, decimal ListPrice, decimal NetAmount);

        /// <summary>Sepetteki AI kredisi.</summary>
        private sealed record CartCredit(AiCreditQuote Quote, string ProductCode);

        /// <summary>Açılan ödeme kaydı; telefon ve adres PayTR formuna da gider.</summary>
        private sealed record OpenedPayment(SubscriptionPayment Payment, CheckoutQuoteResponse Quote, string Phone, string Address);

        /// <param name="Currency">Lisansların para birimi; yalnız kredi varsa dolar.</param>
        /// <param name="ExchangeRate">Currency'nin TL karşılığı.</param>
        /// <param name="Voucher">Sepette kullanılan hediye çeki; Rate çekin para biriminin TL karşılığı.</param>
        private sealed record Cart(
            IReadOnlyList<CartLicence> Licences, string? BillingPeriod, string Currency, decimal ExchangeRate, CartCredit? Credit,
            CartVoucher? Voucher = null);

        private sealed record CartVoucher(SubscriptionVoucherTerms Terms, decimal Rate);

        /// <inheritdoc />
        public async Task<CheckoutQuoteResponse> GetQuoteAsync(Guid userId, CheckoutItemRequest request, CancellationToken cancellationToken = default)
        {
            var companyId = await CompanyIdOfAsync(userId, cancellationToken) ?? throw AppErrors.CompanyNotFound;
            return BuildQuote(await ResolveCartAsync(companyId, request, cancellationToken));
        }

        /// <inheritdoc />
        public async Task<StartCheckoutResponse> StartAsync(
            Guid userId, StartCheckoutRequest request, string userIp, string cardReturnUrl, CancellationToken cancellationToken = default)
        {
            var isSystemAdmin = await roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);
            var payTr = await payTrSettings.GetAsync(cancellationToken);
            var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
                ?? throw AppErrors.UserNotFound;
            var isSimulation = payTr.IsSimulationFor(user.Email);
            if (!isSimulation && !payTr.IsOpenFor(isSystemAdmin))
                throw AppErrors.CardPaymentNotConfigured;
            // Kart yalnız gerçek PayTR'de ve lisansla birlikte kaydedilir (otomatik yenilenecek olan lisanstır)
            if (request.StoreCard && (isSimulation || !payTr.IsAutoRenewOpenFor(isSystemAdmin)))
                throw AppErrors.AutoRenewNotAvailable;
            if (request.StoreCard && request.PlanIds is not { Count: > 0 })
                throw AppErrors.CardStoreNeedsLicence;

            var (payment, quote, phone, address) = await OpenPaymentAsync(
                userId, user.CompanyId, isSystemAdmin, request, isSimulation ? SimulatedPaymentMethod : PaymentMethod, cancellationToken,
                isSimulation ? null : userIp);
            if (isSimulation)
                return new StartCheckoutResponse(payment.Id, string.Empty, quote, IsSimulation: true);

            try
            {
                var formRequest = new PayTrFormRequest(
                    payment.Id.ToString("N"),
                    userIp,
                    user.Email,
                    $"{user.Name} {user.LastName}".Trim(),
                    phone,
                    address,
                    quote.Description,
                    quote.TotalAmount,
                    clientAppUrlResolver.BuildUrl($"/subscription?payment={payment.Id}"),
                    BuildBasket(quote));
                if (request.StoreCard)
                {
                    // Direkt API'de PayTR ödemeden sonra tarayıcıyı POST'la da dönderebilir: dönüşü API karşılar, panele yönlendirir
                    var utoken = (await cards.GetKeysAsync(payment.CompanyId, cancellationToken))?.UToken;
                    var direct = payTrClient.CreateCardStoreForm(
                        AccountOf(payTr), formRequest with { ReturnUrl = $"{cardReturnUrl.TrimEnd('/')}/{payment.Id}" }, utoken);
                    return new StartCheckoutResponse(payment.Id, string.Empty, quote, DirectForm: direct);
                }

                var form = await payTrClient.CreateFormAsync(AccountOf(payTr), formRequest, cancellationToken);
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
        public async Task<BankTransferReportResponse> ReportBankTransferAsync(
            Guid userId, StartCheckoutRequest request, CancellationToken cancellationToken = default)
        {
            if ((await bankAccounts.GetActiveAsync(cancellationToken)).Count == 0)
                throw AppErrors.BankTransferNotAvailable;
            var user = await context.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.CompanyId })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.UserNotFound;
            var isSystemAdmin = await roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);

            var opened = await OpenPaymentAsync(
                userId, user.CompanyId, isSystemAdmin, request, SubscriptionPaymentMethods.BankTransfer, cancellationToken);
            logger.LogInformation("Havale bildirimi alındı, onay bekliyor: {PaymentId}", opened.Payment.Id);
            return new BankTransferReportResponse(opened.Payment.Id, opened.Quote);
        }

        /// <inheritdoc />
        public async Task ApproveBankTransferAsync(Guid paymentId, CancellationToken cancellationToken = default)
        {
            var payment = await context.SubscriptionPayments.AsNoTracking().FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken)
                ?? throw AppErrors.SubscriptionPaymentNotFound;
            // Aynı anda reddedilen ya da onaylanan havale ikinci kez tamamlanmaz: satır yalnız PENDING'ken alınır
            if (!SubscriptionPaymentMethods.AwaitsApproval(payment.Status, payment.PaymentMethod)
                || await CompleteAsync(payment, cancellationToken, onlyPending: true) is null)
                throw AppErrors.PaymentNotAwaitingApproval;
        }

        /// <inheritdoc />
        public async Task RejectBankTransferAsync(Guid paymentId, string? reason, CancellationToken cancellationToken = default)
        {
            var text = string.IsNullOrWhiteSpace(reason) ? BankTransferRejectedReason : reason.Trim();
            if (text.Length > MaxErrorLength)
                text = text[..MaxErrorLength];

            var rejected = await context.SubscriptionPayments
                .Where(p => p.Id == paymentId
                    && p.Status == SubscriptionPaymentStatuses.Pending
                    && p.PaymentMethod == SubscriptionPaymentMethods.BankTransfer)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Status, SubscriptionPaymentStatuses.Failed)
                    .SetProperty(p => p.ErrorMessage, text)
                    .SetProperty(p => p.UpdatedDate, DateTime.Now), cancellationToken);
            if (rejected == 0)
            {
                throw await context.SubscriptionPayments.AnyAsync(p => p.Id == paymentId, cancellationToken)
                    ? AppErrors.PaymentNotAwaitingApproval
                    : AppErrors.SubscriptionPaymentNotFound;
            }
            await mailer.BankTransferRejectedAsync(paymentId, cancellationToken);
        }

        /// <summary>
        /// Ödeme kaydını (PENDING) sepetin satırlarıyla açar: iletişim bilgisi, şirket, satın alma yetkisi ve sepet denetlenir;
        /// şirketin boş telefon / adresi doldurulur.
        /// </summary>
        private async Task<OpenedPayment> OpenPaymentAsync(
            Guid userId, Guid? userCompanyId, bool isSystemAdmin, StartCheckoutRequest request, string paymentMethod,
            CancellationToken cancellationToken, string? userIp = null)
        {
            var phone = (request.Phone ?? string.Empty).Trim();
            var address = (request.Address ?? string.Empty).Trim();
            if (phone.Count(char.IsDigit) < MinPhoneDigits || address.Length < MinAddressLength)
                throw AppErrors.BillingContactRequired;

            if (userCompanyId is not { } companyId || companyId == Guid.Empty)
                throw AppErrors.CompanyNotFound;
            if (!isSystemAdmin && !await roleUserService.IsInRoleAsync(userId, RoleNames.CompanyAdmin, cancellationToken))
                throw AppErrors.SubscriptionPurchaseDenied;

            var cart = await ResolveCartAsync(
                companyId, new CheckoutItemRequest(request.PlanIds, request.BillingPeriod, request.CreditAmountUsd, request.VoucherCode),
                cancellationToken);
            var now = DateTime.Now;
            var quote = BuildQuote(cart);
            await FillCompanyContactAsync(companyId, phone, address, cancellationToken);

            var payment = new SubscriptionPayment
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                UserId = userId,
                PlanId = cart.Licences.Count == 1 ? cart.Licences[0].Plan.Id : null,
                BillingPeriod = cart.BillingPeriod,
                AiCreditUsd = cart.Credit?.Quote.CreditUsd,
                AiCreditMarginPercent = cart.Credit?.Quote.MarginPercent,
                AiCreditUsdRate = cart.Credit?.Quote.UsdRate,
                VoucherId = cart.Voucher?.Terms.Id,
                VoucherCode = quote.Discount?.Code,
                DiscountAmount = quote.Discount?.Amount,
                Description = quote.Description,
                ListPrice = quote.ListPrice,
                ListCurrency = quote.ListCurrency,
                ExchangeRate = quote.ExchangeRate,
                VatRate = quote.VatRate,
                NetAmount = quote.NetAmount,
                Amount = quote.TotalAmount,
                Currency = LocalCurrency,
                PaymentMethod = paymentMethod,
                PaymentDate = now,
                Status = SubscriptionPaymentStatuses.Pending,
                StoreCard = request.StoreCard,
                UserIp = userIp,
                CreatedDate = now,
                UpdatedDate = now
            };
            await AddPaymentAsync(payment, cart, cancellationToken);
            return new OpenedPayment(payment, quote, phone, address);
        }

        /// <summary>Ödeme kaydını sepetin satırlarıyla yazar.</summary>
        private async Task AddPaymentAsync(SubscriptionPayment payment, Cart cart, CancellationToken cancellationToken)
        {
            context.SubscriptionPayments.Add(payment);
            context.SubscriptionPaymentItems.AddRange(
                cart.Licences.Select(l => SubscriptionPaymentItems.ForPlan(payment, l.Plan, cart.BillingPeriod!, l.NetAmount)));
            if (cart.Credit is { } credit)
                context.SubscriptionPaymentItems.Add(SubscriptionPaymentItems.ForCredit(payment, credit.Quote, credit.ProductCode));
            await context.SaveChangesAsync(cancellationToken);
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
            // Formu açıp vazgeçilen denemeler müşteriye gösterilmez; onay bekleyen havale bildirimi gösterilir
            var payments = await context.SubscriptionPayments.AsNoTracking()
                .Include(p => p.Company)
                .Include(p => p.Items)
                .Where(p => p.CompanyId == companyId
                    && (p.Status != SubscriptionPaymentStatuses.Pending || p.PaymentMethod == SubscriptionPaymentMethods.BankTransfer))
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
            {
                // Kart, ödemeyi bu bildirim tamamladıysa kaydedilir (bildirimin tekrarında yeniden okunmaz)
                if (await CompleteAsync(payment, cancellationToken) is { } started && payment.StoreCard)
                    await cards.SaveFromPaymentAsync(payment.Id, callback.UToken, started, cancellationToken);
            }
            else
            {
                // Otomatik yenilemenin reddini müşteriye yenileme işi yazar (yeniden denenecek mi, durdu mu)
                await RejectAsync(payment.Id, rejection, cancellationToken, notify: payment.PaymentMethod != SubscriptionPaymentMethods.AutoRenewal);
            }
            return true;
        }

        /// <inheritdoc />
        public async Task<CheckoutQuoteResponse> QuoteRenewalAsync(Guid subscriptionId, CancellationToken cancellationToken = default)
        {
            var subscription = await context.Subscriptions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == subscriptionId, cancellationToken)
                ?? throw AppErrors.SubscriptionNotFound;
            return BuildQuote(await ResolveRenewalCartAsync(subscription, cancellationToken));
        }

        /// <inheritdoc />
        public async Task<RenewalChargeResult> ChargeRenewalAsync(Guid subscriptionId, CancellationToken cancellationToken = default)
        {
            var payTr = await payTrSettings.GetAsync(cancellationToken);
            if (!payTr.IsActive || !payTr.IsAutoRenewEnabled)
                throw AppErrors.AutoRenewNotAvailable;
            var subscription = await context.Subscriptions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == subscriptionId, cancellationToken)
                ?? throw AppErrors.SubscriptionNotFound;
            var card = await cards.GetKeysAsync(subscription.CompanyId, cancellationToken) ?? throw AppErrors.SavedCardRequired;
            var cart = await ResolveRenewalCartAsync(subscription, cancellationToken);
            var quote = BuildQuote(cart);
            var company = await context.Companies.AsNoTracking()
                .Where(c => c.Id == subscription.CompanyId)
                .Select(c => new { c.Phone, c.Address })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.CompanyNotFound;
            // Ödeme kartı kaydedenin adına açılır; o kullanıcı artık yoksa şirketin ilk açık kullanıcısının
            var user = await context.Users.AsNoTracking()
                .Where(u => u.CompanyId == subscription.CompanyId && (u.Id == card.UserId || !u.IsBlocked))
                .OrderByDescending(u => u.Id == card.UserId)
                .ThenBy(u => u.CreatedDate)
                .Select(u => new { u.Id, u.Email, u.Name, u.LastName })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.UserNotFound;

            var now = DateTime.Now;
            var payment = new SubscriptionPayment
            {
                Id = Guid.NewGuid(),
                CompanyId = subscription.CompanyId,
                SubscriptionId = subscription.Id,
                UserId = user.Id,
                PlanId = subscription.PlanId,
                BillingPeriod = cart.BillingPeriod,
                Description = quote.Description,
                ListPrice = quote.ListPrice,
                ListCurrency = quote.ListCurrency,
                ExchangeRate = quote.ExchangeRate,
                VatRate = quote.VatRate,
                NetAmount = quote.NetAmount,
                Amount = quote.TotalAmount,
                Currency = LocalCurrency,
                PaymentMethod = SubscriptionPaymentMethods.AutoRenewal,
                PaymentDate = now,
                Status = SubscriptionPaymentStatuses.Pending,
                UserIp = card.UserIp,
                CreatedDate = now,
                UpdatedDate = now
            };
            await AddPaymentAsync(payment, cart, cancellationToken);

            var result = await payTrClient.ChargeStoredCardAsync(AccountOf(payTr), new PayTrFormRequest(
                payment.Id.ToString("N"),
                string.IsNullOrWhiteSpace(card.UserIp) ? "127.0.0.1" : card.UserIp,
                user.Email,
                $"{user.Name} {user.LastName}".Trim(),
                company.Phone ?? string.Empty,
                company.Address ?? string.Empty,
                quote.Description,
                quote.TotalAmount,
                clientAppUrlResolver.BuildUrl("/subscription"),
                BuildBasket(quote)), card.UToken, card.CToken, cancellationToken);
            switch (result.Status)
            {
                case PayTrChargeStatuses.Success:
                    // Bildirim de gelir; ödeme ikinci kez tamamlanmaz
                    await CompleteAsync(payment, cancellationToken);
                    break;
                case PayTrChargeStatuses.Failed:
                    await RejectAsync(payment.Id, FailureText(result.Reason), cancellationToken, notify: false);
                    break;
                // Bekleyen ya da sonucu okunamayan çekim PENDING kalır: sonucu bildirim ya da SettleRenewalAsync verir
            }
            return new RenewalChargeResult(payment.Id, result.Status, result.Reason);
        }

        /// <inheritdoc />
        public async Task SettleRenewalAsync(Guid paymentId, bool giveUp, CancellationToken cancellationToken = default)
        {
            var payment = await context.SubscriptionPayments.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == paymentId
                    && p.Status == SubscriptionPaymentStatuses.Pending
                    && p.PaymentMethod == SubscriptionPaymentMethods.AutoRenewal, cancellationToken);
            if (payment is null)
                return;

            var payTr = await payTrSettings.GetAsync(cancellationToken);
            var state = await payTrClient.FindPaymentAsync(AccountOf(payTr), payment.Id.ToString("N"), cancellationToken);
            if (state is not null && state.PaidAmount >= payment.Amount)
            {
                await CompleteAsync(payment, cancellationToken);
                return;
            }
            if (state is not null)
                logger.LogError("Otomatik yenilemede çekilen tutar eksik: {PaymentId}, çekilen {Paid}", payment.Id, state.PaidAmount);
            // Geç gelen başarılı bildirim başarısız yazılan ödemeyi yine tamamlar (CompleteAsync)
            if (giveUp)
                await RejectAsync(payment.Id, RenewalUnknownReason, cancellationToken, notify: false);
        }

        /// <summary>Yenilenecek lisansın sepeti: bugünkü fiyatı, hediye çeki yok. Lisans artık satılmıyorsa nedeniyle hata.</summary>
        private Task<Cart> ResolveRenewalCartAsync(SubscriptionEntity subscription, CancellationToken cancellationToken) =>
            SubscriptionBillingPeriods.IsPayable(subscription.BillingPeriod)
                ? ResolveCartAsync(
                    subscription.CompanyId, new CheckoutItemRequest([subscription.PlanId], subscription.BillingPeriod, null), cancellationToken)
                : throw AppErrors.AutoRenewNotPossible;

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

        /// <summary>
        /// Lisansları ve krediyi tanımlar, mailleri yazar; ödemeyi bu çağrı tamamladıysa başlayan / uzayan aboneliklerin Id'leri, yoksa
        /// null. PayTR reddedilen kartta yeniden denemeye izin verdiği için başarısız ödeme de tamamlanabilir; onlyPending yalnız
        /// bekleyen ödemeyi alır (havale onayı).
        /// </summary>
        private async Task<IReadOnlyList<Guid>?> CompleteAsync(SubscriptionPayment payment, CancellationToken cancellationToken, bool onlyPending = false)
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
                var claim = context.SubscriptionPayments.Where(p => p.Id == payment.Id);
                claim = onlyPending
                    ? claim.Where(p => p.Status == SubscriptionPaymentStatuses.Pending)
                    : claim.Where(p => p.Status != SubscriptionPaymentStatuses.Paid);
                var claimed = await claim
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(p => p.Status, SubscriptionPaymentStatuses.Paid)
                        .SetProperty(p => p.IsSuccess, true)
                        .SetProperty(p => p.ErrorMessage, (string?)null)
                        .SetProperty(p => p.PaymentDate, now)
                        .SetProperty(p => p.UpdatedDate, now), cancellationToken);
                if (claimed == 0)
                    return;

                // AI kredisinin satırında lisans yoktur; kredisi aşağıda verilir
                var licences = await context.SubscriptionPaymentItems.AsNoTracking()
                    .Where(i => i.PaymentId == payment.Id && i.PlanId != null)
                    .ToListAsync(cancellationToken);
                foreach (var item in licences)
                {
                    var subscriptionId = await lifecycle.ApplyPlanAsync(
                        payment.CompanyId, item.PlanId!.Value, payment.BillingPeriod ?? SubscriptionBillingPeriods.Monthly, cancellationToken: cancellationToken);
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
                return null;
            await mailer.PaymentReceivedAsync(payment.Id, cancellationToken);
            if (startedSubscriptionIds.Count > 0)
                await mailer.PlansAppliedAsync(startedSubscriptionIds, cancellationToken);
            if (payment.AiCreditUsd is { } loadedUsd)
                await creditLoadMailer.LoadedAsync(payment.CompanyId, loadedUsd, cancellationToken);
            return startedSubscriptionIds.ToList();
        }

        /// <param name="notify">false: müşteriye "ödeme alınamadı" maili yazılmaz (otomatik yenilemede yenileme işi yazar).</param>
        private async Task RejectAsync(Guid paymentId, string reason, CancellationToken cancellationToken, bool notify = true)
        {
            var rejected = await context.SubscriptionPayments
                .Where(p => p.Id == paymentId && p.Status == SubscriptionPaymentStatuses.Pending)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Status, SubscriptionPaymentStatuses.Failed)
                    .SetProperty(p => p.ErrorMessage, reason)
                    .SetProperty(p => p.UpdatedDate, DateTime.Now), cancellationToken);
            if (rejected > 0 && notify)
                await mailer.PaymentFailedAsync(paymentId, cancellationToken);
        }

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

        /// <summary>Sepetteki lisansları ve krediyi denetler, TL karşılıklarını bulur.</summary>
        private async Task<Cart> ResolveCartAsync(Guid companyId, CheckoutItemRequest request, CancellationToken cancellationToken)
        {
            var hasLicence = request.PlanIds is { Count: > 0 };
            if (!hasLicence && request.CreditAmountUsd is null)
                throw AppErrors.CartEmpty;

            var plans = hasLicence ? await ResolvePurchasablePlansAsync(companyId, request, cancellationToken) : [];
            var credit = request.CreditAmountUsd is { } amountUsd ? await ResolveCreditAsync(companyId, plans, amountUsd, cancellationToken) : null;

            var currency = plans.Count > 0 ? plans[0].CurrencyCode.Trim().ToUpperInvariant() : CreditCurrency;
            var rate = await GetExchangeRateAsync(currency, cancellationToken);
            var licences = plans.Select(p =>
            {
                var price = SubscriptionLifecycleService.PriceOf(p, request.BillingPeriod!);
                return new CartLicence(p, price, Math.Round(price * rate, 2, MidpointRounding.AwayFromZero));
            }).ToList();
            var voucher = await ResolveVoucherAsync(companyId, request.VoucherCode, currency, rate, cancellationToken);
            return new Cart(licences, hasLicence ? request.BillingPeriod : null, currency, rate, credit, voucher);
        }

        /// <summary>Sepetteki hediye çeki ve para biriminin TL kuru; kod yazılmadıysa boş, kullanılamıyorsa nedeniyle hata.</summary>
        private async Task<CartVoucher?> ResolveVoucherAsync(
            Guid companyId, string? code, string cartCurrency, decimal cartRate, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(code))
                return null;
            var terms = await vouchers.GetUsableAsync(companyId, code, cancellationToken);
            var currency = terms.CurrencyCode.Trim().ToUpperInvariant();
            var rate = currency == cartCurrency ? cartRate : await GetExchangeRateAsync(currency, cancellationToken);
            return new CartVoucher(terms, rate);
        }

        private async Task<CartCredit> ResolveCreditAsync(Guid companyId, List<Plan> cartPlans, decimal amountUsd, CancellationToken cancellationToken)
        {
            await EnsureUsesAiAsync(companyId, cartPlans, cancellationToken);
            var setting = await creditSettings.GetAsync(cancellationToken);
            if (amountUsd < setting.MinLoadUsd || amountUsd > setting.MaxLoadUsd)
                throw AppErrors.AiCreditAmountInvalid(setting.MinLoadUsd, setting.MaxLoadUsd);

            var quote = await creditSettings.QuoteUsdAsync(Math.Round(amountUsd, 2, MidpointRounding.AwayFromZero), cancellationToken);
            return new CartCredit(quote, setting.ProductCode);
        }

        /// <summary>Kartla alınabilecek lisanslar; hepsi aynı para biriminde olmalıdır.</summary>
        private async Task<List<Plan>> ResolvePurchasablePlansAsync(Guid companyId, CheckoutItemRequest request, CancellationToken cancellationToken)
        {
            if (!SubscriptionBillingPeriods.IsPayable(request.BillingPeriod))
                throw AppErrors.BillingPeriodInvalid;

            var plans = await lifecycle.ResolvePlansAsync(companyId, request.PlanIds, cancellationToken);
            if (plans.Any(p => !p.IsActive || p.IsTrial || p.IsCustomPrice || SubscriptionLifecycleService.PriceOf(p, request.BillingPeriod!) <= 0))
                throw AppErrors.PlanNotPurchasable;
            if (plans.Select(p => p.CurrencyCode.ToUpperInvariant()).Distinct().Count() > 1)
                throw AppErrors.LicenceCurrencyMismatch;
            return plans;
        }

        /// <summary>
        /// Krediyi yalnız AI kullanan bir uygulamanın lisansı süren ya da onu aynı sepette alan şirket yükleyebilir; yoksa
        /// harcayacak yeri olmaz.
        /// </summary>
        private async Task EnsureUsesAiAsync(Guid companyId, List<Plan> cartPlans, CancellationToken cancellationToken)
        {
            if (cartPlans.SelectMany(p => p.PlanApps).Any(a => AppCodes.UsesAi(a.AppCode)))
                return;

            var now = DateTime.Now;
            var appCodes = await context.Subscriptions
                .Where(s => s.CompanyId == companyId && s.IsActive && !s.IsCancelled && s.EndDate > now)
                .SelectMany(s => s.Plan!.PlanApps)
                .Select(a => a.AppCode)
                .ToListAsync(cancellationToken);
            if (!appCodes.Any(AppCodes.UsesAi))
                throw AppErrors.AiLicenceRequired;
        }

        private async Task<decimal> GetExchangeRateAsync(string currency, CancellationToken cancellationToken)
        {
            if (currency == LocalCurrency)
                return 1;
            return await exchangeRates.GetLatestAsync(currency, cancellationToken) is { ForexSelling: > 0 } latest
                ? latest.ForexSelling
                : throw AppErrors.ExchangeRateUnavailable;
        }

        private CheckoutQuoteResponse BuildQuote(Cart cart)
        {
            var lines = cart.Licences
                .Select(l => new CheckoutLineResponse(l.Plan.Name, l.ListPrice, l.Plan.Code, cart.Currency, l.NetAmount))
                .ToList();
            if (cart.Credit is { } credit)
            {
                lines.Add(new CheckoutLineResponse(
                    BillingText.CreditDescription(credit.Quote.Credits), credit.Quote.ListPrice, credit.ProductCode, credit.Quote.ListCurrency,
                    credit.Quote.AmountTry));
            }

            // Hediye çeki KDV'den önce düşer; lisans satırları baştadır, kredi satırı (varsa) sondadır
            CheckoutDiscountResponse? discount = null;
            if (cart.Voucher is { } voucher)
            {
                var eligible = lines.Select((_, index) => index < cart.Licences.Count || voucher.Terms.AppliesToCredit).ToList();
                (lines, discount) = SubscriptionVoucherDiscount.Apply(lines, eligible, voucher.Terms, voucher.Rate);
            }

            var vatRate = billingOptions.Value.VatRate;
            var net = lines.Sum(l => l.NetAmount) - (discount?.Amount ?? 0);
            var vat = Math.Round(net * vatRate / 100, 2, MidpointRounding.AwayFromZero);
            return new CheckoutQuoteResponse(
                BillingText.CartDescription(cart.Licences.Select(l => l.Plan.Name).ToList(), cart.BillingPeriod, cart.Credit?.Quote.Credits),
                lines.Where(l => l.ListCurrency == cart.Currency).Sum(l => l.ListPrice),
                cart.Currency, cart.ExchangeRate, net, vatRate, vat, net + vat, lines, cart.Credit?.Quote.Credits, discount);
        }

        /// <summary>
        /// PayTR formunda görünen satırlar, KDV dahil ve hediye çeki düşülmüş; yuvarlama farkı son satıra yazılır, toplam ödenecek
        /// tutara eşit olur.
        /// </summary>
        private static List<PayTrBasketItem> BuildBasket(CheckoutQuoteResponse quote)
        {
            var basket = new List<PayTrBasketItem>();
            var remaining = quote.TotalAmount;
            for (var i = 0; i < quote.Lines.Count; i++)
            {
                var line = quote.Lines[i];
                var amount = i == quote.Lines.Count - 1
                    ? remaining
                    : Math.Round((line.NetAmount - line.DiscountAmount) * (100 + quote.VatRate) / 100, 2, MidpointRounding.AwayFromZero);
                // Çekle tamamı düşen satır PayTR'ye gönderilmez (0 TL'lik satır kabul edilmez)
                if (amount <= 0)
                    continue;
                remaining -= amount;
                basket.Add(new PayTrBasketItem($"{line.ProductCode} {line.Name}".Trim(), amount, 1));
            }
            return basket;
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
            p.ErrorMessage, p.CreatedDate, p.UpdatedDate, StatusOf(p), p.Description, p.NetAmount, p.VatRate,
            p.Items
                .OrderBy(i => i.PlanId is null).ThenBy(i => i.ProductName)
                .Select(i => new SubscriptionPaymentLineResponse(i.ProductCode, i.ProductName, i.NetAmount))
                .ToList(),
            SubscriptionPaymentMethods.AwaitsApproval(StatusOf(p), p.PaymentMethod),
            p.VoucherCode,
            p.DiscountAmount);
    }
}
