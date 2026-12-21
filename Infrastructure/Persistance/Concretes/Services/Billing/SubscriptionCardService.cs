#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.RoleUser;
using Application.Helpers;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Persistance.Context;

namespace Persistance.Concretes.Services.Billing
{
    /// <summary>
    /// Kayıtlı kartın PayTR anahtarlarının şifrelenmesi. Ana anahtar Token:SecurityKey'dir: o değişirse kayıtlı kartlar çözülemez,
    /// otomatik yenileme "kayıtlı kart yok" diye durur ve müşterinin kartını yeniden kaydetmesi gerekir.
    /// </summary>
    public sealed class SubscriptionCardCipher(IConfiguration configuration)
    {
        private const string Purpose = "bgzhub:subscription-card";

        private string MasterKey => configuration["Token:SecurityKey"] is { Length: > 0 } key
            ? key
            : throw new InvalidOperationException("Token:SecurityKey tanımlı değil.");

        public string Encrypt(Guid companyId, string value) => SecretCipher.Encrypt(value, MasterKey, Purpose, companyId.ToString("N"));

        public string? TryDecrypt(Guid companyId, string? encrypted) => SecretCipher.TryDecrypt(encrypted, MasterKey, Purpose, companyId.ToString("N"));
    }

    /// <inheritdoc />
    public sealed class SubscriptionCardService(
        AIMessageDbContext context,
        IPayTrClient payTrClient,
        IPayTrSettingsService payTrSettings,
        IRoleUserService roleUserService,
        SubscriptionCardCipher cipher,
        ILogger<SubscriptionCardService> logger) : ISubscriptionCardService
    {
        /// <inheritdoc />
        public Task<SavedCardResponse?> GetAsync(Guid companyId, CancellationToken cancellationToken = default) =>
            context.SubscriptionCards.AsNoTracking()
                .Where(c => c.CompanyId == companyId && c.IsActive)
                .OrderByDescending(c => c.CreatedDate)
                .Select(c => new SavedCardResponse(c.Last4, c.CardSchema, c.BankName, c.ExpiryMonth, c.ExpiryYear, c.CreatedDate))
                .FirstOrDefaultAsync(cancellationToken);

        /// <inheritdoc />
        public async Task<SubscriptionCardKeys?> GetKeysAsync(Guid companyId, CancellationToken cancellationToken = default)
        {
            var card = await FindActiveAsync(companyId, tracking: false, cancellationToken);
            if (card is null)
                return null;
            if (cipher.TryDecrypt(companyId, card.UToken) is not { } utoken || cipher.TryDecrypt(companyId, card.CToken) is not { } ctoken)
            {
                logger.LogWarning("Kayıtlı kartın anahtarı çözülemedi (şirket {CompanyId}); kart yeniden kaydedilmeli", companyId);
                return null;
            }
            return new SubscriptionCardKeys(card.Id, card.UserId, utoken, ctoken, card.Last4, card.UserIp);
        }

        /// <inheritdoc />
        public async Task SaveFromPaymentAsync(
            Guid paymentId, string? utoken, IReadOnlyCollection<Guid> subscriptionIds, CancellationToken cancellationToken = default)
        {
            try
            {
                var payment = await context.SubscriptionPayments.AsNoTracking()
                    .Where(p => p.Id == paymentId)
                    .Select(p => new { p.CompanyId, p.UserId, p.UserIp })
                    .FirstOrDefaultAsync(cancellationToken);
                if (payment is null)
                    return;

                // İlk kartta utoken'ı PayTR bildirimle verir; şirketin kartı varken yeni kart aynı utoken'a eklenir
                var previous = await GetKeysAsync(payment.CompanyId, cancellationToken);
                var token = string.IsNullOrWhiteSpace(utoken) ? previous?.UToken : utoken.Trim();
                if (token is null)
                {
                    logger.LogWarning("PayTR bildiriminde kart anahtarı (utoken) yok; kart kaydedilmedi (ödeme {PaymentId})", paymentId);
                    return;
                }

                var account = AccountOf(await payTrSettings.GetAsync(cancellationToken));
                var stored = await payTrClient.ListCardsAsync(account, token, cancellationToken);
                if (stored is not { Count: > 0 })
                {
                    logger.LogWarning("PayTR'de kayıtlı kart bulunamadı; kart kaydedilmedi (ödeme {PaymentId})", paymentId);
                    return;
                }
                // Yeni kart listenin sonundadır; aynı kart yeniden kaydedildiyse eskisiyle aynı anahtarı taşır
                var card = stored.LastOrDefault(c => c.CToken != previous?.CToken) ?? stored[^1];

                await context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
                {
                    context.ChangeTracker.Clear();
                    await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
                    var now = DateTime.Now;
                    await context.SubscriptionCards
                        .Where(c => c.CompanyId == payment.CompanyId && c.IsActive)
                        .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsActive, false).SetProperty(c => c.UpdatedDate, now), cancellationToken);
                    context.SubscriptionCards.Add(new SubscriptionCard
                    {
                        Id = Guid.NewGuid(),
                        CompanyId = payment.CompanyId,
                        UserId = payment.UserId,
                        UToken = cipher.Encrypt(payment.CompanyId, token),
                        CToken = cipher.Encrypt(payment.CompanyId, card.CToken),
                        Last4 = card.Last4,
                        CardSchema = Limit(card.CardSchema, 30),
                        BankName = Limit(card.BankName, 100),
                        ExpiryMonth = card.Month,
                        ExpiryYear = card.Year,
                        UserIp = payment.UserIp,
                        IsActive = true,
                        CreatedDate = now,
                        UpdatedDate = now
                    });
                    await context.SaveChangesAsync(cancellationToken);
                    await context.Subscriptions
                        .Where(s => s.CompanyId == payment.CompanyId && subscriptionIds.Contains(s.Id))
                        .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsAutoRenew, true), cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                });

                // Şirkette tek kart durur: yerine geçilen kart PayTR'den de silinir
                if (previous is not null && previous.CToken != card.CToken)
                    await payTrClient.DeleteCardAsync(account, previous.UToken, previous.CToken, cancellationToken);
                logger.LogInformation("Kart kaydedildi, otomatik yenileme açıldı: şirket {CompanyId}, {Count} lisans", payment.CompanyId, subscriptionIds.Count);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Kart kaydedilemedi (ödeme {PaymentId}); ödeme tamamlandı", paymentId);
            }
        }

        /// <inheritdoc />
        public async Task DeleteAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            var companyId = await RequireManagerCompanyAsync(roleUserService, context, userId, cancellationToken);
            var keys = await GetKeysAsync(companyId, cancellationToken);
            if (keys is not null
                && !await payTrClient.DeleteCardAsync(AccountOf(await payTrSettings.GetAsync(cancellationToken)), keys.UToken, keys.CToken, cancellationToken))
                throw AppErrors.SavedCardDeleteFailed;

            var now = DateTime.Now;
            await context.SubscriptionCards
                .Where(c => c.CompanyId == companyId && c.IsActive)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsActive, false).SetProperty(c => c.UpdatedDate, now), cancellationToken);
            await context.Subscriptions
                .Where(s => s.CompanyId == companyId && s.IsAutoRenew)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsAutoRenew, false), cancellationToken);
        }

        /// <summary>Kullanıcının şirketi; otomatik yenilemeyi ve kartı yalnız Şirket Yöneticisi (ya da Sistem Yöneticisi) değiştirir.</summary>
        internal static async Task<Guid> RequireManagerCompanyAsync(
            IRoleUserService roleUserService, AIMessageDbContext context, Guid userId, CancellationToken cancellationToken)
        {
            if (!await roleUserService.IsInRoleAsync(userId, RoleNames.CompanyAdmin, cancellationToken)
                && !await roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken))
                throw AppErrors.AutoRenewChangeDenied;
            var companyId = await context.Users.Where(u => u.Id == userId).Select(u => u.CompanyId).FirstOrDefaultAsync(cancellationToken);
            return companyId is { } id && id != Guid.Empty ? id : throw AppErrors.CompanyNotFound;
        }

        private Task<SubscriptionCard?> FindActiveAsync(Guid companyId, bool tracking, CancellationToken cancellationToken)
        {
            var query = context.SubscriptionCards.Where(c => c.CompanyId == companyId && c.IsActive).OrderByDescending(c => c.CreatedDate);
            return (tracking ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
        }

        private static PayTrAccount AccountOf(PayTrSetting setting) =>
            new(setting.MerchantId, setting.MerchantKey, setting.MerchantSalt, setting.IsTestMode);

        private static string? Limit(string? value, int length) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Length > length ? value[..length] : value;
    }
}
