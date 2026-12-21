#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Persistance.Context;

namespace Persistance.Concretes.Services.Billing
{
    /// <inheritdoc />
    public sealed partial class SubscriptionVoucherService(AIMessageDbContext context) : ISubscriptionVoucherService
    {
        private const int MaxNameLength = 200;
        private const decimal MaxPercent = 100;
        private static readonly string[] Currencies = ["TRY", "USD", "EUR"];

        /// <inheritdoc />
        public async Task<List<SubscriptionVoucherResponse>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            var vouchers = await context.SubscriptionVouchers.AsNoTracking()
                .OrderByDescending(v => v.CreatedDate)
                .ToListAsync(cancellationToken);
            var usedCounts = await UsedPayments()
                .GroupBy(p => p.VoucherId!.Value)
                .Select(g => new { VoucherId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.VoucherId, x => x.Count, cancellationToken);
            var companyIds = vouchers.Where(v => v.CompanyId is not null).Select(v => v.CompanyId!.Value).Distinct().ToList();
            var companyNames = await context.Companies.AsNoTracking()
                .Where(c => companyIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

            return vouchers.Select(v => ToResponse(
                v, usedCounts.GetValueOrDefault(v.Id), v.CompanyId is { } id ? companyNames.GetValueOrDefault(id) : null)).ToList();
        }

        /// <inheritdoc />
        public async Task<SubscriptionVoucherResponse> SaveAsync(SaveSubscriptionVoucherRequest request, CancellationToken cancellationToken = default)
        {
            var code = NormalizeCode(request.Code);
            if (!CodePattern().IsMatch(code))
                throw AppErrors.VoucherInvalid("Kod 3 - 30 karakter olmalı; yalnız İngilizce harf, rakam ve tire kullanın (örn. YILBASI25).");
            if (await context.SubscriptionVouchers.AnyAsync(v => v.Code == code && v.Id != request.Id, cancellationToken))
                throw AppErrors.VoucherInvalid($"{code} kodu başka bir hediye çekinde kullanılıyor; başka bir kod yazın.");

            var name = string.IsNullOrWhiteSpace(request.Name) ? null : request.Name.Trim();
            if (name?.Length > MaxNameLength)
                throw AppErrors.VoucherInvalid($"Not en fazla {MaxNameLength} karakter olabilir.");
            if (!SubscriptionVoucherTypes.IsValid(request.DiscountType))
                throw AppErrors.VoucherInvalid("İndirim türü oran ya da tutar olmalıdır.");
            if (request.DiscountType == SubscriptionVoucherTypes.Percent && (request.DiscountValue <= 0 || request.DiscountValue >= MaxPercent))
                throw AppErrors.VoucherInvalid("İndirim oranı %1 ile %99 arasında olmalıdır.");
            if (request.DiscountType == SubscriptionVoucherTypes.Amount && request.DiscountValue <= 0)
                throw AppErrors.VoucherInvalid("İndirim tutarını yazın.");

            var currency = (request.CurrencyCode ?? string.Empty).Trim().ToUpperInvariant();
            if (!Currencies.Contains(currency))
                throw AppErrors.BillingCurrencyInvalid;
            if (request.MinAmount < 0 || request.MaxUses < 0)
                throw AppErrors.VoucherInvalid("En az sepet tutarı ve kullanım hakkı negatif olamaz.");

            var startDate = request.StartDate?.Date;
            var endDate = request.EndDate?.Date;
            if (startDate is { } start && endDate is { } end && end < start)
                throw AppErrors.VoucherInvalid("Bitiş tarihi başlangıçtan önce olamaz.");
            if (request.CompanyId is { } companyId && !await context.Companies.AnyAsync(c => c.Id == companyId, cancellationToken))
                throw AppErrors.CompanyNotFound;

            var now = DateTime.Now;
            SubscriptionVoucher voucher;
            if (request.Id is { } id)
            {
                voucher = await context.SubscriptionVouchers.FirstOrDefaultAsync(v => v.Id == id, cancellationToken)
                    ?? throw AppErrors.VoucherNotFound;
            }
            else
            {
                voucher = new SubscriptionVoucher { Id = Guid.NewGuid(), CreatedDate = now };
                context.SubscriptionVouchers.Add(voucher);
            }

            // Kullanılmış çek de düzenlenir: değişiklik sonraki kullanımlara geçer, ödemeler kendi tutarını saklar
            voucher.Code = code;
            voucher.Name = name;
            voucher.DiscountType = request.DiscountType!;
            voucher.DiscountValue = Math.Round(request.DiscountValue, 2, MidpointRounding.AwayFromZero);
            voucher.CurrencyCode = currency;
            voucher.MinAmount = Math.Round(request.MinAmount, 2, MidpointRounding.AwayFromZero);
            voucher.AppliesToCredit = request.AppliesToCredit;
            voucher.CompanyId = request.CompanyId;
            voucher.StartDate = startDate;
            voucher.EndDate = endDate;
            voucher.MaxUses = request.MaxUses;
            voucher.IsActive = request.IsActive;
            voucher.UpdatedDate = now;
            await context.SaveChangesAsync(cancellationToken);

            var usedCount = await UsedPayments().CountAsync(p => p.VoucherId == voucher.Id, cancellationToken);
            var companyName = voucher.CompanyId is { } targetId
                ? await context.Companies.Where(c => c.Id == targetId).Select(c => c.Name).FirstOrDefaultAsync(cancellationToken)
                : null;
            return ToResponse(voucher, usedCount, companyName);
        }

        /// <inheritdoc />
        public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var voucher = await context.SubscriptionVouchers.FirstOrDefaultAsync(v => v.Id == id, cancellationToken)
                ?? throw AppErrors.VoucherNotFound;
            if (await UsedPayments().AnyAsync(p => p.VoucherId == id, cancellationToken))
                throw AppErrors.VoucherInUse;

            // Yarım kalan / başarısız ödemelerin bağı veritabanında kopar (ON DELETE SET NULL); kodları ödemede kalır
            context.SubscriptionVouchers.Remove(voucher);
            await context.SaveChangesAsync(cancellationToken);
        }

