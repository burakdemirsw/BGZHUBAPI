#nullable enable

using System;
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
    public sealed class PayTrSettingsService(AIMessageDbContext context, IPayTrClient payTrClient) : IPayTrSettingsService
    {
        private const int MaxMerchantIdLength = 50;
        private const int MaxSecretLength = 100;

        /// <inheritdoc />
        public async Task<PayTrSetting> GetAsync(CancellationToken cancellationToken = default) =>
            await context.PayTrSettings.AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == PayTrSetting.SingleId, cancellationToken) ?? new PayTrSetting();

        /// <inheritdoc />
        public async Task<PayTrSettingsResponse> GetDetailAsync(CancellationToken cancellationToken = default) =>
            ToResponse(await GetAsync(cancellationToken));

        /// <inheritdoc />
        public async Task<PayTrSettingsResponse> SaveAsync(
            SavePayTrSettingsRequest request, Guid userId, string? clientIp, string returnUrl, CancellationToken cancellationToken = default)
        {
            var setting = await context.PayTrSettings.FirstOrDefaultAsync(s => s.Id == PayTrSetting.SingleId, cancellationToken);
            var merchantId = Require(request.MerchantId, null, "Mağaza no", MaxMerchantIdLength);
            // Anahtarlar mağaza numarasına aittir: numara değiştiyse yeniden girilir
            var current = setting?.MerchantId == merchantId ? setting : null;
            var merchantKey = Require(request.MerchantKey, current?.MerchantKey, "Mağaza parolası", MaxSecretLength);
            var merchantSalt = Require(request.MerchantSalt, current?.MerchantSalt, "Mağaza gizli anahtarı", MaxSecretLength);

            if (request.IsActive)
                await VerifyAsync(new PayTrAccount(merchantId, merchantKey, merchantSalt, IsTestMode: true), clientIp, returnUrl, cancellationToken);

            if (setting is null)
            {
                setting = new PayTrSetting();
                context.PayTrSettings.Add(setting);
            }

            setting.MerchantId = merchantId;
            setting.MerchantKey = merchantKey;
            setting.MerchantSalt = merchantSalt;
            setting.IsTestMode = request.IsTestMode;
            setting.IsActive = request.IsActive;
            setting.UpdatedUserId = userId;
            setting.UpdatedDate = DateTime.Now;
            await context.SaveChangesAsync(cancellationToken);
            return ToResponse(setting);
        }

        /// <summary>1 TL'lik deneme formu açtırılır, kimseye gösterilmez: yanlış bilgi müşteri öderken değil burada anlaşılır.</summary>
        private async Task VerifyAsync(PayTrAccount account, string? clientIp, string returnUrl, CancellationToken cancellationToken)
        {
            const string sample = "Bağlantı denemesi";
            var form = await payTrClient.CreateFormAsync(account, new PayTrFormRequest(
                Guid.NewGuid().ToString("N"),
                string.IsNullOrWhiteSpace(clientIp) ? "127.0.0.1" : clientIp,
                "test@example.com",
                sample,
                "05000000000",
                sample,
                sample,
                1m,
                returnUrl), cancellationToken);
            if (form.Url is null)
                throw form.Error is null ? AppErrors.PayTrUnreachable : AppErrors.PayTrRejected(form.Error);
        }

        /// <summary>Yazılan değer; boşsa kayıtlı olan. İkisi de yoksa ya da uzunsa hata.</summary>
        private static string Require(string? value, string? saved, string field, int maxLength)
        {
            var text = string.IsNullOrWhiteSpace(value) ? saved : value.Trim();
            return string.IsNullOrEmpty(text) || text.Length > maxLength ? throw AppErrors.PayTrFieldInvalid(field, maxLength) : text;
        }

        private static PayTrSettingsResponse ToResponse(PayTrSetting setting) => new(
            setting.MerchantId,
            setting.MerchantKey.Length > 0 && setting.MerchantSalt.Length > 0,
            setting.IsTestMode,
            setting.IsActive,
            setting.UpdatedDate == default ? null : setting.UpdatedDate);
    }
}
