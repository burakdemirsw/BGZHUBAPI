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
    public sealed partial class SubscriptionBankAccountService(AIMessageDbContext context) : ISubscriptionBankAccountService
    {
        private const int MaxAccounts = 10;
        private const int MaxBankNameLength = 100;
        private const int MaxAccountNameLength = 200;
        private const int TurkishIbanLength = 26;

        /// <inheritdoc />
        public Task<List<SubscriptionBankAccountResponse>> GetActiveAsync(CancellationToken cancellationToken = default) =>
            context.SubscriptionBankAccounts.AsNoTracking()
                .Where(a => a.IsActive)
                .OrderBy(a => a.OrderIndex)
                .Select(a => new SubscriptionBankAccountResponse(a.Id, a.BankName, a.AccountName, a.Iban, a.IsActive))
                .ToListAsync(cancellationToken);

        /// <inheritdoc />
        public Task<List<SubscriptionBankAccountResponse>> GetAllAsync(CancellationToken cancellationToken = default) =>
            context.SubscriptionBankAccounts.AsNoTracking()
                .OrderBy(a => a.OrderIndex)
                .Select(a => new SubscriptionBankAccountResponse(a.Id, a.BankName, a.AccountName, a.Iban, a.IsActive))
                .ToListAsync(cancellationToken);

        /// <inheritdoc />
        public async Task<List<SubscriptionBankAccountResponse>> SaveAsync(
            SaveSubscriptionBankAccountsRequest request, CancellationToken cancellationToken = default)
        {
            var inputs = request.Accounts ?? [];
            if (inputs.Count > MaxAccounts)
                throw AppErrors.BankAccountInvalid($"En fazla {MaxAccounts} banka hesabı yazılabilir.");

            var accounts = inputs.Select((input, index) => Validate(input, index + 1)).ToList();
            var duplicate = accounts.GroupBy(a => a.Iban).FirstOrDefault(g => g.Count() > 1);
            if (duplicate is not null)
                throw AppErrors.BankAccountInvalid($"Aynı IBAN iki kez yazılmış: {Grouped(duplicate.Key)}");

            var saved = await context.SubscriptionBankAccounts.ToListAsync(cancellationToken);
            var now = DateTime.Now;
            for (var i = 0; i < accounts.Count; i++)
            {
                var (id, bankName, accountName, iban, isActive) = accounts[i];
                var entity = id is { } existingId ? saved.FirstOrDefault(a => a.Id == existingId) : null;
                if (entity is null)
                {
                    entity = new SubscriptionBankAccount { Id = Guid.NewGuid(), CreatedDate = now };
                    context.SubscriptionBankAccounts.Add(entity);
                }

                entity.BankName = bankName;
                entity.AccountName = accountName;
                entity.Iban = iban;
                entity.IsActive = isActive;
                entity.OrderIndex = i;
                entity.UpdatedDate = now;
            }

            // Ödeme kayıtları hesaba bağlı değildir: silinen hesap geçmiş ödemeleri etkilemez
            var keptIds = accounts.Where(a => a.Id is not null).Select(a => a.Id!.Value).ToHashSet();
            context.SubscriptionBankAccounts.RemoveRange(saved.Where(a => !keptIds.Contains(a.Id)));
            await context.SaveChangesAsync(cancellationToken);
            return await GetAllAsync(cancellationToken);
        }

        private sealed record ValidAccount(Guid? Id, string BankName, string AccountName, string Iban, bool IsActive);

        /// <param name="row">Hata metnindeki sıra (1'den).</param>
        private static ValidAccount Validate(SubscriptionBankAccountInput input, int row)
        {
            var bankName = (input.BankName ?? string.Empty).Trim();
            var accountName = (input.AccountName ?? string.Empty).Trim();
            if (bankName.Length == 0 || bankName.Length > MaxBankNameLength)
                throw AppErrors.BankAccountInvalid($"{row}. hesabın banka adını yazın (en fazla {MaxBankNameLength} karakter).");
            if (accountName.Length == 0 || accountName.Length > MaxAccountNameLength)
                throw AppErrors.BankAccountInvalid($"{row}. hesabın hesap adını yazın (en fazla {MaxAccountNameLength} karakter).");

            var iban = WhiteSpace().Replace(input.Iban ?? string.Empty, string.Empty).ToUpperInvariant();
            if (!IsValidIban(iban))
                throw AppErrors.BankAccountInvalid($"{row}. hesabın IBAN'ı geçerli değil; TR ile başlayan 26 karakteri eksiksiz yazın.");
            return new ValidAccount(input.Id, bankName, accountName, iban, input.IsActive);
        }

        /// <summary>Biçim ve ISO 13616 sağlaması (mod 97); Türkiye IBAN'ı 26 karakterdir.</summary>
        private static bool IsValidIban(string iban)
        {
            if (!IbanPattern().IsMatch(iban) || (iban.StartsWith("TR", StringComparison.Ordinal) && iban.Length != TurkishIbanLength))
                return false;

            var remainder = 0;
            foreach (var c in iban[4..] + iban[..4])
            {
                var value = char.IsDigit(c) ? c - '0' : c - 'A' + 10;
                remainder = value >= 10 ? (remainder * 100 + value) % 97 : (remainder * 10 + value) % 97;
            }
            return remainder == 1;
        }

        /// <summary>Hata metninde okunabilsin diye dörderli.</summary>
        private static string Grouped(string iban) => string.Join(' ', iban.Chunk(4).Select(c => new string(c)));

        [GeneratedRegex(@"\s+")]
        private static partial Regex WhiteSpace();

        [GeneratedRegex("^[A-Z]{2}[0-9]{2}[A-Z0-9]{11,30}$")]
        private static partial Regex IbanPattern();
    }
}