        /// <inheritdoc />
        public async Task<SubscriptionVoucherTerms> GetUsableAsync(Guid companyId, string code, CancellationToken cancellationToken = default)
        {
            var normalized = NormalizeCode(code);
            var voucher = normalized.Length == 0
                ? null
                : await context.SubscriptionVouchers.AsNoTracking().FirstOrDefaultAsync(v => v.Code == normalized, cancellationToken);
            // Başka şirketin çeki de "geçerli değil" der: kodun varlığı söylenmez
            if (voucher is null || !voucher.IsActive || (voucher.CompanyId is { } onlyCompanyId && onlyCompanyId != companyId))
                throw AppErrors.VoucherNotValid;

            var today = DateTime.Today;
            if (voucher.StartDate is { } start && start.Date > today)
                throw AppErrors.VoucherNotStarted(start);
            if (voucher.EndDate is { } end && end.Date < today)
                throw AppErrors.VoucherExpired;

            var uses = UsedPayments().Where(p => p.VoucherId == voucher.Id);
            if (await uses.AnyAsync(p => p.CompanyId == companyId, cancellationToken))
                throw AppErrors.VoucherAlreadyUsed;
            if (voucher.MaxUses > 0 && await uses.CountAsync(cancellationToken) >= voucher.MaxUses)
                throw AppErrors.VoucherUsedUp;

            return new SubscriptionVoucherTerms(
                voucher.Id, voucher.Code, voucher.DiscountType, voucher.DiscountValue, voucher.CurrencyCode, voucher.MinAmount, voucher.AppliesToCredit);
        }

        /// <summary>
        /// Çeki kullanmış sayılan ödemeler: ödenen ve onay bekleyen havale (henüz para gelmese de hakkı tutar). Vazgeçilen
        /// kart formu ve reddedilen ödeme sayılmaz.
        /// </summary>
        private IQueryable<SubscriptionPayment> UsedPayments() =>
            context.SubscriptionPayments.AsNoTracking().Where(p => p.VoucherId != null
                && (p.Status == SubscriptionPaymentStatuses.Paid
                    || (p.Status == SubscriptionPaymentStatuses.Pending && p.PaymentMethod == SubscriptionPaymentMethods.BankTransfer)));

        private static string NormalizeCode(string? code) => WhiteSpace().Replace(code ?? string.Empty, string.Empty).ToUpperInvariant();

        private static SubscriptionVoucherResponse ToResponse(SubscriptionVoucher v, int usedCount, string? companyName) => new(
            v.Id, v.Code, v.Name, v.DiscountType, v.DiscountValue, v.CurrencyCode, v.MinAmount, v.AppliesToCredit, v.CompanyId, companyName,
            v.StartDate, v.EndDate, v.MaxUses, usedCount, v.IsActive, v.CreatedDate);

        [GeneratedRegex(@"\s+")]
        private static partial Regex WhiteSpace();

        [GeneratedRegex("^[A-Z0-9][A-Z0-9-]{2,29}$")]
        private static partial Regex CodePattern();
    }
}
